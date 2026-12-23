using Godot;

namespace ProjectHelix.Weapons;

public enum AttachmentSlot
{
    Optic,
    Barrel,
    Muzzle,
    Magazine,
    Grip,
    Stock,
    Laser
}

/// <summary>
/// Data-driven weapon attachment resource with Tarkov-style stat trade-offs.
/// </summary>
[GlobalClass]
public partial class WeaponAttachmentData : Resource
{
    [Export]
    public string Id { get; set; } = string.Empty;

    [Export]
    public string DisplayName { get; set; } = "Attachment";

    [Export]
    public AttachmentSlot Slot { get; set; } = AttachmentSlot.Optic;

    [Export(PropertyHint.MultilineText)]
    public string Description { get; set; } = string.Empty;

    [Export]
    public float DamageDelta { get; set; } = 0f;

    [Export]
    public float SpreadDeltaDegrees { get; set; } = 0f;

    [Export]
    public float FireRateMultiplier { get; set; } = 1.0f;

    [Export]
    public int MagazineSizeDelta { get; set; } = 0;

    [Export]
    public float ReloadMultiplier { get; set; } = 1.0f;

    [Export]
    public float ProjectileSpeedDelta { get; set; } = 0f;

    [Export]
    public float LaserLengthDelta { get; set; } = 0f;

    [Export]
    public float NoiseRadiusMultiplier { get; set; } = 1.0f;

    [Export]
    public Color LaserColor { get; set; } = new(1f, 0.25f, 0.22f, 0.35f);

    [Export]
    public bool OverridesLaserColor { get; set; } = false;
}
