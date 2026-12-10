using System.Buffers;
using System.IO.Compression;
using Cope.Analysis;
using SharpCompress.Compressors.BZip2;
using SharpSevenZip;
using SharpSevenZip.Exceptions;
using ZstdSharp;
using SharpCompressionMode = SharpCompress.Compressors.CompressionMode;

namespace Cope.Api;

public sealed record UploadedFile(string OriginalName, string TempPath);

public sealed record DemoExtractionResult(
    IReadOnlyList<DemoFileInput> Demos,
    IReadOnlyList<string> Warnings);

/// <summary>Raised for malformed, unsupported or unsafe uploads.</summary>
public sealed class DemoUploadException : Exception
{
    public DemoUploadException(string message)
        : base(message) { }
}

/// <summary>
/// Expands raw, zip, gzip, bzip2 and zstd uploads into demo files while
/// enforcing size, entry-count and compression-ratio limits.
/// </summary>
public sealed class DemoUploadExtractor
{
    private const long MaxDemoBytes = 1L * 1024 * 1024 * 1024;
    private const long MaxTotalDemoBytes = 4L * 1024 * 1024 * 1024;
    private const int MaxDemos = 25;
    private const int MaxZipEntries = 200;
    private const long MaxCompressionRatio = 250;
    private const long RatioCheckMinimumBytes = 10L * 1024 * 1024;
    private const int BufferSize = 128 * 1024;

    private enum FileMagic
    {
        Unknown,
        RawDemo,
        Zip,
        Rar,
        Gzip,
        Bzip2,
        Zstd,
    }

    private enum CompressionKind
    {
        None,
        Gzip,
        Bzip2,
        Zstd,
    }

    private sealed class ExtractionState
    {
        public long TotalDemoBytes { get; set; }
        public int NextFileId { get; set; }
        public List<DemoFileInput> Demos { get; } = [];
        public List<string> Warnings { get; } = [];

        public string NewDemoPath(string workDirectory) =>
            Path.Combine(workDirectory, $"demo-{NextFileId++:D3}.dem");

        public void EnsureCanAddDemo(string name)
        {
            if (Demos.Count >= MaxDemos)
            {
                throw new DemoUploadException(
                    $"The upload contains more than {MaxDemos} demos."
                );
            }

            if (name.Length > 200)
            {
                throw new DemoUploadException("An archive entry name is too long.");
            }
        }
    }

    public async Task<DemoExtractionResult> ExtractAsync(
        IReadOnlyList<UploadedFile> uploads,
        string workDirectory,
        CancellationToken cancellationToken = default)
    {
        var state = new ExtractionState();

        foreach (var upload in uploads)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ProcessUploadAsync(upload, workDirectory, state, cancellationToken)
                .ConfigureAwait(false);
        }

        if (state.Demos.Count == 0)
        {
            throw new DemoUploadException(
                "No CS2 demos were found. Upload a .dem file or an archive containing one."
            );
        }

