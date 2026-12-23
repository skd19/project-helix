using Godot;

namespace ProjectHelix.Inventory;

public enum ItemCategory
{
    Weapon,
    Ammo,
    Medical,
    Food,
    Material
}

/// <summary>
/// Data-driven item definition stored as .tres resources.
/// </summary>
[GlobalClass]
public partial class ItemData : Resource
{
    [Export]
    public string Id { get; set; } = string.Empty;

    [Export]
    public string DisplayName { get; set; } = "Item";

    [Export(PropertyHint.MultilineText)]
    public string Description { get; set; } = string.Empty;

    [Export]
    public ItemCategory Category { get; set; } = ItemCategory.Material;

    [Export]
    public int MaxStack { get; set; } = 1;

    [Export]
    public float HealAmount { get; set; } = 0f;

    [Export]
    public Color TintColor { get; set; } = new(0.8f, 0.8f, 0.8f, 1f);

    [Export]
    public string IconPath { get; set; } = string.Empty;

    [Export]
    public string WeaponPath { get; set; } = string.Empty;

    private Texture2D? _cachedIcon;
    private bool _iconLookedUp;

    public Texture2D? GetIconTexture()
    {
        if (!_iconLookedUp)
        {
            _iconLookedUp = true;
            _cachedIcon = string.IsNullOrEmpty(IconPath) || !ResourceLoader.Exists(IconPath)
                ? null
                : ResourceLoader.Load<Texture2D>(IconPath);
        }
        return _cachedIcon;
    }
}
