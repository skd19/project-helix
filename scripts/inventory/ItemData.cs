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
}
