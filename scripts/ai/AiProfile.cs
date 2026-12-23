using Godot;

namespace ProjectHelix.AI;

public enum AiArchetype
{
    MeleeHorde,
    RangedTactical
}

public enum AiPersonality
{
    Aggressive,
    Balanced,
    Defensive
}

/// <summary>
/// Data-driven AI configuration resource. Create a new .tres file to define
/// a new enemy/NPC archetype (e.g. Shambler, Runner, Rifleman, Shotgunner) without duplicating code.
/// </summary>
[GlobalClass]
public partial class AiProfile : Resource
{
    [ExportGroup("Identity")]
    [Export]
    public string ProfileName { get; set; } = "Default Enemy";

    [Export]
    public AiArchetype Archetype { get; set; } = AiArchetype.MeleeHorde;

    [Export]
    public AiPersonality Personality { get; set; } = AiPersonality.Balanced;

    [ExportGroup("Perception")]
    [Export]
    public float VisionRange { get; set; } = 420f;

    [Export(PropertyHint.Range, "30,360,5")]
    public float VisionConeDegrees { get; set; } = 135f;

    [Export]
    public float ProximitySenseRange { get; set; } = 90f;

    [Export]
    public float HearingRange { get; set; } = 520f;

    [Export]
    public float MemoryDuration { get; set; } = 6.5f;

    [Export]
    public float AlertAlliesRadius { get; set; } = 280f;

    [Export]
    public float ReactionTime { get; set; } = 0.35f;

    [ExportGroup("Movement & Performance")]
    [Export]
    public float MoveSpeed { get; set; } = 130f;

    [Export]
    public float PatrolSpeed { get; set; } = 50f;

    [Export]
    public float PatrolRadius { get; set; } = 130f;

    [Export]
    public float ThinkInterval { get; set; } = 0.16f;

    [Export]
    public float SeparationRadius { get; set; } = 42f;

    [ExportGroup("Combat")]
    [Export]
    public float AttackRange { get; set; } = 44f;

    [Export]
    public float PreferredRange { get; set; } = 250f;

    [Export]
    public float RetreatRange { get; set; } = 140f;

    [Export]
    public float AttackDamage { get; set; } = 12f;

    [Export]
    public float AttackCooldown { get; set; } = 1.0f;

    [ExportGroup("Tactical Ranged")]
    [Export]
    public int MagazineSize { get; set; } = 8;

    [Export]
    public float ReloadDuration { get; set; } = 1.8f;

    [Export]
    public int BurstCount { get; set; } = 3;

    [Export]
    public float BurstCooldown { get; set; } = 1.15f;

    [Export]
    public float AimSpreadDegrees { get; set; } = 9f;

    [Export]
    public float ProjectileSpeed { get; set; } = 540f;

    [Export]
    public bool UsesCover { get; set; } = true;

    [Export]
    public float CoverSearchRadius { get; set; } = 340f;

    [Export(PropertyHint.Range, "0.1,0.8,0.05")]
    public float RetreatHealthRatio { get; set; } = 0.3f;

    [Export]
    public float SuppressionThreshold { get; set; } = 0.5f;

    [ExportGroup("Melee Horde")]
    [Export]
    public float LungeSpeed { get; set; } = 270f;

    [Export]
    public float LungeDuration { get; set; } = 0.22f;
}
