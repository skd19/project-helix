using Godot;
using ProjectHelix.Components;
using ProjectHelix.Controls;
using ProjectHelix.Core;
using ProjectHelix.Inventory;
using ProjectHelix.Weapons;

namespace ProjectHelix.UI;

/// <summary>
/// Manages the complete game HUD:
/// - Health bar & weapon/ammo readout
/// - Polished Backpack UI with icons, Use/Equip, Split, Drop, and Deposit-to-Stash
/// - Safe Zone Stash panel
/// - Android touch buttons (Reload, Switch Weapon, contextual Loot / Portal / Stash)
/// - Pause & Settings overlay (Volume, Joystick Scale, Joystick Opacity, Safe Zone exit)
/// - Game Over overlay (Respawn in Safe Zone / Drop Loot / Retry Raid)
/// - Android back-button and safe-area notch handling
/// </summary>
public partial class HudController : Control
{
    [Export]
    public NodePath PlayerPath { get; set; } = new();

    [Export]
    public NodePath MoveJoystickPath { get; set; } = new("../MoveJoystick");

    [Export]
    public NodePath AimJoystickPath { get; set; } = new("../AimJoystick");

    private ProjectHelix.Player.Player? _player;
    private HealthComponent? _health;
    private InventoryComponent? _inventory;
    private WeaponComponent? _weapon;
    private TouchJoystick? _moveJoy;
    private TouchJoystick? _aimJoy;

    private ProgressBar _healthBar = null!;
    private Label _healthLabel = null!;
    private Label? _ammoLabel;
    private Button _bagButton = null!;
    private PanelContainer _bagPanel = null!;
    private GridContainer _slotsGrid = null!;
    private Label? _selectedLabel;
    private Button? _useButton;
    private Button? _splitButton;
    private Button? _dropButton;
    private Button? _depositButton;

    private Button? _reloadButton;
    private Button? _switchButton;
    private Button? _dashButton;
    private Button? _healButton;
    private Button? _lootButton;
    private Button? _portalButton;
    private Button? _stashButton;
    private Button? _pauseButton;
    private ProgressBar? _staminaBar;

    private PanelContainer? _stashPanel;
    private GridContainer? _stashGrid;
    private PanelContainer? _pausePanel;
    private PanelContainer? _gameOverPanel;
    private PanelContainer? _summaryPanel;
    private Label? _summaryStatsLabel;
    private string _summaryTargetScene = "res://scenes/safe_zone.tscn";

    private HSlider? _volumeSlider;
    private HSlider? _joyScaleSlider;
    private HSlider? _joyOpacitySlider;

    private int _selectedSlotIndex = -1;
    private string _activeWeaponName = "9mm Pistol";
    private string _activeAmmoLabel = "9mm";
    private bool _stashNearby;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;

        _healthBar = GetNode<ProgressBar>("HealthPanel/VBox/HealthBar");
        _healthLabel = GetNode<Label>("HealthPanel/VBox/HealthLabel");
        _ammoLabel = GetNodeOrNull<Label>("HealthPanel/VBox/AmmoLabel");
        _bagButton = GetNode<Button>("BagButton");
        _bagPanel = GetNode<PanelContainer>("BagPanel");
        _slotsGrid = GetNode<GridContainer>("BagPanel/VBox/SlotsGrid");

        _moveJoy = GetNodeOrNull<TouchJoystick>(MoveJoystickPath);
        _aimJoy = GetNodeOrNull<TouchJoystick>(AimJoystickPath);

        _reloadButton = GetNodeOrNull<Button>("ReloadButton");
        _switchButton = GetNodeOrNull<Button>("SwitchButton");
        _dashButton = GetNodeOrNull<Button>("DashButton");
        _healButton = GetNodeOrNull<Button>("HealButton");
        _lootButton = GetNodeOrNull<Button>("LootButton");
        _portalButton = GetNodeOrNull<Button>("PortalButton");
        _stashButton = GetNodeOrNull<Button>("StashButton");
        _pauseButton = GetNodeOrNull<Button>("PauseButton");

        // Add sleek stamina bar right under health bar
        VBoxContainer hpVbox = GetNode<VBoxContainer>("HealthPanel/VBox");
        _staminaBar = new ProgressBar
        {
            CustomMinimumSize = new Vector2(268, 8),
            MaxValue = 100,
            Value = 100,
            ShowPercentage = false,
            Modulate = new Color(0.95f, 0.78f, 0.25f, 1f)
        };
        hpVbox.AddChild(_staminaBar);
        hpVbox.MoveChild(_staminaBar, 2);

