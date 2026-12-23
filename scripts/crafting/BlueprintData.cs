using Godot;

namespace ProjectHelix.Crafting;

public enum BlueprintCategory
{
    Ammo,
    Medical,
    Attachment,
    Weapon
}

/// <summary>
/// Data-driven crafting blueprint resource. Once unlocked, players can craft items
/// or unlock weapon attachments using scavenged materials.
/// </summary>
[GlobalClass]
public partial class BlueprintData : Resource
{
    [Export]
    public string Id { get; set; } = string.Empty;

    [Export]
    public string DisplayName { get; set; } = "Blueprint";

    [Export(PropertyHint.MultilineText)]
    public string Description { get; set; } = string.Empty;

    [Export]
    public BlueprintCategory Category { get; set; } = BlueprintCategory.Ammo;

    [Export]
    public string[] RequiredItemIds { get; set; } = [];

    [Export]
    public int[] RequiredQuantities { get; set; } = [];

    [Export]
    public string OutputItemPath { get; set; } = string.Empty;

    [Export]
    public int OutputQuantity { get; set; } = 1;

    [Export]
    public string OutputAttachmentPath { get; set; } = string.Empty;

    [Export]
    public bool UnlockedByDefault { get; set; } = true;
}
