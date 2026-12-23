using Godot;

namespace ProjectHelix.Customization;

/// <summary>
/// Persisted player body appearance and wearable equipment loadout.
/// Armor and backpack tiers apply real gameplay effects (damage reduction & inventory capacity).
/// </summary>
public sealed class PlayerAppearance
{
    public int OutfitIndex { get; set; } = 0;
    public int HelmetIndex { get; set; } = 1;
    public int ArmorIndex { get; set; } = 0;
    public int BackpackIndex { get; set; } = 0;

    public static readonly (string Name, Color Tint)[] Outfits =
    [
        ("Ranger Olive", new Color(1.0f, 1.0f, 1.0f, 1f)),
        ("Urban Slate", new Color(0.76f, 0.84f, 0.96f, 1f)),
        ("Desert Tan", new Color(1.08f, 0.94f, 0.72f, 1f)),
        ("Crimson Ops", new Color(1.12f, 0.72f, 0.72f, 1f)),
        ("Night Stealth", new Color(0.58f, 0.62f, 0.68f, 1f))
    ];

    public static readonly (string Name, Color BadgeColor)[] Helmets =
    [
        ("None", new Color(0.5f, 0.5f, 0.5f, 0.4f)),
        ("Scout Cap", new Color(0.58f, 0.68f, 0.48f, 1f)),
        ("Riot Helm", new Color(0.46f, 0.56f, 0.68f, 1f)),
        ("Exo Visor", new Color(0.92f, 0.68f, 0.28f, 1f))
    ];

    public static readonly (string Name, float DamageReduction)[] Armors =
    [
        ("Light Jacket (0% DR)", 0.0f),
        ("Kevlar Vest (15% DR)", 0.15f),
        ("Plate Carrier (28% DR)", 0.28f),
        ("Heavy Jug (40% DR)", 0.40f)
    ];

    public static readonly (string Name, int Slots)[] Backpacks =
    [
        ("Field Pack (12)", 12),
        ("Ranger Pack (16)", 16),
        ("Assault Pack (20)", 20)
    ];

    public Color GetOutfitTint() => Outfits[Mathf.Clamp(OutfitIndex, 0, Outfits.Length - 1)].Tint;
    public string GetOutfitName() => Outfits[Mathf.Clamp(OutfitIndex, 0, Outfits.Length - 1)].Name;
    public string GetHelmetName() => Helmets[Mathf.Clamp(HelmetIndex, 0, Helmets.Length - 1)].Name;
    public string GetArmorName() => Armors[Mathf.Clamp(ArmorIndex, 0, Armors.Length - 1)].Name;
    public float GetDamageReduction() => Armors[Mathf.Clamp(ArmorIndex, 0, Armors.Length - 1)].DamageReduction;
    public string GetBackpackName() => Backpacks[Mathf.Clamp(BackpackIndex, 0, Backpacks.Length - 1)].Name;
    public int GetBackpackCapacity() => Backpacks[Mathf.Clamp(BackpackIndex, 0, Backpacks.Length - 1)].Slots;
}