        _bagButton.Pressed += OnBagButtonPressed;
        _bagPanel.Visible = false;

        BuildBagActions();
        BuildOverlays();

        CustomizationPanel customPanel = new();
        AddChild(customPanel);
        if (GetNodeOrNull<ProjectHelix.Player.Player>(PlayerPath) is { } p)
        {
            customPanel.Bind(p);
        }

        // Lightweight extraction compass & minimap radar
        RadarWidget radar = new()
        {
            PlayerPath = PlayerPath,
            Position = new Vector2(24f, 128f),
            Size = new Vector2(118f, 118f)
        };
        AddChild(radar);

        // Quick Zone Deploy button in Safe Zone
        if (GetTree().CurrentScene?.Name == "SafeZone")
        {
            PanelContainer deployPanel = new()
            {
                Visible = false,
                AnchorLeft = 0.5f,
                AnchorTop = 0.5f,
                AnchorRight = 0.5f,
                AnchorBottom = 0.5f,
                OffsetLeft = -210f,
                OffsetTop = -130f,
                OffsetRight = 210f,
                OffsetBottom = 130f
            };
            VBoxContainer dv = new();
            dv.AddChild(new Label { Text = "DEPLOY TO RAID ZONE", HorizontalAlignment = HorizontalAlignment.Center });

            string[] zonePaths =
            [
                "res://data/zones/zone_outskirts.tres",
                "res://data/zones/zone_industrial.tres"
            ];
            foreach (string zp in zonePaths)
            {
                if (!ResourceLoader.Exists(zp) || ResourceLoader.Load<ProjectHelix.World.ZoneData>(zp) is not { } zd)
                    continue;
                Button zb = new()
                {
                    CustomMinimumSize = new Vector2(360, 56),
                    Text = $"{zd.DisplayName}  [{zd.ThreatLevel} / {zd.LootTier}]\n{zd.Description}"
                };
                string target = zd.ScenePath;
                zb.Pressed += () =>
                {
                    if (GameManager.Instance is not null && _player is not null)
                    {
                        GameManager.Instance.TravelToScene(target, _player);
                    }
                };
                dv.AddChild(zb);
            }

            Button closeDeploy = new() { Text = "CLOSE" };
            closeDeploy.Pressed += () => deployPanel.Visible = false;
            dv.AddChild(closeDeploy);
            deployPanel.AddChild(dv);
            AddChild(deployPanel);

            Button deployBtn = new()
            {
                Text = "DEPLOY",
                AnchorLeft = 0.5f,
                AnchorRight = 0.5f,
                OffsetLeft = -56f,
                OffsetTop = 52f,
                OffsetRight = 56f,
                OffsetBottom = 86f
            };
            deployBtn.Pressed += () => deployPanel.Visible = !deployPanel.Visible;
            AddChild(deployBtn);
        }

        Button gearButton = new()
        {
            Text = "GEAR",
            AnchorLeft = 1f,
            AnchorRight = 1f,
            OffsetLeft = -344f,
            OffsetTop = 20f,
            OffsetRight = -264f,
            OffsetBottom = 62f
        };
        gearButton.Pressed += () =>
        {
            if (customPanel.Visible)
            {
                customPanel.Visible = false;
            }
            else
            {
                customPanel.OpenTab(1);
            }
        };
        AddChild(gearButton);

        if (_reloadButton is not null)
        {
            _reloadButton.Pressed += () => _player?.RequestReload();
        }

        if (_switchButton is not null)
        {
            _switchButton.Pressed += () => _player?.RequestCycleWeapon();
        }

        if (_dashButton is not null)
        {
            _dashButton.Pressed += () => _player?.RequestDash();
        }

