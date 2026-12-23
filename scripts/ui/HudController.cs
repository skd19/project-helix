using Godot;
using ProjectHelix.Components;
using ProjectHelix.Inventory;
using ProjectHelix.Weapons;

namespace ProjectHelix.UI;

/// <summary>
/// Manages the player's HUD: health bar, ammo counter, backpack panel,
/// and Android touch buttons (Reload, contextual Loot, contextual Portal Travel).
/// </summary>
public partial class HudController : Control
{
    [Export]
    public NodePath PlayerPath { get; set; } = new();

    private ProjectHelix.Player.Player? _player;
    private HealthComponent? _health;
    private InventoryComponent? _inventory;
    private WeaponComponent? _weapon;

    private ProgressBar _healthBar = null!;
    private Label _healthLabel = null!;
    private Label? _ammoLabel;
    private Button _bagButton = null!;
    private PanelContainer _bagPanel = null!;
    private GridContainer _slotsGrid = null!;
    private Button? _reloadButton;
    private Button? _lootButton;
    private Button? _portalButton;

    public override void _Ready()
    {
        _healthBar = GetNode<ProgressBar>("HealthPanel/VBox/HealthBar");
        _healthLabel = GetNode<Label>("HealthPanel/VBox/HealthLabel");
        _ammoLabel = GetNodeOrNull<Label>("HealthPanel/VBox/AmmoLabel");
        _bagButton = GetNode<Button>("BagButton");
        _bagPanel = GetNode<PanelContainer>("BagPanel");
        _slotsGrid = GetNode<GridContainer>("BagPanel/VBox/SlotsGrid");
        _reloadButton = GetNodeOrNull<Button>("ReloadButton");
        _lootButton = GetNodeOrNull<Button>("LootButton");
        _portalButton = GetNodeOrNull<Button>("PortalButton");

        _bagButton.Pressed += OnBagButtonPressed;
        _bagPanel.Visible = false;

        if (_reloadButton is not null)
        {
            _reloadButton.Pressed += () => _player?.RequestReload();
        }

        if (_lootButton is not null)
        {
            _lootButton.Visible = false;
            _lootButton.Pressed += () => _player?.RequestLoot();
        }

        if (_portalButton is not null)
        {
            _portalButton.Visible = false;
            _portalButton.Pressed += () => _player?.RequestPortalTravel();
        }

        _player = GetNodeOrNull<ProjectHelix.Player.Player>(PlayerPath);
        if (_player is not null)
        {
            _player.NearbyLootChanged += OnNearbyLootChanged;
            _player.NearbyPortalChanged += OnNearbyPortalChanged;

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

            _weapon = _player.GetNodeOrNull<WeaponComponent>("WeaponComponent");
            if (_weapon is not null)
            {
                _weapon.AmmoChanged += OnAmmoChanged;
                OnAmmoChanged(_weapon.CurrentAmmo, _weapon.MagazineSize, _weapon.GetReserveAmmo(), _weapon.IsReloading);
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

    private void OnAmmoChanged(int inMag, int magSize, int reserve, bool isReloading)
    {
        if (_ammoLabel is not null)
        {
            _ammoLabel.Text = isReloading
                ? "9mm: RELOADING..."
                : $"9mm: {inMag} / {magSize}  (RES {reserve})";
        }

        if (_reloadButton is not null)
        {
            _reloadButton.Disabled = isReloading || inMag >= magSize || reserve <= 0;
            _reloadButton.Text = isReloading ? "..." : "RELOAD";
        }
    }

    private void OnNearbyLootChanged(bool available)
    {
        if (_lootButton is not null)
        {
            _lootButton.Visible = available;
        }
    }

    private void OnNearbyPortalChanged(bool available, string label)
    {
        if (_portalButton is not null)
        {
            _portalButton.Visible = available;
            if (!string.IsNullOrEmpty(label))
            {
                _portalButton.Text = label;
            }
        }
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
