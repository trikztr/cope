namespace Cope.Analysis;

/// <summary>A demo file on disk, ready to be parsed.</summary>
public sealed record DemoFileInput(string FileName, string FilePath);

/// <summary>
/// Parses one or more demos and merges per-player raw counters so a player's
/// sample size can span multiple matches.
/// </summary>
public sealed class DemoBatchAnalyzer
{
    public async Task<MatchAnalysis> AnalyzeAsync(
        IReadOnlyList<DemoFileInput> demos,
        CancellationToken cancellationToken = default)
    {
        if (demos.Count == 0)
        {
            throw new ArgumentException("At least one demo is required.", nameof(demos));
        }

        var analyses = new List<MatchAnalysis>(demos.Count);
        var mergedPlayers = new Dictionary<string, PlayerAccumulator>(StringComparer.OrdinalIgnoreCase);
        var appearances = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);

        for (var demoIndex = 0; demoIndex < demos.Count; demoIndex++)
        {
            var input = demos[demoIndex];
            var analyzer = new DemoAnalyzer();

            await using var stream = File.OpenRead(input.FilePath);
            var analysis = await analyzer
                .AnalyzeAsync(stream, input.FileName, cancellationToken)
                .ConfigureAwait(false);
            analyses.Add(analysis);

            foreach (var rawPlayer in analyzer.RawPlayers)
            {
                var key = PlayerKey(rawPlayer);
                if (!mergedPlayers.TryGetValue(key, out var target))
                {
                    target = rawPlayer;
                    mergedPlayers[key] = target;
                    appearances[key] = new HashSet<int>();
                }
                else
                {
                    target.MergeFrom(rawPlayer);
                }

                appearances[key].Add(demoIndex);
            }
        }

        foreach (var (key, player) in mergedPlayers)
        {
            player.DemoCount = appearances[key].Count;
        }

        var players = mergedPlayers.Values
            .Select(DemoAnalyzer.BuildPlayerStats)
            .OrderBy(player => player.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var warnings = analyses
            .SelectMany(analysis => analysis.Warnings)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (demos.Count > 1)
        {
            warnings.Add(
                $"Aggregated {demos.Count} demos. Team is shown as Mixed for players who appear in more than one demo."
            );
        }

        var maps = analyses
            .Select(analysis => analysis.Match.Map)
            .Where(map => !string.IsNullOrWhiteSpace(map))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var servers = analyses
            .Select(analysis => analysis.Match.Server)
            .Where(server => !string.IsNullOrWhiteSpace(server))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var hasUserCommands = analyses.All(analysis => analysis.Match.HasUserCommands);
        if (analyses.Any(analysis => analysis.Match.HasUserCommands) && !hasUserCommands)
        {
            warnings.Add(
                "Some demos have full input commands and some do not; APM falls back to networked buttons where needed."
            );
        }

        var singleDemo = demos.Count == 1;
        var match = new MatchSummary(
            FileName: singleDemo ? demos[0].FileName : $"{demos.Count} demos",
            Map: maps.Count == 1 ? maps[0] : "Multiple maps",
            Server: servers.Count switch
            {
                0 => "",
                1 => servers[0],
                _ => "Multiple servers",
            },
            Rounds: analyses.Sum(analysis => analysis.Match.Rounds),
            DurationSeconds: analyses.Sum(analysis => analysis.Match.DurationSeconds),
            ParseMilliseconds: analyses.Sum(analysis => analysis.Match.ParseMilliseconds),
            ScoreCt: singleDemo ? analyses[0].Match.ScoreCt : null,
            ScoreT: singleDemo ? analyses[0].Match.ScoreT : null,
            HasUserCommands: hasUserCommands,
            DemoBuild: singleDemo ? analyses[0].Match.DemoBuild : 0,
            DemoCount: demos.Count
        );

        return new MatchAnalysis(match, players, warnings);
    }

    private static string PlayerKey(PlayerAccumulator player) =>
        !string.IsNullOrEmpty(player.SteamId)
            ? $"steam:{player.SteamId}"
            : $"name:{player.Name.Trim()}";
}