        if (_healButton is not null)
        {
            _healButton.Pressed += () => _player?.RequestQuickHeal();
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

        if (_stashButton is not null)
        {
            _stashButton.Visible = false;
            _stashButton.Pressed += ToggleStashPanel;
        }

        if (_pauseButton is not null)
        {
            _pauseButton.Pressed += TogglePause;
        }

        _player = GetNodeOrNull<ProjectHelix.Player.Player>(PlayerPath);
        if (_player is not null)
        {
            _player.NearbyLootChanged += OnNearbyLootChanged;
            _player.NearbyPortalChanged += OnNearbyPortalChanged;
            _player.NearbyStashChanged += OnNearbyStashChanged;
            _player.StashOpenRequested += OpenStashPanel;
            _player.PlayerDied += OnPlayerDied;
            _player.StaminaChanged += OnStaminaChanged;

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
                _weapon.WeaponChanged += OnWeaponChanged;
                _weapon.AmmoChanged += OnAmmoChanged;
                OnWeaponChanged(_weapon.ActiveWeapon?.DisplayName ?? "Pistol", _weapon.ActiveWeapon?.AmmoLabel ?? "9mm", _weapon.ActiveSlotIndex, _weapon.EquippedWeapons.Count);
                OnAmmoChanged(_weapon.CurrentAmmo, _weapon.MagazineSize, _weapon.GetReserveAmmo(), _weapon.IsReloading);
            }
        }

        if (GameManager.Instance is not null)
        {
            GameManager.Instance.StashChanged += RefreshStash;
            GameManager.Instance.SettingsChanged += ApplyJoystickSettings;
            GameManager.Instance.ExtractionCompleted += OnExtractionCompleted;

            Node? sceneRoot = GetTree().CurrentScene;
            if (sceneRoot?.Name != "SafeZone" && sceneRoot?.Name != "TitleScreen")
            {
                GameManager.Instance.StartRaidTracking();
            }
            else
            {
                GameManager.Instance.StopRaidTracking();
            }
        }

