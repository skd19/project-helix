using Godot;
using ProjectHelix.Components;
using ProjectHelix.Inventory;

namespace ProjectHelix.UI;

/// <summary>
/// Manages the player's HUD health bar and toggleable backpack inventory panel.
/// </summary>
public partial class HudController : Control
{
    [Export]
    public NodePath PlayerPath { get; set; } = new();

    private Node? _player;
    private HealthComponent? _health;
    private InventoryComponent? _inventory;

    private ProgressBar _healthBar = null!;
    private Label _healthLabel = null!;
    private Button _bagButton = null!;
    private PanelContainer _bagPanel = null!;
    private GridContainer _slotsGrid = null!;

    public override void _Ready()
    {
        _healthBar = GetNode<ProgressBar>("HealthPanel/VBox/HealthBar");
        _healthLabel = GetNode<Label>("HealthPanel/VBox/HealthLabel");
        _bagButton = GetNode<Button>("BagButton");
        _bagPanel = GetNode<PanelContainer>("BagPanel");
        _slotsGrid = GetNode<GridContainer>("BagPanel/VBox/SlotsGrid");

        _bagButton.Pressed += OnBagButtonPressed;
        _bagPanel.Visible = false;

        _player = GetNodeOrNull<Node>(PlayerPath);
        if (_player is not null)
        {
            _health = _player.GetNodeOrNull<HealthComponent>("HealthComponent");
            if (_health is not null)
            {
                _health.HealthChanged += OnHealthChanged;
                OnHealthChanged(_health.CurrentHealth, _health.MaxHealth);
            }

            _inventory = _player.GetNodeOrNull<InventoryComponent>("InventoryComponent");
            if (_inventory is not null)
            {
                _inventory.InventoryChanged += RefreshBag;
                RefreshBag();
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("toggle_bag"))
        {
            OnBagButtonPressed();
        }
    }

    private void OnHealthChanged(float current, float max)
    {
        _healthBar.MaxValue = max;
        _healthBar.Value = current;
        _healthLabel.Text = $"HP {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
    }

    private void OnBagButtonPressed()
    {
        _bagPanel.Visible = !_bagPanel.Visible;
        if (_bagPanel.Visible)
        {
            RefreshBag();
        }
    }

    private void RefreshBag()
    {
        if (_inventory is null)
        {
            return;
        }

        _bagButton.Text = $"BAG ({_inventory.Slots.Count}/{_inventory.Capacity})";

        foreach (Node child in _slotsGrid.GetChildren())
        {
            child.QueueFree();
        }

        for (int i = 0; i < _inventory.Capacity; i++)
        {
            Button slotButton = new()
            {
                CustomMinimumSize = new Vector2(104, 52),
                ClipText = true
            };

            if (i < _inventory.Slots.Count)
            {
                InventorySlot slot = _inventory.Slots[i];
                slotButton.Text = $"{slot.Item.DisplayName}\nx{slot.Quantity}";
                slotButton.TooltipText = slot.Item.Description;
                slotButton.Modulate = slot.Item.TintColor;
                int capturedIndex = i;
                slotButton.Pressed += () => UseSlot(capturedIndex);
            }
            else
            {
                slotButton.Text = "—";
                slotButton.Disabled = true;
            }

            _slotsGrid.AddChild(slotButton);
        }
    }

    private void UseSlot(int index)
    {
        if (_inventory is not null && _player is not null)
        {
            _inventory.UseSlot(index, _player);
        }
    }
}
