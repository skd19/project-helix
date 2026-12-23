using Godot;

namespace ProjectHelix.Weapons;

/// <summary>
/// Data-driven weapon definition supporting pistols, shotguns, and rifles.
/// </summary>
[GlobalClass]
public partial class WeaponData : Resource
{
    [Export]
    public string Id { get; set; } = "pistol_9mm";

    [Export]
    public string DisplayName { get; set; } = "9mm Pistol";

    [Export]
    public string AmmoItemId { get; set; } = "ammo_9mm";

    [Export]
    public string AmmoLabel { get; set; } = "9mm";

    [Export]
    public float Damage { get; set; } = 25f;

    [Export]
    public float FireRate { get; set; } = 0.22f;

    [Export]
    public int MagazineSize { get; set; } = 12;

    [Export]
    public float ReloadDuration { get; set; } = 1.3f;

    [Export]
    public float ProjectileSpeed { get; set; } = 920f;

    [Export]
    public int PelletsPerShot { get; set; } = 1;

    [Export]
    public float SpreadDegrees { get; set; } = 2.0f;

    [Export]
    public Color TintColor { get; set; } = new(0.95f, 0.85f, 0.55f, 1f);
}
