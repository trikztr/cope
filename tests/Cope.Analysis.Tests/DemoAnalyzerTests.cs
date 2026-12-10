using Cope.Analysis;

namespace Cope.Analysis.Tests;

public sealed class WeaponDataTests
{
    [Theory]
    [InlineData("weapon_ak47", 73.1f)]
    [InlineData("weapon_m4a1_silencer", 76.5f)]
    [InlineData("weapon_awp", 68f)]
    [InlineData("weapon_negev", 51f)]
    public void AccuracyThresholdUsesWeaponMovementSpeed(string weapon, float expected)
    {
        Assert.Equal(expected, WeaponData.GetAccuracyThreshold(weapon), precision: 1);
    }

    [Theory]
    [InlineData("weapon_ak47", true)]
    [InlineData("weapon_usp_silencer", true)]
    [InlineData("weapon_deagle", true)]
    [InlineData("weapon_knife", false)]
    [InlineData("weapon_knife_falchion", false)]
    [InlineData("weapon_hegrenade", false)]
    [InlineData("weapon_molotov", false)]
    [InlineData("weapon_taser", false)]
    public void OnlyGunsCountAsShots(string weapon, bool expected)
    {
        Assert.Equal(expected, WeaponData.IsGun(weapon));
    }

    [Fact]
    public void SilencedUspHurtNameMatchesFireName()
    {
        Assert.Equal(WeaponData.MatchKey("usp_silencer"), WeaponData.MatchKey("hkp2000"));
        Assert.Equal(WeaponData.MatchKey("weapon_usp_silencer"), WeaponData.MatchKey("hkp2000"));
    }
}

public sealed class PlayerAccumulatorTests
{
    [Fact]
    public void FirstShotIsBasedOnHalfSecondGap()
    {
        var player = new PlayerAccumulator(1);

        Assert.True(player.IsFirstShot(100));

        player.LastShotTick = 100;
        Assert.False(player.IsFirstShot(132));
        Assert.True(player.IsFirstShot(133));
    }

    [Fact]
    public void ResetEngagementMakesNextShotFirstAgain()
    {
        var player = new PlayerAccumulator(1) { LastShotTick = 1000 };

        player.ResetEngagement();

        Assert.True(player.IsFirstShot(1001));
        Assert.Empty(player.PendingShots);
    }

    [Fact]
    public void MergeSumsRawCountersAndApmTime()
    {
        var first = new PlayerAccumulator(1)
        {
            ShotsFired = 10,
            ShotsHit = 4,
            InaccurateShots = 3,
            Kills = 2,
            ApmActions = 100,
            ApmSeconds = 60,
        };
        var second = new PlayerAccumulator(2)
        {
            ShotsFired = 20,
            ShotsHit = 6,
            InaccurateShots = 5,
            Kills = 1,
            ApmActions = 50,
            ApmSeconds = 30,
        };

        first.MergeFrom(second);

        Assert.Equal(30, first.ShotsFired);
        Assert.Equal(10, first.ShotsHit);
        Assert.Equal(8, first.InaccurateShots);
        Assert.Equal(3, first.Kills);
        Assert.Equal(150, first.ApmActions);
        Assert.Equal(90, first.ApmSeconds);
    }
}

public sealed class DemoBatchAnalyzerTests
{
    [Fact]
    public async Task AggregatesTheSameDemoTwice()
    {
        var path = Environment.GetEnvironmentVariable("COPE_TEST_DEMO");
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        var input = new DemoFileInput(Path.GetFileName(path), path);
        var result = await new DemoBatchAnalyzer().AnalyzeAsync(new[] { input, input });

        Assert.Equal(2, result.Match.DemoCount);
        Assert.NotEmpty(result.Players);
        Assert.All(result.Players, player => Assert.Equal(2, player.Demos));
        Assert.All(result.Players, player => Assert.Equal("Mixed", player.Team));
    }
}

public sealed class DemoAnalyzerIntegrationTests
{
    [Fact]
    public async Task AnalyzesRealDemoWithConsistentMetrics()
    {
        var path = Environment.GetEnvironmentVariable("COPE_TEST_DEMO");
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        await using var stream = File.OpenRead(path);
        var result = await new DemoAnalyzer().AnalyzeAsync(stream, Path.GetFileName(path));

        Assert.NotEmpty(result.Players);
        Assert.True(result.Match.Rounds >= 0);
        Assert.True(result.Match.ParseMilliseconds >= 0);

        foreach (var player in result.Players)
        {
            Assert.True(player.ShotsFired >= 0);
            Assert.True(player.ShotsHit >= 0);
            Assert.Equal(player.ShotsFired - player.ShotsHit, player.ShotsMissed);
            Assert.InRange(player.ShotsHit, 0, player.ShotsFired);
            Assert.True(player.Won >= 0);
            Assert.True(player.Duels >= player.Won);

            if (player.HitPercent is { } hitPercent)
            {
                Assert.InRange(hitPercent, 0, 100);
            }

            if (player.AccuracyPercent is { } accuracy)
            {
                Assert.InRange(accuracy, 0, 100);
            }

            if (player.WonDuelAccuracyPercent is { } wonAccuracy)
            {
                Assert.InRange(wonAccuracy, 0, 100);
            }

            if (player.LostDuelAccuracyPercent is { } lostAccuracy)
            {
                Assert.InRange(lostAccuracy, 0, 100);
            }

            if (player.MissedPerDuel is { } missedPerDuel)
            {
                Assert.True(missedPerDuel >= 0);
            }

            Assert.True(player.InaccurateShots >= 0);
            Assert.True(player.Demos >= 1);
            Assert.Contains(player.Team, new[] { "Team A", "Team B", "Mixed", "—" });

            if (player.WinPercent is { } winPercent)
            {
                Assert.InRange(winPercent, 0, 100);
            }

            if (player.InaccuratePercent is { } inaccuratePercent)
            {
                Assert.InRange(inaccuratePercent, 0, 100);
            }

            if (player.Apm is { } apm)
            {
                Assert.True(apm >= 0);
            }
        }

        Assert.Contains(result.Players, player => player.ShotsFired > 0);
    }
}
