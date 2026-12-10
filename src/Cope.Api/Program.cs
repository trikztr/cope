using Cope.Analysis;
using Cope.Api;
using DemoFile;
using Microsoft.AspNetCore.Http.Features;

const long maxRequestBytes = 4L * 1024 * 1024 * 1024;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = maxRequestBytes;
});

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = maxRequestBytes;
    options.MemoryBufferThreshold = 1024 * 1024;
    options.ValueLengthLimit = 1024 * 1024;
    options.MultipartHeadersLengthLimit = 64 * 1024;
});

builder.Services.AddProblemDetails();

var app = builder.Build();

// Parsing a demo uses several hundred MB of memory; serialize analyses so
// concurrent uploads cannot exhaust memory on a normal desktop.
var parseGate = new SemaphoreSlim(1, 1);

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/api/{**path}", () => Results.NotFound());

app.MapPost(
    "/api/analyze",
    async (HttpRequest request, string? fileName, CancellationToken cancellationToken) =>
    {
        var displayName = string.IsNullOrWhiteSpace(fileName) ? "upload.dem" : fileName;
        var workDirectory = Path.Combine(
            Path.GetTempPath(),
            "cope",
            Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(workDirectory);

        try
        {
            if (request.ContentLength is > maxRequestBytes)
            {
                return Results.Problem(
                    title: "Upload is too large",
                    detail: "The maximum upload size is 4 GB.",
                    statusCode: StatusCodes.Status413PayloadTooLarge
                );
            }

            var uploads = new List<UploadedFile>();

            if (request.HasFormContentType)
            {
                IFormCollection form;
                try
                {
                    form = await request.ReadFormAsync(cancellationToken);
                }
                catch (InvalidDataException)
                {
                    return Results.Problem(
                        title: "Invalid upload",
                        detail: "The multipart upload could not be read.",
                        statusCode: StatusCodes.Status400BadRequest
                    );
                }

                if (form.Files.Count == 0)
                {
                    return Results.Problem(
                        title: "No files",
                        detail: "Attach at least one demo or archive.",
                        statusCode: StatusCodes.Status400BadRequest
                    );
                }

                if (form.Files.Count > 25)
                {
                    return Results.Problem(
                        title: "Too many files",
                        detail: "Upload at most 25 files at a time.",
                        statusCode: StatusCodes.Status400BadRequest
                    );
                }

                long uploadedBytes = 0;
                for (var index = 0; index < form.Files.Count; index++)
                {
                    var file = form.Files[index];
                    if (file.Length == 0)
                    {
                        continue;
                    }

                    uploadedBytes += file.Length;
                    if (uploadedBytes > maxRequestBytes)
                    {
                        return Results.Problem(
                            title: "Upload is too large",
                            detail: "The maximum combined upload size is 4 GB.",
                            statusCode: StatusCodes.Status413PayloadTooLarge
                        );
                    }

                    var uploadPath = Path.Combine(workDirectory, $"upload-{index:D3}.bin");
                    await using (var output = new FileStream(
                        uploadPath,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None,
                        bufferSize: 81920,
                        useAsync: true
                    ))
                    await using (var input = file.OpenReadStream())
                    {
                        await input.CopyToAsync(output, cancellationToken);
                    }

                    uploads.Add(new UploadedFile(file.FileName, uploadPath));
                }
            }
            else
            {
                var uploadPath = Path.Combine(workDirectory, "upload.bin");
                await using (var output = new FileStream(
                    uploadPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    useAsync: true
                ))
                {
                    await request.Body.CopyToAsync(output, cancellationToken);
                }

                var length = new FileInfo(uploadPath).Length;
                if (length == 0)
                {
                    return Results.Problem(
                        title: "Empty upload",
                        detail: "The uploaded file was empty.",
                        statusCode: StatusCodes.Status400BadRequest
                    );
                }

                if (length > maxRequestBytes)
                {
                    return Results.Problem(
                        title: "Upload is too large",
                        detail: "The maximum upload size is 4 GB.",
                        statusCode: StatusCodes.Status413PayloadTooLarge
                    );
                }

                uploads.Add(new UploadedFile(displayName, uploadPath));
            }

            if (uploads.Count == 0)
            {
                return Results.Problem(
                    title: "No files",
                    detail: "Attach at least one demo or archive.",
                    statusCode: StatusCodes.Status400BadRequest
                );
            }

            await parseGate.WaitAsync(cancellationToken);
            try
            {
                var extraction = await new DemoUploadExtractor().ExtractAsync(
                    uploads,
                    workDirectory,
                    cancellationToken
                );

                var analysis = await new DemoBatchAnalyzer().AnalyzeAsync(
                    extraction.Demos,
                    cancellationToken
                );

                if (extraction.Warnings.Count > 0)
                {
                    analysis = analysis with
                    {
                        Warnings = analysis
                            .Warnings.Concat(extraction.Warnings)
                            .Distinct(StringComparer.Ordinal)
                            .ToList(),
                    };
                }

                return Results.Ok(analysis);
            }
            finally
            {
                parseGate.Release();
            }
        }
        catch (DemoUploadException exception)
        {
            return Results.Problem(
                title: "Could not read upload",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest
            );
        }
        catch (OperationCanceledException)
        {
            return Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (BadHttpRequestException exception)
        {
            return Results.Problem(
                title: "Invalid upload",
                detail: exception.Message,
                statusCode: exception.StatusCode
            );
        }
        catch (InvalidDemoException exception)
        {
            return Results.Problem(
                title: "Not a valid CS2 demo",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest
            );
        }
        catch (InvalidDataException exception)
        {
            return Results.Problem(
                title: "Corrupt archive",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest
            );
        }
        catch (NotSupportedException exception)
        {
            return Results.Problem(
                title: "Unsupported archive",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest
            );
        }
        catch (Exception exception)
        {
            app.Logger.LogError(exception, "Failed to analyze uploaded demo(s)");
            return Results.Problem(
                title: "Could not analyze demo",
                detail: exception.Message,
                statusCode: StatusCodes.Status500InternalServerError
            );
        }
        finally
        {
            try
            {
                Directory.Delete(workDirectory, recursive: true);
            }
            catch (IOException)
            {
                // A leftover temp directory is harmless; the OS will clean it up eventually.
            }
        }
    }
);

app.MapFallbackToFile("index.html");

app.Run();
