using DemoFile.Game.Cs;

namespace Cope.Analysis;

internal sealed class PendingShot
{
    public required long Tick { get; init; }
    public required string MatchKey { get; init; }
    public required bool Inaccurate { get; init; }
    public bool Hit { get; set; }
}

internal sealed class SpeedHistory
{
    private const int MaxSamples = 160;
    private readonly Queue<(long Tick, float Speed)> _samples = new();

    public void Add(long tick, float speed)
    {
        _samples.Enqueue((tick, speed));
        while (_samples.Count > MaxSamples || (tick - _samples.Peek().Tick) > 160)
        {
            _samples.Dequeue();
        }
    }

    public bool TryAverage(long tick, float currentSpeed, int minSamples, out double average)
    {
        var sum = (double)currentSpeed;
        var count = 1;
        foreach (var sample in _samples)
        {
            if (tick - sample.Tick > 128)
            {
                continue;
            }

            if (sample.Tick > tick)
            {
                continue;
            }

            sum += sample.Speed;
            count++;
        }

        if (count < minSamples)
        {
            average = 0;
            return false;
        }

        average = sum / count;
        return true;
    }

    public void Clear() => _samples.Clear();
}

internal sealed class PlayerAccumulator
{
    public PlayerAccumulator(uint entityIndex) => EntityIndex = entityIndex;

    public uint EntityIndex { get; }
    public string Name { get; private set; } = "Unknown";
    public string SteamId { get; private set; } = "";
    public string Team { get; private set; } = "—";
    public string? InitialSide { get; private set; }
    public bool IsBot { get; private set; }
    public int DemoCount { get; set; } = 1;

    public int Kills { get; set; }
    public int Deaths { get; set; }

    public int ShotsFired { get; set; }
    public int ShotsHit { get; set; }
    public int KnownSpeedShots { get; set; }
    public int InaccurateShots { get; set; }
    public int InaccurateHits { get; set; }

    public int WonDuelShots { get; set; }
    public int WonDuelHits { get; set; }
    public int LostDuelShots { get; set; }
    public int LostDuelHits { get; set; }

    public int FirstShotSpeedCount { get; set; }
    public int FirstShotsInaccurate { get; set; }
    public int FirstShotsStopped { get; set; }
    public double FirstShotSpeedSum { get; set; }

    public int Speed2sCount { get; set; }
    public double Speed2sSum { get; set; }

    public int CommandActions { get; set; }
    public int ButtonActions { get; set; }
    public int? ApmActions { get; set; }
    public double ApmSeconds { get; set; }
    public double AliveLiveSeconds { get; set; }
    public bool HasUserCommands { get; set; }
    public bool HasButtonData { get; set; }

    public long LastShotTick { get; set; } = long.MinValue;
    public Queue<PendingShot> PendingShots { get; } = new();
    public SpeedHistory SpeedHistory { get; } = new();

    public bool HasPosition { get; set; }
    public double LastX { get; set; }
    public double LastY { get; set; }
    public long LastPositionTick { get; set; } = -1;

    public InputButtons ButtonState { get; set; }
    public InputButtons CommandButtonState { get; set; }
    public int LastWeaponSelect { get; set; } = -1;

    public bool HasMeaningfulStats =>
        Kills > 0
        || Deaths > 0
        || ShotsFired > 0
        || CommandActions > 0
        || ButtonActions > 0
        || AliveLiveSeconds > 0;

    public void UpdateIdentity(CCSPlayerController controller)
    {
        if (!string.IsNullOrWhiteSpace(controller.PlayerName))
        {
            Name = controller.PlayerName.Trim();
        }

        var info = controller.PlayerInfo;
        if (info is not null)
        {
            IsBot = info.Fakeplayer;
            SteamId = info.Steamid == 0 ? "" : info.Steamid.ToString();
        }

        switch (controller.CSTeamNum)
        {
            case CSTeamNumber.CounterTerrorist:
                Team = "CT";
                InitialSide ??= "CT";
                break;
            case CSTeamNumber.Terrorist:
                Team = "T";
                InitialSide ??= "T";
                break;
        }
    }

    public bool IsFirstShot(long tick) =>
        LastShotTick == long.MinValue || tick - LastShotTick > 32;

    /// <summary>Merges raw counters from another demo into this player.</summary>
    public void MergeFrom(PlayerAccumulator other)
    {
        if (string.IsNullOrWhiteSpace(Name) || Name == "Unknown")
        {
            Name = other.Name;
        }

        if (string.IsNullOrEmpty(SteamId))
        {
            SteamId = other.SteamId;
        }

        if (Team == "—")
        {
            Team = other.Team;
        }

        InitialSide ??= other.InitialSide;
        IsBot |= other.IsBot;
        DemoCount = Math.Max(DemoCount, other.DemoCount);

        Kills += other.Kills;
        Deaths += other.Deaths;

        ShotsFired += other.ShotsFired;
        ShotsHit += other.ShotsHit;
        KnownSpeedShots += other.KnownSpeedShots;
        InaccurateShots += other.InaccurateShots;
        InaccurateHits += other.InaccurateHits;

        WonDuelShots += other.WonDuelShots;
        WonDuelHits += other.WonDuelHits;
        LostDuelShots += other.LostDuelShots;
        LostDuelHits += other.LostDuelHits;

        FirstShotSpeedCount += other.FirstShotSpeedCount;
        FirstShotsInaccurate += other.FirstShotsInaccurate;
        FirstShotsStopped += other.FirstShotsStopped;
        FirstShotSpeedSum += other.FirstShotSpeedSum;

        Speed2sCount += other.Speed2sCount;
        Speed2sSum += other.Speed2sSum;

        CommandActions += other.CommandActions;
        ButtonActions += other.ButtonActions;
        AliveLiveSeconds += other.AliveLiveSeconds;
        HasUserCommands |= other.HasUserCommands;
        HasButtonData |= other.HasButtonData;

        if (other.ApmActions is not null)
        {
            ApmActions = (ApmActions ?? 0) + other.ApmActions.Value;
            ApmSeconds += other.ApmSeconds;
        }
    }

    public void ResetEngagement()
    {
        LastShotTick = long.MinValue;
        PendingShots.Clear();
        SpeedHistory.Clear();
        HasPosition = false;
        LastPositionTick = -1;
        ButtonState = InputButtons.None;
        CommandButtonState = InputButtons.None;
        LastWeaponSelect = -1;
    }
}
