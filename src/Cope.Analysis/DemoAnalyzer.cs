using System.Diagnostics;
using DemoFile;
using DemoFile.Game.Cs;

namespace Cope.Analysis;

/// <summary>
/// Parses a CS2 demo and computes per-player aim, movement and duel statistics.
/// The analyzer is single-use: create one instance per demo.
/// </summary>
public sealed class DemoAnalyzer
{
    private const int TickRate = 64;
    private const int HurtMatchWindowTicks = 8;
    private const int DuelWindowTicks = 5 * TickRate; // shots considered around a kill/death
    private const int ShotHistoryTicks = 10 * TickRate;
    private const int SpeedWindowTicks = 128; // 2s

    private readonly CsDemoParser _demo = new();
    private readonly Dictionary<uint, PlayerAccumulator> _players = new();

    private bool _live;
    private bool _hasRoundEvents;
    private bool _sawAnyUserCommand;
    private int _rounds;
    private long _firstTick = -1;
    private long _lastTick = -1;
    private CCSGameRules? _rules;

    internal IReadOnlyCollection<PlayerAccumulator> RawPlayers => _players.Values;
    internal bool SawUserCommands => _sawAnyUserCommand;

    public DemoAnalyzer()
    {
        _demo.Source1GameEvents.RoundStart += _ =>
        {
            _hasRoundEvents = true;
            _live = false;
            foreach (var player in _players.Values)
            {
                player.ResetEngagement();
            }
        };

        _demo.Source1GameEvents.RoundFreezeEnd += _ =>
        {
            if (TryGetRules()?.WarmupPeriod != true)
            {
                _live = true;
            }
        };

        _demo.Source1GameEvents.RoundEnd += _ =>
        {
            _live = false;
            if (TryGetRules()?.WarmupPeriod != true)
            {
                _rounds++;
            }
        };

        _demo.Source1GameEvents.WeaponFire += OnWeaponFire;
        _demo.Source1GameEvents.PlayerHurt += OnPlayerHurt;
        _demo.Source1GameEvents.PlayerDeath += OnPlayerDeath;

        _demo.UserCmdEvents.UserCmd += OnUserCommand;
        _demo.PacketEvents.NetTick += _ => OnTick();
    }