        return new DemoExtractionResult(state.Demos, state.Warnings);
    }

    private async Task ProcessUploadAsync(
        UploadedFile upload,
        string workDirectory,
        ExtractionState state,
        CancellationToken cancellationToken)
    {
        var magic = await SniffMagicAsync(upload.TempPath, cancellationToken)
            .ConfigureAwait(false);

        switch (magic)
        {
            case FileMagic.RawDemo:
                await AddExistingDemoAsync(
                        upload.TempPath,
                        Path.GetFileName(upload.OriginalName),
                        state,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
                break;

            case FileMagic.Zip:
                await ProcessZipAsync(upload, workDirectory, state, cancellationToken)
                    .ConfigureAwait(false);
                break;

            case FileMagic.Rar:
                await ProcessRarAsync(upload, workDirectory, state, cancellationToken)
                    .ConfigureAwait(false);
                break;

            case FileMagic.Gzip:
            case FileMagic.Bzip2:
            case FileMagic.Zstd:
                await DecompressSingleDemoAsync(
                        upload,
                        magic,
                        workDirectory,
                        state,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
                break;

            default:
                throw new DemoUploadException(
                    $"'{DisplayName(upload.OriginalName)}' is not a CS2 demo or a supported archive. "
                        + "Supported formats: .dem, .zip, .gz, .bz2, .zst."
                );
        }
    }

    private async Task ProcessZipAsync(
        UploadedFile upload,
        string workDirectory,
        ExtractionState state,
        CancellationToken cancellationToken)
    {
        var entryCountHint = TryReadZipEntryCount(upload.TempPath);
        if (entryCountHint is > MaxZipEntries)
        {
            throw new DemoUploadException(
                $"The zip contains more than {MaxZipEntries} entries."
            );
        }

        if (entryCountHint == ushort.MaxValue)
        {
            throw new DemoUploadException(
                "The zip uses Zip64 entry counts, which is not supported for demo uploads."
            );
        }

        ZipArchive archive;
        try
        {
            archive = ZipFile.OpenRead(upload.TempPath);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            throw new DemoUploadException(
                $"'{DisplayName(upload.OriginalName)}' could not be opened as a zip archive."
            );
        }

        using (archive)
        {
            if (archive.Entries.Count > MaxZipEntries)
            {
                throw new DemoUploadException(
                    $"The zip contains more than {MaxZipEntries} entries."
                );
            }

            var foundDemo = false;

            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(entry.Name))
                {
                    continue;
                }

                var entryName = Path.GetFileName(entry.FullName);
                var entryLower = entryName.ToLowerInvariant();

                if (entryLower.EndsWith(".zip", StringComparison.Ordinal))
                {
                    state.Warnings.Add($"Skipped nested archive '{entryName}'.");
                    continue;
                }

                if (!IsSupportedDemoEntry(entryLower))
                {
                    continue;
                }

                foundDemo = true;
                state.EnsureCanAddDemo(entryName);

                var declaredLength = entry.Length;
                if (declaredLength > MaxDemoBytes)
                {
                    throw new DemoUploadException(
                        $"'{entryName}' expands beyond the {MaxDemoBytes / (1024 * 1024)} MB per-demo limit."
                    );
                }

                CheckCompressionRatio(entryName, declaredLength, entry.CompressedLength);
                CheckTotalBudget(entryName, state, declaredLength);

                var outputPath = state.NewDemoPath(workDirectory);
                var compression = CompressionFromName(entryLower);

                try
                {
                    await using var entryStream = entry.Open();
                    if (compression == CompressionKind.None)
                    {
                        await CopyBoundedAsync(
                                entryStream,
                                outputPath,
                                entryName,
                                state,
                                cancellationToken
                            )
                            .ConfigureAwait(false);
                    }
                    else
                    {
                        await using var decompressor = OpenDecompressor(entryStream, compression);
                        await CopyBoundedAsync(
                                decompressor,
                                outputPath,
                                entryName,
                                state,
                                cancellationToken
                            )
                            .ConfigureAwait(false);
                    }
                }
                catch (Exception exception)
                    when (exception is InvalidDataException or IOException or NotSupportedException)
                {
                    throw new DemoUploadException(
                        $"'{entryName}' could not be decompressed. The archive may be corrupt or encrypted."
                    );
                }

                await AddNewDemoAsync(
                        outputPath,
                        StripCompressionSuffix(entryName),
                        state,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
            }

            if (!foundDemo)
            {
                throw new DemoUploadException(
                    $"'{DisplayName(upload.OriginalName)}' contains no .dem files."
                );
            }
        }
    }

    private async Task ProcessRarAsync(
        UploadedFile upload,
        string workDirectory,
        ExtractionState state,
        CancellationToken cancellationToken)
    {
        SharpSevenZipExtractor extractor;
        try
        {
            extractor = new SharpSevenZipExtractor(upload.TempPath);
        }
        catch (Exception exception)
            when (exception is SharpSevenZipException or IOException or DllNotFoundException or BadImageFormatException)
        {
            throw new DemoUploadException(
                $"'{DisplayName(upload.OriginalName)}' could not be opened as a RAR archive."
            );
        }

        using (extractor)
        {
            if (extractor.VolumeFileNames.Count > 1)
            {
                throw new DemoUploadException(
                    "Multi-volume RAR archives are not supported. Upload a single-volume RAR."
                );
            }

            var entries = extractor.ArchiveFileData;
            if (entries.Count > MaxZipEntries)
            {
                throw new DemoUploadException(
                    $"The RAR contains more than {MaxZipEntries} entries."
                );
            }

            ulong declaredTotal = 0;
            foreach (var entry in entries)
            {
                declaredTotal += entry.Size;
            }

            CheckCompressionRatio(
                DisplayName(upload.OriginalName),
                declaredTotal > long.MaxValue ? long.MaxValue : (long)declaredTotal,
                extractor.PackedSize
            );

            var foundDemo = false;

            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (entry.IsDirectory || string.IsNullOrWhiteSpace(entry.FileName))
                {
                    continue;
                }

                var entryName = Path.GetFileName(entry.FileName);
                var entryLower = entryName.ToLowerInvariant();

                if (entry.Encrypted)
                {
                    throw new DemoUploadException(
                        $"'{entryName}' is encrypted. Password-protected archives are not supported."
                    );
                }

                if (
                    entryLower.EndsWith(".zip", StringComparison.Ordinal)
                    || entryLower.EndsWith(".rar", StringComparison.Ordinal)
                )
                {
                    state.Warnings.Add($"Skipped nested archive '{entryName}'.");
                    continue;
                }

                if (!IsSupportedDemoEntry(entryLower))
                {
                    continue;
                }

                foundDemo = true;
                state.EnsureCanAddDemo(entryName);

                if (entry.Size > (ulong)MaxDemoBytes)
                {
                    throw new DemoUploadException(
                        $"'{entryName}' expands beyond the {MaxDemoBytes / (1024 * 1024)} MB per-demo limit."
                    );
                }

                var declaredLength = (long)entry.Size;
                CheckTotalBudget(entryName, state, declaredLength);

                var outputPath = state.NewDemoPath(workDirectory);
                var compression = CompressionFromName(entryLower);

                try
                {
                    await using var entryStream = extractor.OpenFileStream(entry.Index);
                    if (compression == CompressionKind.None)
                    {
                        await CopyBoundedAsync(
                                entryStream,
                                outputPath,
                                entryName,
                                state,
                                cancellationToken
                            )
                            .ConfigureAwait(false);
                    }
                    else
                    {
                        await using var decompressor = OpenDecompressor(entryStream, compression);
                        await CopyBoundedAsync(
                                decompressor,
                                outputPath,
                                entryName,
                                state,
                                cancellationToken
                            )
                            .ConfigureAwait(false);
                    }
                }
                catch (Exception exception)
                    when (exception is SharpSevenZipException or InvalidDataException or IOException or NotSupportedException)
                {
                    throw new DemoUploadException(
                        $"'{entryName}' could not be decompressed. The RAR may be corrupt."
                    );
                }

                await AddNewDemoAsync(
                        outputPath,
                        StripCompressionSuffix(entryName),
                        state,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
            }

            if (!foundDemo)
            {
                throw new DemoUploadException(
                    $"'{DisplayName(upload.OriginalName)}' contains no .dem files."
                );
            }
        }
    }
    private async Task DecompressSingleDemoAsync(
        UploadedFile upload,
        FileMagic magic,
        string workDirectory,
        ExtractionState state,
        CancellationToken cancellationToken)
    {
        var displayName = StripCompressionSuffix(DisplayName(upload.OriginalName));
        state.EnsureCanAddDemo(displayName);

        var outputPath = state.NewDemoPath(workDirectory);
        var compression = magic switch
        {
            FileMagic.Gzip => CompressionKind.Gzip,
            FileMagic.Bzip2 => CompressionKind.Bzip2,
            FileMagic.Zstd => CompressionKind.Zstd,
            _ => CompressionKind.None,
        };

        await using (var input = new FileStream(
            upload.TempPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            useAsync: true
        ))
        await using (var decompressor = OpenDecompressor(input, compression))
        {
            try
            {
                await CopyBoundedAsync(
                        decompressor,
                        outputPath,
                        displayName,
                        state,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
            }
            catch (Exception exception)
                when (exception is InvalidDataException or IOException or NotSupportedException)
            {
                throw new DemoUploadException(
                    $"'{DisplayName(upload.OriginalName)}' could not be decompressed. "
                        + "The file may be corrupt or encrypted."
                );
            }
        }

        await AddNewDemoAsync(outputPath, displayName, state, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task AddExistingDemoAsync(
        string path,
        string displayName,
        ExtractionState state,
        CancellationToken cancellationToken)
    {
        state.EnsureCanAddDemo(displayName);
        var length = new FileInfo(path).Length;
        CheckTotalBudget(displayName, state, length);

        if (length == 0)
        {
            throw new DemoUploadException($"'{displayName}' is empty.");
        }

        if (length > MaxDemoBytes)
        {
            throw new DemoUploadException(
                $"'{displayName}' is larger than the {MaxDemoBytes / (1024 * 1024)} MB per-demo limit."
            );
        }

        if (!await HasDemoMagicAsync(path, cancellationToken).ConfigureAwait(false))
        {
            throw new DemoUploadException($"'{displayName}' is not a CS2 demo.");
        }

        state.TotalDemoBytes += length;
        state.Demos.Add(new DemoFileInput(displayName, path));
    }

    private async Task AddNewDemoAsync(
        string path,
        string displayName,
        ExtractionState state,
        CancellationToken cancellationToken)
    {
        var length = new FileInfo(path).Length;
        if (length == 0)
        {
            throw new DemoUploadException($"'{displayName}' decompressed to an empty file.");
        }

        if (!await HasDemoMagicAsync(path, cancellationToken).ConfigureAwait(false))
        {
            throw new DemoUploadException(
                $"'{displayName}' did not contain a CS2 demo. "
                    + "Only Counter-Strike 2 demos are supported."
            );
        }

        state.TotalDemoBytes += length;
        state.Demos.Add(new DemoFileInput(displayName, path));
    }

    private static async Task CopyBoundedAsync(
        Stream input,
        string outputPath,
        string displayName,
        ExtractionState state,
        CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            await using var output = new FileStream(
                outputPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                useAsync: true
            );

            long written = 0;
            while (true)
            {
                var read = await input
                    .ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken)
                    .ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                written += read;
                if (written > MaxDemoBytes)
                {
                    throw new DemoUploadException(
                        $"'{displayName}' expands beyond the {MaxDemoBytes / (1024 * 1024)} MB per-demo limit."
                    );
                }

                if (state.TotalDemoBytes + written > MaxTotalDemoBytes)
                {
                    throw new DemoUploadException(
                        $"The upload expands beyond the {MaxTotalDemoBytes / (1024 * 1024 * 1024)} GB total demo limit."
                    );
                }

                await output
                    .WriteAsync(buffer.AsMemory(0, read), cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static void CheckCompressionRatio(
        string name,
        long uncompressedLength,
        long compressedLength)
    {
        if (
            compressedLength > 0
            && uncompressedLength >= RatioCheckMinimumBytes
            && uncompressedLength / compressedLength > MaxCompressionRatio
        )
        {
            throw new DemoUploadException(
                $"'{name}' has an unsafe compression ratio and was rejected."
            );
        }
    }

    private static void CheckTotalBudget(
        string name,
        ExtractionState state,
        long additionalBytes)
    {
        if (additionalBytes < 0 || state.TotalDemoBytes + additionalBytes > MaxTotalDemoBytes)
        {
            throw new DemoUploadException(
                $"'{name}' would exceed the {MaxTotalDemoBytes / (1024 * 1024 * 1024)} GB total demo limit."
            );
        }
    }

    private static Stream OpenDecompressor(Stream input, CompressionKind kind) =>
        kind switch
        {
            CompressionKind.Gzip => new GZipStream(input, System.IO.Compression.CompressionMode.Decompress, leaveOpen: true),
            CompressionKind.Bzip2 => new BZip2Stream(input, SharpCompressionMode.Decompress, true),
            CompressionKind.Zstd => new DecompressionStream(input, leaveOpen: true),
            _ => input,
        };

    private static async Task<bool> HasDemoMagicAsync(
        string path,
        CancellationToken cancellationToken)
    {
        var magic = await SniffMagicAsync(path, cancellationToken).ConfigureAwait(false);
        return magic == FileMagic.RawDemo;
    }

    private static async Task<FileMagic> SniffMagicAsync(
        string path,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[8];
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            4096,
            useAsync: true
        );
        var read = await stream
            .ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)
            .ConfigureAwait(false);

        if (
            read >= 7
            && buffer[0] == (byte)'P'
            && buffer[1] == (byte)'B'
            && buffer[2] == (byte)'D'
            && buffer[3] == (byte)'E'
            && buffer[4] == (byte)'M'
            && buffer[5] == (byte)'S'
            && buffer[6] == (byte)'2'
        )
        {
            return FileMagic.RawDemo;
        }

        if (
            read >= 4
            && buffer[0] == 0x50
            && buffer[1] == 0x4B
            && buffer[2] is 0x03 or 0x05 or 0x07
            && buffer[3] is 0x04 or 0x06 or 0x08
        )
        {
            return FileMagic.Zip;
        }

        if (
            read >= 7
            && buffer[0] == (byte)'R'
            && buffer[1] == (byte)'a'
            && buffer[2] == (byte)'r'
            && buffer[3] == (byte)'!'
            && buffer[4] == 0x1A
            && buffer[5] == 0x07
        )
        {
            return FileMagic.Rar;
        }

        if (read >= 2 && buffer[0] == 0x1F && buffer[1] == 0x8B)
        {
            return FileMagic.Gzip;
        }

        if (
            read >= 3
            && buffer[0] == (byte)'B'
            && buffer[1] == (byte)'Z'
            && buffer[2] == (byte)'h'
        )
        {
            return FileMagic.Bzip2;
        }

        if (
            read >= 4
            && buffer[0] == 0x28
            && buffer[1] == 0xB5
            && buffer[2] == 0x2F
            && buffer[3] == 0xFD
        )
        {
            return FileMagic.Zstd;
        }

        return FileMagic.Unknown;
    }

    private static bool IsSupportedDemoEntry(string entryNameLower) =>
        entryNameLower.EndsWith(".dem", StringComparison.Ordinal)
        || entryNameLower.EndsWith(".dem.gz", StringComparison.Ordinal)
        || entryNameLower.EndsWith(".dem.bz2", StringComparison.Ordinal)
        || entryNameLower.EndsWith(".dem.zst", StringComparison.Ordinal);

    /// <summary>
    /// Reads the EOCD record's entry-count hint before ZipArchive loads the
    /// central directory. This rejects pathological archives cheaply.
    /// </summary>
    private static int? TryReadZipEntryCount(string path)
    {
        const int eocdSize = 22;
        using var stream = File.OpenRead(path);
        if (stream.Length < eocdSize)
        {
            return null;
        }

        var readSize = (int)Math.Min(stream.Length, eocdSize + ushort.MaxValue);
        stream.Seek(-readSize, SeekOrigin.End);
        var buffer = new byte[readSize];
        stream.ReadExactly(buffer);

        for (var index = buffer.Length - eocdSize; index >= 0; index--)
        {
            if (
                buffer[index] == 0x50
                && buffer[index + 1] == 0x4B
                && buffer[index + 2] == 0x05
                && buffer[index + 3] == 0x06
            )
            {
                return BitConverter.ToUInt16(buffer, index + 10);
            }
        }

        return null;
    }

    private static CompressionKind CompressionFromName(string entryNameLower) =>
        entryNameLower switch
        {
            _ when entryNameLower.EndsWith(".gz", StringComparison.Ordinal) => CompressionKind.Gzip,
            _ when entryNameLower.EndsWith(".bz2", StringComparison.Ordinal) => CompressionKind.Bzip2,
            _ when entryNameLower.EndsWith(".zst", StringComparison.Ordinal) => CompressionKind.Zstd,
            _ => CompressionKind.None,
        };

    private static string StripCompressionSuffix(string name)
    {
        var stripped = name;
        foreach (var suffix in new[] { ".gz", ".bz2", ".zst" })
        {
            if (stripped.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                stripped = stripped[..^suffix.Length];
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(stripped))
        {
            return "demo.dem";
        }

        return stripped.EndsWith(".dem", StringComparison.OrdinalIgnoreCase)
            ? stripped
            : $"{stripped}.dem";
    }

    private static string DisplayName(string name)
    {
        var fileName = Path.GetFileName(name);
        return string.IsNullOrWhiteSpace(fileName) ? "upload" : fileName;
    }
}