        ApplyJoystickSettings();
        ApplySafeAreaPadding();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMGoBackRequest)
        {
            TogglePause();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("toggle_bag") && !GetTree().Paused)
        {
            OnBagButtonPressed();
        }
        else if (@event.IsActionPressed("pause"))
        {
            TogglePause();
        }
    }

    private void ApplySafeAreaPadding()
    {
        if (!OS.HasFeature("mobile"))
        {
            return;
        }

        Rect2I safe = DisplayServer.GetDisplaySafeArea();
        Vector2I winSize = DisplayServer.WindowGetSize();
        if (winSize.X <= 0 || winSize.Y <= 0)
        {
            return;
        }

        float leftPad = Mathf.Max(0, safe.Position.X);
        float rightPad = Mathf.Max(0, winSize.X - (safe.Position.X + safe.Size.X));
        OffsetLeft = leftPad * 0.5f;
        OffsetRight = -rightPad * 0.5f;
    }

    private void ApplyJoystickSettings()
    {
        if (GameManager.Instance is null)
        {
            return;
        }

        float scale = GameManager.Instance.Data.JoystickScale;
        float opacity = GameManager.Instance.Data.JoystickOpacity;

        if (_moveJoy is not null)
        {
            _moveJoy.Scale = new Vector2(scale, scale);
            _moveJoy.Modulate = new Color(1, 1, 1, opacity);
        }

        if (_aimJoy is not null)
        {
            _aimJoy.Scale = new Vector2(scale, scale);
            _aimJoy.Modulate = new Color(1, 1, 1, opacity);
        }
    }

    private void BuildBagActions()
    {
        VBoxContainer bagVbox = GetNode<VBoxContainer>("BagPanel/VBox");

        _selectedLabel = new Label { Text = "Select an item" };
        bagVbox.AddChild(_selectedLabel);

        HBoxContainer actionRow = new();
        _useButton = new Button { Text = "USE/EQUIP", Disabled = true };
        _splitButton = new Button { Text = "SPLIT", Disabled = true };
        _dropButton = new Button { Text = "DROP", Disabled = true };
        _depositButton = new Button { Text = "TO STASH", Disabled = true, Visible = false };

        _useButton.Pressed += OnUseSelected;
        _splitButton.Pressed += OnSplitSelected;
        _dropButton.Pressed += OnDropSelected;
        _depositButton.Pressed += OnDepositSelected;

        actionRow.AddChild(_useButton);
        actionRow.AddChild(_splitButton);
        actionRow.AddChild(_dropButton);
        actionRow.AddChild(_depositButton);
        bagVbox.AddChild(actionRow);
    }

    private void BuildOverlays()
    {
        // Stash panel (Safe Zone)
        _stashPanel = new PanelContainer
        {
            Visible = false,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            OffsetLeft = 24f,
            OffsetTop = 120f,
            OffsetRight = 380f,
            OffsetBottom = 380f
        };
        VBoxContainer stashBox = new();
        HBoxContainer stashHeader = new();
        stashHeader.AddChild(new Label { Text = "SAFE ZONE STASH", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        Button closeStash = new() { Text = "X" };
        closeStash.Pressed += () => { if (_stashPanel is not null) _stashPanel.Visible = false; };
        stashHeader.AddChild(closeStash);
        stashBox.AddChild(stashHeader);
        _stashGrid = new GridContainer { Columns = 3 };
        stashBox.AddChild(_stashGrid);
        _stashPanel.AddChild(stashBox);
        AddChild(_stashPanel);

        // Pause & Settings overlay
        _pausePanel = new PanelContainer
        {
            Visible = false,
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -180f,
            OffsetTop = -170f,
            OffsetRight = 180f,
            OffsetBottom = 170f
        };
        VBoxContainer pauseBox = new();
        pauseBox.AddChild(new Label { Text = "PAUSED & SETTINGS", HorizontalAlignment = HorizontalAlignment.Center });

        float initVol = GameManager.Instance?.Data.MasterVolume ?? 0.8f;
        float initScale = GameManager.Instance?.Data.JoystickScale ?? 1.0f;
        float initOpacity = GameManager.Instance?.Data.JoystickOpacity ?? 0.85f;

        pauseBox.AddChild(new Label { Text = "Master Volume" });
        _volumeSlider = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = initVol };
        _volumeSlider.ValueChanged += _ => PushSettings();
        pauseBox.AddChild(_volumeSlider);

        pauseBox.AddChild(new Label { Text = "Joystick Size" });
        _joyScaleSlider = new HSlider { MinValue = 0.7, MaxValue = 1.4, Step = 0.05, Value = initScale };
        _joyScaleSlider.ValueChanged += _ => PushSettings();
        pauseBox.AddChild(_joyScaleSlider);

        pauseBox.AddChild(new Label { Text = "Joystick Opacity" });
        _joyOpacitySlider = new HSlider { MinValue = 0.3, MaxValue = 1.0, Step = 0.05, Value = initOpacity };
        _joyOpacitySlider.ValueChanged += _ => PushSettings();
        pauseBox.AddChild(_joyOpacitySlider);

        Button resumeBtn = new() { Text = "RESUME" };
        resumeBtn.Pressed += TogglePause;
        pauseBox.AddChild(resumeBtn);

        Button safeBtn = new() { Text = "RETURN TO SAFE ZONE" };
        safeBtn.Pressed += () =>
        {
            if (GameManager.Instance is not null && _player is not null)
            {
                GameManager.Instance.TravelToScene("res://scenes/safe_zone.tscn", _player);
            }
        };
        pauseBox.AddChild(safeBtn);

        _pausePanel.AddChild(pauseBox);
        AddChild(_pausePanel);

        // Game Over overlay
        _gameOverPanel = new PanelContainer
        {
            Visible = false,
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -180f,
            OffsetTop = -120f,
            OffsetRight = 180f,
            OffsetBottom = 120f
        };
        VBoxContainer goBox = new();
        goBox.AddChild(new Label { Text = "YOU DIED", HorizontalAlignment = HorizontalAlignment.Center });
        goBox.AddChild(new Label { Text = "Choose how to respawn:", HorizontalAlignment = HorizontalAlignment.Center });

        Button dropRespawn = new() { Text = "RESPAWN (DROP RAID LOOT)" };
        dropRespawn.Pressed += () =>
        {
            if (GameManager.Instance is not null && _player is not null)
            {
                GameManager.Instance.RespawnInSafeZone(_player, true);
            }
        };
        goBox.AddChild(dropRespawn);

        Button keepRespawn = new() { Text = "RESPAWN IN SAFE ZONE (KEEP)" };
        keepRespawn.Pressed += () =>
        {
            if (GameManager.Instance is not null && _player is not null)
            {
                GameManager.Instance.RespawnInSafeZone(_player, false);
            }
        };
        goBox.AddChild(keepRespawn);

        Button retryBtn = new() { Text = "RETRY RAID" };
        retryBtn.Pressed += () =>
        {
            GetTree().Paused = false;
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://scenes/main.tscn");
        };
        goBox.AddChild(retryBtn);

        _gameOverPanel.AddChild(goBox);
        AddChild(_gameOverPanel);
    }

    private void PushSettings()
    {
        if (GameManager.Instance is null || _volumeSlider is null || _joyScaleSlider is null || _joyOpacitySlider is null)
        {
            return;
        }
        GameManager.Instance.ApplySettings(
            (float)_volumeSlider.Value,
            (float)_joyScaleSlider.Value,
            (float)_joyOpacitySlider.Value
        );
    }

    private void TogglePause()
    {
        if (_pausePanel is null || (_gameOverPanel?.Visible ?? false))
        {
            return;
        }

        bool paused = !GetTree().Paused;
        GetTree().Paused = paused;
        _pausePanel.Visible = paused;
    }

    private void OnPlayerDied()
    {
        if (_gameOverPanel is not null)
        {
            _gameOverPanel.Visible = true;
        }
    }

    private void OnHealthChanged(float current, float max)
    {
        _healthBar.MaxValue = max;
        _healthBar.Value = current;
        _healthLabel.Text = $"HP {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
    }

    private void OnStaminaChanged(float current, float max)
    {
        if (_staminaBar is not null)
        {
            _staminaBar.MaxValue = max;
            _staminaBar.Value = current;
        }
    }

    private void OnExtractionCompleted(int kills, int lootCount, float elapsedSeconds, string targetScene)
    {
        _summaryTargetScene = string.IsNullOrEmpty(targetScene) ? "res://scenes/safe_zone.tscn" : targetScene;
        if (_summaryStatsLabel is not null)
        {
            int mins = Mathf.FloorToInt(elapsedSeconds / 60f);
            int secs = Mathf.FloorToInt(elapsedSeconds % 60f);
            _summaryStatsLabel.Text = $"Enemies Defeated: {kills}\nItems Looted: {lootCount}\nTime Survived: {mins:00}:{secs:00}";
        }
        if (_summaryPanel is not null)
        {
            _summaryPanel.Visible = true;
        }
        GetTree().Paused = true;
    }

    private void OnWeaponChanged(string weaponName, string ammoLabel, int slotIndex, int slotCount)
    {
        _activeWeaponName = weaponName;
        _activeAmmoLabel = ammoLabel;
        if (_switchButton is not null)
        {
            _switchButton.Text = slotCount > 1 ? $"WPN ({slotIndex + 1}/{slotCount})" : "WPN";
            _switchButton.Disabled = slotCount <= 1;
        }
    }

    private void OnAmmoChanged(int inMag, int magSize, int reserve, bool isReloading)
    {
        if (_ammoLabel is not null)
        {
            _ammoLabel.Text = isReloading
                ? $"{_activeWeaponName}: RELOADING..."
                : $"{_activeWeaponName} [{_activeAmmoLabel}]: {inMag}/{magSize} ({reserve})";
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

    private void OnNearbyStashChanged(bool available)
    {
        _stashNearby = available;
        if (_stashButton is not null)
        {
            _stashButton.Visible = available;
        }
        if (_depositButton is not null)
        {
            _depositButton.Visible = available;
        }
        if (!available && _stashPanel is not null)
        {
            _stashPanel.Visible = false;
        }
    }

    private void OpenStashPanel()
    {
        if (_stashPanel is not null)
        {
            _stashPanel.Visible = true;
            _bagPanel.Visible = true;
            RefreshStash();
            RefreshBag();
        }
    }

    private void ToggleStashPanel()
    {
        if (_stashPanel is null)
        {
            return;
        }
        _stashPanel.Visible = !_stashPanel.Visible;
        if (_stashPanel.Visible)
        {
            _bagPanel.Visible = true;
            RefreshStash();
            RefreshBag();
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

        if (_healButton is not null)
        {
            int healCount = 0;
            foreach (InventorySlot slot in _inventory.Slots)
            {
                if (slot.Item.HealAmount > 0f)
                {
                    healCount += slot.Quantity;
                }
            }
            _healButton.Text = $"HEAL ({healCount})";
            _healButton.Disabled = healCount <= 0;
        }

        foreach (Node child in _slotsGrid.GetChildren())
        {
            child.QueueFree();
        }

        if (_selectedSlotIndex >= _inventory.Slots.Count)
        {
            _selectedSlotIndex = -1;
        }

        for (int i = 0; i < _inventory.Capacity; i++)
        {
            Button slotButton = new()
            {
                CustomMinimumSize = new Vector2(104, 56),
                ClipText = true,
                ExpandIcon = true
            };

            if (i < _inventory.Slots.Count)
            {
                InventorySlot slot = _inventory.Slots[i];
                slotButton.Text = $"{slot.Item.DisplayName}\nx{slot.Quantity}";
                slotButton.Icon = slot.Item.GetIconTexture();
                slotButton.TooltipText = slot.Item.Description;
                slotButton.Modulate = i == _selectedSlotIndex ? new Color(1.2f, 1.1f, 0.7f, 1f) : slot.Item.TintColor;
                int capturedIndex = i;
                slotButton.Pressed += () => SelectSlot(capturedIndex);
            }
            else
            {
                slotButton.Text = "—";
                slotButton.Disabled = true;
            }

            _slotsGrid.AddChild(slotButton);
        }

        UpdateSelectedActionState();
    }

    private void SelectSlot(int index)
    {
        _selectedSlotIndex = index;
        RefreshBag();
    }

    private void UpdateSelectedActionState()
    {
        if (_selectedLabel is null || _useButton is null || _splitButton is null || _dropButton is null || _depositButton is null || _inventory is null)
        {
            return;
        }

        bool valid = _selectedSlotIndex >= 0 && _selectedSlotIndex < _inventory.Slots.Count;
        if (!valid)
        {
            _selectedLabel.Text = "Select an item";
            _useButton.Disabled = true;
            _splitButton.Disabled = true;
            _dropButton.Disabled = true;
            _depositButton.Disabled = true;
            return;
        }

        InventorySlot slot = _inventory.Slots[_selectedSlotIndex];
        _selectedLabel.Text = $"{slot.Item.DisplayName}: {slot.Item.Description}";
        _useButton.Text = string.IsNullOrEmpty(slot.Item.WeaponPath) ? "USE" : "EQUIP";
        _useButton.Disabled = string.IsNullOrEmpty(slot.Item.WeaponPath) && slot.Item.HealAmount <= 0f;
        _splitButton.Disabled = slot.Quantity < 2 || _inventory.Slots.Count >= _inventory.Capacity;
        _dropButton.Disabled = false;
        _depositButton.Disabled = !_stashNearby;
    }

    private void OnUseSelected()
    {
        if (_inventory is not null && _player is not null && _selectedSlotIndex >= 0)
        {
            _inventory.UseSlot(_selectedSlotIndex, _player);
            RefreshBag();
        }
    }

    private void OnSplitSelected()
    {
        if (_inventory is not null && _selectedSlotIndex >= 0)
        {
            _inventory.SplitSlot(_selectedSlotIndex);
            RefreshBag();
        }
    }

    private void OnDropSelected()
    {
        if (_inventory is not null && _selectedSlotIndex >= 0)
        {
            _inventory.DropSlot(_selectedSlotIndex);
            _selectedSlotIndex = -1;
            RefreshBag();
        }
    }

    private void OnDepositSelected()
    {
        if (GameManager.Instance is not null && _player is not null && _selectedSlotIndex >= 0)
        {
            GameManager.Instance.DepositSlotToStash(_player, _selectedSlotIndex);
            _selectedSlotIndex = -1;
            RefreshBag();
            RefreshStash();
        }
    }

    private void RefreshStash()
    {
        if (_stashGrid is null || GameManager.Instance is null)
        {
            return;
        }

        foreach (Node child in _stashGrid.GetChildren())
        {
            child.QueueFree();
        }

        for (int i = 0; i < GameManager.Instance.Data.Stash.Count; i++)
        {
            SavedItemEntry entry = GameManager.Instance.Data.Stash[i];
            if (!ResourceLoader.Exists(entry.ResourcePath) || ResourceLoader.Load<ItemData>(entry.ResourcePath) is not { } item)
            {
                continue;
            }

            Button btn = new()
            {
                CustomMinimumSize = new Vector2(104, 52),
                Text = $"{item.DisplayName}\nx{entry.Quantity}",
                Icon = item.GetIconTexture(),
                ExpandIcon = true
            };
            int captured = i;
            btn.Pressed += () =>
            {
                if (_player is not null)
                {
                    GameManager.Instance?.WithdrawStashToBackpack(_player, captured);
                }
            };
            _stashGrid.AddChild(btn);
        }
    }
}