    public async Task<MatchAnalysis> AnalyzeAsync(
        Stream demoStream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var reader = DemoFileReader.Create(_demo, demoStream);
        await reader.ReadAllAsync(cancellationToken).ConfigureAwait(false);
        stopwatch.Stop();

        UpdateIdentities();
        FinalizeApm();

        var players = _players.Values
            .Where(player => player.HasMeaningfulStats || player.Team is "CT" or "T")
            .Select(BuildPlayerStats)
            .OrderBy(player => player.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var warnings = new List<string>();
        if (!_sawAnyUserCommand)
        {
            warnings.Add(
                "No player input commands were found (demos recorded before CS2's 2026-11-11 update). "
                    + "APM uses networked button states instead."
            );
        }

        if (players.Count == 0)
        {
            warnings.Add("No players with gameplay data were found in this sample.");
        }

        if (!_hasRoundEvents)
        {
            warnings.Add("No round events were found; combat stats cover the whole sample.");
        }

        if (players.All(player => player.ShotsFired == 0))
        {
            warnings.Add("No gun shots were found in this sample.");
        }

        var match = new MatchSummary(
            FileName: Path.GetFileName(fileName),
            Map: _demo.FileHeader?.MapName ?? "Unknown",
            Server: _demo.FileHeader?.ServerName ?? "",
            Rounds: _rounds > 0 ? _rounds : TryGetRules()?.TotalRoundsPlayed ?? 0,
            DurationSeconds: _firstTick >= 0 && _lastTick >= _firstTick
                ? (_lastTick - _firstTick) / (double)TickRate
                : 0,
            ParseMilliseconds: stopwatch.ElapsedMilliseconds,
            ScoreCt: TryGetTeamScore(CSTeamNumber.CounterTerrorist),
            ScoreT: TryGetTeamScore(CSTeamNumber.Terrorist),
            HasUserCommands: _sawAnyUserCommand,
            DemoBuild: _demo.FileHeader?.BuildNum ?? 0,
            DemoCount: 1
        );

        return new MatchAnalysis(match, players, warnings);
    }

    private void OnTick()
    {
        var tick = _demo.CurrentGameTick.Value;
        if (_firstTick < 0)
        {
            _firstTick = tick;
        }

        _lastTick = tick;

        foreach (var controller in _demo.Players)
        {
            if (controller.PlayerPawn is not { } pawn)
            {
                continue;
            }

            var player = Resolve(controller);
            if (player is null)
            {
                continue;
            }

            if (!pawn.IsAlive)
            {
                player.HasPosition = false;
                player.ButtonState = InputButtons.None;
                continue;
            }

            if (_live)
            {
                player.AliveLiveSeconds += 1.0 / TickRate;
            }

            var buttons = GetPawnButtons(pawn);
            if (buttons != InputButtons.None)
            {
                player.HasButtonData = true;
            }

            if (!_sawAnyUserCommand)
            {
                if (_live)
                {
                    player.ButtonActions += WeaponData.CountPressedActions(buttons & ~player.ButtonState);
                }

                player.ButtonState = buttons;
            }

            var origin = pawn.Origin;
            if (player.HasPosition)
            {
                var tickDelta = tick - player.LastPositionTick;
                if (tickDelta is >= 1 and <= 8)
                {
                    var dx = origin.X - player.LastX;
                    var dy = origin.Y - player.LastY;
                    var speed = (float)(Math.Sqrt(dx * dx + dy * dy) * TickRate / tickDelta);
                    if (speed <= 1000)
                    {
                        player.SpeedHistory.Add(tick, speed);
                    }
                    else
                    {
                        // Respawning or being teleported is not movement.
                        player.SpeedHistory.Clear();
                    }
                }
                else
                {
                    player.SpeedHistory.Clear();
                }
            }

            player.LastX = origin.X;
            player.LastY = origin.Y;
            player.LastPositionTick = tick;
            player.HasPosition = true;
        }
    }

    private void OnWeaponFire(Source1WeaponFireEvent e)
    {
        if (!WeaponData.IsGun(e.Weapon) || !ShouldCountCombat())
        {
            return;
        }

        var controller = e.Player;
        if (controller is null)
        {
            return;
        }

        var player = Resolve(controller);
        if (player is null)
        {
            return;
        }

        var tick = _demo.CurrentGameTick.Value;
        var knownSpeed = TryGetShotSpeed(player, controller, tick, out var speed);
        var threshold = WeaponData.GetAccuracyThreshold(e.Weapon);
        var inaccurate = knownSpeed && speed > threshold;
        var isFirstShot = player.IsFirstShot(tick);

        player.LastShotTick = tick;
        player.ShotsFired++;

        if (knownSpeed)
        {
            player.KnownSpeedShots++;
            if (inaccurate)
            {
                player.InaccurateShots++;
            }

            if (isFirstShot)
            {
                player.FirstShotSpeedCount++;
                player.FirstShotSpeedSum += speed;
                if (inaccurate)
                {
                    player.FirstShotsInaccurate++;
                }
                else
                {
                    player.FirstShotsStopped++;
                }
            }

            if (player.SpeedHistory.TryAverage(tick, speed, SpeedWindowTicks / 4, out var averageSpeed2s))
            {
                player.Speed2sCount++;
                player.Speed2sSum += averageSpeed2s;
            }
        }

        player.PendingShots.Enqueue(
            new PendingShot
            {
                Tick = tick,
                MatchKey = WeaponData.MatchKey(e.Weapon),
                Inaccurate = inaccurate,
            }
        );

        TrimPendingShots(player, tick);
    }

    private void OnPlayerHurt(Source1PlayerHurtEvent e)
    {
        if (!ShouldCountCombat())
        {
            return;
        }

        var attacker = e.Attacker;
        var victim = e.Player;
        if (attacker is null || victim is null || attacker.EntityIndex == victim.EntityIndex)
        {
            return;
        }

        var player = Resolve(attacker);
        if (player is null)
        {
            return;
        }

        var tick = _demo.CurrentGameTick.Value;
        TrimPendingShots(player, tick);
        var matchKey = WeaponData.MatchKey(e.Weapon);

        // Work from newest to oldest: pellets from one shotgun blast belong to one shot.
        foreach (var shot in player.PendingShots.Reverse())
        {
            if (tick - shot.Tick > HurtMatchWindowTicks)
            {
                break;
            }

            if (shot.MatchKey != matchKey)
            {
                continue;
            }

            if (shot.Hit)
            {
                return;
            }

            shot.Hit = true;
            player.ShotsHit++;
            if (shot.Inaccurate)
            {
                player.InaccurateHits++;
            }

            return;
        }
    }

    private void OnPlayerDeath(Source1PlayerDeathEvent e)
    {
        if (!ShouldCountCombat())
        {
            return;
        }

        var victim = e.Player;
        if (victim is null)
        {
            return;
        }

        var victimPlayer = Resolve(victim);
        if (victimPlayer is null)
        {
            return;
        }

        var attacker = e.Attacker;
        if (attacker is not null && attacker.EntityIndex != victim.EntityIndex)
        {
            var attackerPlayer = Resolve(attacker);
            if (attackerPlayer is not null)
            {
                var deathTick = _demo.CurrentGameTick.Value;
                attackerPlayer.Kills++;
                victimPlayer.Deaths++;
                AccumulateDuelWindow(attackerPlayer, deathTick, won: true);
                AccumulateDuelWindow(victimPlayer, deathTick, won: false);
            }
        }

        victimPlayer.ResetEngagement();
    }

    private static void AccumulateDuelWindow(PlayerAccumulator player, long deathTick, bool won)
    {
        foreach (var shot in player.PendingShots)
        {
            var age = deathTick - shot.Tick;
            if (age < 0 || age > DuelWindowTicks)
            {
                continue;
            }

            if (won)
            {
                player.WonDuelShots++;
                if (shot.Hit)
                {
                    player.WonDuelHits++;
                }
            }
            else
            {
                player.LostDuelShots++;
                if (shot.Hit)
                {
                    player.LostDuelHits++;
                }
            }
        }
    }

    private void OnUserCommand(UserCmd command)
    {
        _sawAnyUserCommand = true;

        var controller = command.GetController(_demo);
        if (controller is null)
        {
            return;
        }

        var player = Resolve(controller);
        if (player is null)
        {
            return;
        }

        player.HasUserCommands = true;
        var isLiveInput = _live && controller.PlayerPawn?.IsAlive == true;

        if (isLiveInput)
        {
            var pressed = command.Buttons & ~player.CommandButtonState;
            player.CommandActions += WeaponData.CountPressedActions(pressed);

            var weaponSelect = command.Command.Base?.Weaponselect ?? 0;
            if (weaponSelect > 0)
            {
                if (player.LastWeaponSelect >= 0 && weaponSelect != player.LastWeaponSelect)
                {
                    player.CommandActions++;
                }

                player.LastWeaponSelect = weaponSelect;
            }
        }

        player.CommandButtonState = command.Buttons;
    }

    private bool TryGetShotSpeed(
        PlayerAccumulator player,
        CCSPlayerController controller,
        long tick,
        out float speed)
    {
        speed = 0;

        if (controller.PlayerPawn is not { } pawn || !pawn.IsAlive || !player.HasPosition)
        {
            return false;
        }

        var tickDelta = tick - player.LastPositionTick;
        if (tickDelta is < 0 or > 8)
        {
            return false;
        }

        // NetTick samples the previous entity state. A weapon_fire event fires after the
        // current tick's entity update, so a zero delta still represents one tick of motion.
        var elapsedTicks = Math.Max(1, tickDelta);
        var origin = pawn.Origin;
        var dx = origin.X - player.LastX;
        var dy = origin.Y - player.LastY;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        speed = (float)(distance * TickRate / elapsedTicks);

        if (speed > 1000)
        {
            player.SpeedHistory.Clear();
            return false;
        }

        return true;
    }

    private void TrimPendingShots(PlayerAccumulator player, long tick)
    {
        while (player.PendingShots.Count > 0 && tick - player.PendingShots.Peek().Tick > ShotHistoryTicks)
        {
            player.PendingShots.Dequeue();
        }
    }

    private bool ShouldCountCombat()
    {
        var rules = TryGetRules();
        if (rules is { WarmupPeriod: true } or { FreezePeriod: true })
        {
            return false;
        }

        return !_hasRoundEvents || _live;
    }

    private PlayerAccumulator? Resolve(CCSPlayerController controller)
    {
        if (controller.PlayerInfo?.Ishltv == true)
        {
            return null;
        }

        var key = controller.EntityIndex.Value;
        if (!_players.TryGetValue(key, out var player))
        {
            player = new PlayerAccumulator(key);
            _players[key] = player;
        }

        player.UpdateIdentity(controller);
        return player;
    }

    private void UpdateIdentities()
    {
        foreach (var controller in _demo.PlayersIncludingDisconnected)
        {
            Resolve(controller);
        }
    }

    private void FinalizeApm()
    {
        foreach (var player in _players.Values)
        {
            var actions = player.HasUserCommands
                ? player.CommandActions
                : !_sawAnyUserCommand && player.HasButtonData
                    ? player.ButtonActions
                    : (int?)null;

            player.ApmActions = actions;
            player.ApmSeconds = actions is null ? 0 : player.AliveLiveSeconds;
        }
    }

    private CCSGameRules? TryGetRules()
    {
        if (_rules is not null)
        {
            return _rules;
        }

        try
        {
            _rules = _demo.GameRules;
            return _rules;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private int? TryGetTeamScore(CSTeamNumber teamNumber)
    {
        try
        {
            return teamNumber == CSTeamNumber.CounterTerrorist
                ? _demo.TeamCounterTerrorist.Score
                : _demo.TeamTerrorist.Score;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static InputButtons GetPawnButtons(CCSPlayerPawn pawn)
    {
#pragma warning disable CS0618 // Only populated by demos recorded before CS2 build 14197.
        return pawn.InputButtons;
#pragma warning restore CS0618
    }

    internal static PlayerStats BuildPlayerStats(PlayerAccumulator player)
    {
        var duels = player.Kills + player.Deaths;
        var missed = player.ShotsFired - player.ShotsHit;
        var duelShots = player.WonDuelShots + player.LostDuelShots;
        var duelHits = player.WonDuelHits + player.LostDuelHits;

        return new PlayerStats(
            Name: player.Name,
            SteamId: player.SteamId,
            Team: player.DemoCount > 1
                ? "Mixed"
                : player.InitialSide switch
                {
                    "CT" => "Team A",
                    "T" => "Team B",
                    _ => "—",
                },
            IsBot: player.IsBot,
            Demos: player.DemoCount,
            Duels: duels,
            Won: player.Kills,
            WinPercent: Percent(player.Kills, duels),
            ShotsFired: player.ShotsFired,
            ShotsHit: player.ShotsHit,
            ShotsMissed: missed,
            HitPercent: Percent(player.ShotsHit, player.ShotsFired),
            InaccurateShots: player.InaccurateShots,
            AccuracyPercent: Percent(duelHits, duelShots),
            MissedPerDuel: duels > 0 ? missed / (double)duels : null,
            WonDuelAccuracyPercent: Percent(player.WonDuelHits, player.WonDuelShots),
            LostDuelAccuracyPercent: Percent(player.LostDuelHits, player.LostDuelShots),
            InaccuratePercent: Percent(player.InaccurateShots, player.KnownSpeedShots),
            InaccurateHitPercent: Percent(player.InaccurateHits, player.InaccurateShots),
            FirstShotInaccuratePercent: Percent(
                player.FirstShotsInaccurate,
                player.FirstShotSpeedCount
            ),
            FirstShotSpeedAvg: Average(player.FirstShotSpeedSum, player.FirstShotSpeedCount),
            FirstShotStoppedPercent: Percent(
                player.FirstShotsStopped,
                player.FirstShotSpeedCount
            ),
            AvgSpeed2s: Average(player.Speed2sSum, player.Speed2sCount),
            Apm: player.ApmActions is not null && player.ApmSeconds > 0
                ? player.ApmActions.Value / (player.ApmSeconds / 60.0)
                : null
        );
    }

    private static double? Percent(int numerator, int denominator) =>
        denominator > 0 ? numerator * 100.0 / denominator : null;

    private static double? Average(double sum, int count) =>
        count > 0 ? sum / count : null;
}
