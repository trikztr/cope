namespace Cope.Analysis;

/// <summary>Result of analyzing one Counter-Strike 2 demo.</summary>
public sealed record MatchAnalysis(
    MatchSummary Match,
    IReadOnlyList<PlayerStats> Players,
    IReadOnlyList<string> Warnings);

/// <summary>Match-level metadata and totals.</summary>
public sealed record MatchSummary(
    string FileName,
    string Map,
    string Server,
    int Rounds,
    double DurationSeconds,
    long ParseMilliseconds,
    int? ScoreCt,
    int? ScoreT,
    bool HasUserCommands,
    int DemoBuild,
    int DemoCount);

/// <summary>Per-player metrics for the stats table.</summary>
public sealed record PlayerStats(
    string Name,
    string SteamId,
    string Team,
    bool IsBot,
    int Demos,
    int Duels,
    int Won,
    double? WinPercent,
    int ShotsFired,
    int ShotsHit,
    int ShotsMissed,
    double? HitPercent,
    int InaccurateShots,
    double? AccuracyPercent,
    double? MissedPerDuel,
    double? WonDuelAccuracyPercent,
    double? LostDuelAccuracyPercent,
    double? InaccuratePercent,
    double? InaccurateHitPercent,
    double? FirstShotInaccuratePercent,
    double? FirstShotSpeedAvg,
    double? FirstShotStoppedPercent,
    double? AvgSpeed2s,
    double? Apm);
