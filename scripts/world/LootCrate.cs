using Godot;
using ProjectHelix.Inventory;

namespace ProjectHelix.World;

/// <summary>
/// Interactable scavenging crate that transfers loot into the player's InventoryComponent.
/// </summary>
public partial class LootCrate : Area2D
{
    [Export]
    public ItemData[] LootItems { get; set; } = [];

    [Export]
    public int[] LootQuantities { get; set; } = [];

    public bool IsLooted { get; private set; }

    private Label _prompt = null!;
    private ColorRect _boxVisual = null!;
    private Node2D? _nearbyPlayer;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("PromptLabel");
        _boxVisual = GetNode<ColorRect>("BoxVisual");
        _prompt.Visible = false;

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("interact") && _nearbyPlayer is not null && !IsLooted)
        {
            TryLoot(_nearbyPlayer);
        }
    }

    public bool TryLoot(Node player)
    {
        if (IsLooted)
        {
            return false;
        }

        InventoryComponent? inventory = player.GetNodeOrNull<InventoryComponent>("InventoryComponent");
        if (inventory is null)
        {
            return false;
        }

        bool tookAnything = false;
        for (int i = 0; i < LootItems.Length; i++)
        {
            ItemData item = LootItems[i];
            int qty = i < LootQuantities.Length ? LootQuantities[i] : 1;
            int leftover = inventory.AddItem(item, qty);
            int taken = qty - leftover;
            if (taken > 0)
            {
                tookAnything = true;
                ProjectHelix.Core.GameManager.Instance?.RecordLoot(taken);
            }
        }

        if (tookAnything || LootItems.Length == 0)
        {
            IsLooted = true;
            _prompt.Visible = false;
            _boxVisual.Color = new Color(0.28f, 0.25f, 0.22f, 0.7f);
            player.Call("ClearNearbyLootCrate", this);
            return true;
        }

        return false;
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body.IsInGroup("player"))
        {
            _nearbyPlayer = body;
            _prompt.Visible = !IsLooted;
            if (!IsLooted)
            {
                body.Call("SetNearbyLootCrate", this);
            }
        }
    }

    private void OnBodyExited(Node2D body)
    {
        if (body == _nearbyPlayer)
        {
            _nearbyPlayer = null;
            _prompt.Visible = false;
            body.Call("ClearNearbyLootCrate", this);
        }
    }
}
