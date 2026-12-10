using DemoFile.Game.Cs;

namespace Cope.Analysis;

/// <summary>
/// CS2 weapon facts that are needed by the analyzer but are not networked in demos.
/// Movement speeds are in units/second and follow the long-standing CS weapon values.
/// </summary>
internal static class WeaponData
{
    // 34% of a weapon's max speed is the point where movement inaccuracy begins.
    private const float AccurateSpeedFraction = 0.34f;

    /// <summary>Discrete inputs that count as an APM action.</summary>
    public const InputButtons ActionButtons =
        InputButtons.Attack
        | InputButtons.AttackSecondary
        | InputButtons.Jump
        | InputButtons.Duck
        | InputButtons.Forward
        | InputButtons.Back
        | InputButtons.MoveLeft
        | InputButtons.MoveRight
        | InputButtons.Walk
        | InputButtons.Reload
        | InputButtons.Use
        | InputButtons.Zoom;

    private static readonly Dictionary<string, float> MaxSpeeds = new(StringComparer.OrdinalIgnoreCase)
    {
        // Pistols
        ["glock"] = 240,
        ["hkp2000"] = 240,
        ["usp_silencer"] = 240,
        ["p250"] = 240,
        ["deagle"] = 230,
        ["elite"] = 240,
        ["fiveseven"] = 240,
        ["tec9"] = 240,
        ["cz75a"] = 240,
        ["revolver"] = 220,

        // SMGs
        ["mac10"] = 240,
        ["mp9"] = 240,
        ["mp7"] = 220,
        ["mp5sd"] = 235,
        ["ump45"] = 230,
        ["p90"] = 230,
        ["bizon"] = 240,

        // Rifles
        ["ak47"] = 215,
        ["galilar"] = 215,
        ["famas"] = 220,
        ["m4a1"] = 225,
        ["m4a1_silencer"] = 225,
        ["aug"] = 220,
        ["sg556"] = 210,
        ["ssg08"] = 230,
        ["awp"] = 200,
        ["g3sg1"] = 215,
        ["scar20"] = 215,

        // Shotguns
        ["nova"] = 220,
        ["xm1014"] = 215,
        ["sawedoff"] = 210,
        ["mag7"] = 225,

        // Machine guns
        ["negev"] = 150,
        ["m249"] = 195,
    };

    private static readonly HashSet<string> NonGunWeapons = new(StringComparer.OrdinalIgnoreCase)
    {
        "c4",
        "taser",
        "healthshot",
        "snowball",
        "shield",
        "breachcharge",
        "bumpmine",
        "firebomb",
        "diversion",
        "frag_grenade",
        "hegrenade",
        "flashbang",
        "smokegrenade",
        "molotov",
        "incgrenade",
        "decoy",
    };

    public static string Normalize(string weapon)
    {
        var name = weapon.Trim().ToLowerInvariant();
        return name.StartsWith("weapon_", StringComparison.Ordinal) ? name[7..] : name;
    }

    public static bool IsGun(string weapon)
    {
        var name = Normalize(weapon);
        if (name.Length == 0 || NonGunWeapons.Contains(name))
        {
            return false;
        }

        return !name.Contains("knife", StringComparison.Ordinal)
            && !name.Contains("bayonet", StringComparison.Ordinal)
            && !name.Contains("grenade", StringComparison.Ordinal)
            && !name.Contains("molotov", StringComparison.Ordinal)
            && !name.Contains("incendiary", StringComparison.Ordinal);
    }

    public static float GetAccuracyThreshold(string weapon) =>
        GetMaxSpeed(weapon) * AccurateSpeedFraction;

    public static float GetMaxSpeed(string weapon)
    {
        var name = Normalize(weapon);
        if (MaxSpeeds.TryGetValue(name, out var speed))
        {
            return speed;
        }

        // Silenced/knife variants that occasionally appear as separate names.
        if (name.Contains("silencer", StringComparison.Ordinal))
        {
            return 225;
        }

        return 250;
    }

    /// <summary>
    /// Normalizes event weapon names so that a bullet fired event and the matching
    /// player_hurt event resolve to the same key.
    /// </summary>
    public static string MatchKey(string weapon)
    {
        var name = Normalize(weapon);
        return name switch
        {
            "usp_silencer" => "usp",
            "hkp2000" => "usp",
            "m4a1_silencer" => "m4a1",
            _ => name,
        };
    }

    public static int CountPressedActions(InputButtons pressed) =>
        System.Numerics.BitOperations.PopCount((ulong)(pressed & ActionButtons));
}
