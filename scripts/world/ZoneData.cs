using Godot;

namespace ProjectHelix.World;

/// <summary>
/// Data-driven raid zone definition used by the Safe Zone Deploy Map.
/// </summary>
[GlobalClass]
public partial class ZoneData : Resource
{
    [Export]
    public string Id { get; set; } = "outskirts";

    [Export]
    public string DisplayName { get; set; } = "Outskirts";

    [Export(PropertyHint.File, "*.tscn")]
    public string ScenePath { get; set; } = "res://scenes/main.tscn";

    [Export]
    public string ThreatLevel { get; set; } = "LOW";

    [Export]
    public string LootTier { get; set; } = "STANDARD";

    [Export(PropertyHint.MultilineText)]
    public string Description { get; set; } = string.Empty;

    [Export]
    public Color AccentColor { get; set; } = new(0.32f, 0.78f, 0.56f, 1f);
}
