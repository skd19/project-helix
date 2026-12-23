using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ProjectHelix.Core;
using ProjectHelix.Crafting;
using ProjectHelix.Customization;
using ProjectHelix.Inventory;
using ProjectHelix.Weapons;

namespace ProjectHelix.UI;

/// <summary>
/// Touch-friendly tabbed modal for:
/// 1. BODY (outfit tint, helmet, armor vest DR, backpack capacity)
/// 2. GUNSMITH (7-slot weapon modding + live stat readout)
/// 3. CRAFT (blueprint crafting for ammo, meds, attachments, and weapons)
/// </summary>
public partial class CustomizationPanel : PanelContainer
{
    private static readonly string[] BlueprintPaths =
    [
        "res://data/blueprints/bp_ammo_9mm.tres",
        "res://data/blueprints/bp_ammo_12g.tres",
        "res://data/blueprints/bp_bandage.tres",
        "res://data/blueprints/bp_suppressor.tres",
        "res://data/blueprints/bp_mag_drum.tres",
        "res://data/blueprints/bp_shotgun.tres",
        "res://data/blueprints/bp_rifle.tres"
    ];

    private ProjectHelix.Player.Player? _player;
    private WeaponComponent? _weapon;
    private InventoryComponent? _inventory;

    private VBoxContainer _bodyTab = null!;
    private VBoxContainer _gunsmithTab = null!;
    private VBoxContainer _craftTab = null!;

    private Label _bodyStatsLabel = null!;
    private Label _gunStatsLabel = null!;
    private VBoxContainer _slotsContainer = null!;
    private VBoxContainer _craftContainer = null!;

    private readonly List<BlueprintData> _blueprints = new();

    public void Bind(ProjectHelix.Player.Player player)
    {
        _player = player;
        _weapon = player.GetNodeOrNull<WeaponComponent>("WeaponComponent");
        _inventory = player.GetNodeOrNull<InventoryComponent>("InventoryComponent");
        RefreshAll();
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        AnchorLeft = 0.5f;
        AnchorTop = 0.5f;
        AnchorRight = 0.5f;
        AnchorBottom = 0.5f;
        OffsetLeft = -270f;
        OffsetTop = -230f;
        OffsetRight = 270f;
        OffsetBottom = 230f;
        Visible = false;

        foreach (string path in BlueprintPaths)
        {
            if (ResourceLoader.Exists(path) && ResourceLoader.Load<BlueprintData>(path) is { } bp)
            {
                _blueprints.Add(bp);
            }
        }

        VBoxContainer root = new();
        AddChild(root);

        // Header
        HBoxContainer header = new();
        header.AddChild(new Label { Text = "GEAR, GUNSMITH & WORKBENCH", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        Button closeBtn = new() { Text = "X" };
        closeBtn.Pressed += () => Visible = false;
        header.AddChild(closeBtn);
        root.AddChild(header);

        // Tabs
        HBoxContainer tabBar = new();
        Button btnBody = new() { Text = "BODY & GEAR", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        Button btnGun = new() { Text = "GUNSMITH", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        Button btnCraft = new() { Text = "CRAFT", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tabBar.AddChild(btnBody);
        tabBar.AddChild(btnGun);
        tabBar.AddChild(btnCraft);
        root.AddChild(tabBar);

        ScrollContainer scroll = new()
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(510, 340)
        };
        root.AddChild(scroll);

        VBoxContainer content = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(content);

        _bodyTab = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _gunsmithTab = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        _craftTab = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };

        content.AddChild(_bodyTab);
        content.AddChild(_gunsmithTab);
        content.AddChild(_craftTab);

        BuildBodyTab();
        BuildGunsmithTab();
        BuildCraftTab();

        btnBody.Pressed += () => SwitchTab(0);
        btnGun.Pressed += () => SwitchTab(1);
        btnCraft.Pressed += () => SwitchTab(2);
    }

    public void OpenTab(int index)
    {
        Visible = true;
        SwitchTab(index);
        RefreshAll();
    }

    private void SwitchTab(int index)
    {
        _bodyTab.Visible = index == 0;
        _gunsmithTab.Visible = index == 1;
        _craftTab.Visible = index == 2;
        RefreshAll();
    }

    private void BuildBodyTab()
    {
        _bodyStatsLabel = new Label { Text = "Appearance & Loadout" };
        _bodyTab.AddChild(_bodyStatsLabel);

        AddCycleButton(_bodyTab, "Cycle Outfit Color", () =>
        {
            if (GameManager.Instance is null) return;
            var a = GameManager.Instance.Data.Appearance;
            a.OutfitIndex = (a.OutfitIndex + 1) % PlayerAppearance.Outfits.Length;
            ApplyAndSaveBody();
        });

        AddCycleButton(_bodyTab, "Cycle Helmet / Headgear", () =>
        {
            if (GameManager.Instance is null) return;
            var a = GameManager.Instance.Data.Appearance;
            a.HelmetIndex = (a.HelmetIndex + 1) % PlayerAppearance.Helmets.Length;
            ApplyAndSaveBody();
        });

        AddCycleButton(_bodyTab, "Cycle Armor Vest (DR)", () =>
        {
            if (GameManager.Instance is null) return;
            var a = GameManager.Instance.Data.Appearance;
            a.ArmorIndex = (a.ArmorIndex + 1) % PlayerAppearance.Armors.Length;
            ApplyAndSaveBody();
        });

        AddCycleButton(_bodyTab, "Cycle Backpack (Slots)", () =>
        {
            if (GameManager.Instance is null) return;
            var a = GameManager.Instance.Data.Appearance;
            a.BackpackIndex = (a.BackpackIndex + 1) % PlayerAppearance.Backpacks.Length;
            ApplyAndSaveBody();
        });
    }

    private void BuildGunsmithTab()
    {
        _gunStatsLabel = new Label { Text = "Active Weapon Stats" };
        _gunsmithTab.AddChild(_gunStatsLabel);

        Button switchWpn = new() { Text = "SWITCH WEAPON" };
        switchWpn.Pressed += () =>
        {
            _player?.RequestCycleWeapon();
            RefreshGunsmith();
        };
        _gunsmithTab.AddChild(switchWpn);

        _slotsContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _gunsmithTab.AddChild(_slotsContainer);
    }

    private void BuildCraftTab()
    {
        _craftContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _craftTab.AddChild(_craftContainer);
    }

    private void ApplyAndSaveBody()
    {
        _player?.ApplyAppearance();
        if (_player is not null)
        {
            GameManager.Instance?.SavePlayerState(_player);
        }
        RefreshBody();
    }

    public void RefreshAll()
    {
        RefreshBody();
        RefreshGunsmith();
        RefreshCraft();
    }

    private void RefreshBody()
    {
        if (GameManager.Instance is null || _bodyStatsLabel is null) return;
        var a = GameManager.Instance.Data.Appearance;
        _bodyStatsLabel.Text =
            $"Outfit: {a.GetOutfitName()}\n" +
            $"Helmet: {a.GetHelmetName()}\n" +
            $"Armor: {a.GetArmorName()}\n" +
            $"Backpack: {a.GetBackpackName()}";
    }

    private void RefreshGunsmith()
    {
        if (_gunStatsLabel is null || _slotsContainer is null || _weapon is null || GameManager.Instance is null) return;

        string wpnName = _weapon.ActiveWeapon?.DisplayName ?? "None";
        int rpm = Mathf.RoundToInt(60f / Mathf.Max(0.05f, _weapon.ActiveFireRate));
        _gunStatsLabel.Text =
            $"{wpnName}  |  DMG {_weapon.ActiveDamage:0}  |  SPREAD {_weapon.ActiveSpreadDegrees:0.0}°\n" +
            $"RPM {rpm}  |  MAG {_weapon.MagazineSize}  |  RLD {_weapon.ActiveReloadDuration:0.00}s  |  NOISE {_weapon.ActiveNoiseRadius:0}";

        foreach (Node c in _slotsContainer.GetChildren())
        {
            c.QueueFree();
        }

        List<WeaponAttachmentData> unlocked = GameManager.Instance.Data.UnlockedAttachmentPaths
            .Where(p => ResourceLoader.Exists(p))
            .Select(p => ResourceLoader.Load<WeaponAttachmentData>(p))
            .Where(a => a is not null)
            .ToList()!;

        foreach (AttachmentSlot slot in Enum.GetValues<AttachmentSlot>())
        {
            WeaponAttachmentData? current = _weapon.GetEquippedAttachment(slot);
            List<WeaponAttachmentData> options = unlocked.Where(a => a.Slot == slot).ToList();

            HBoxContainer row = new();
            row.AddChild(new Label
            {
                Text = $"{slot.ToString().ToUpper()}: {(current?.DisplayName ?? "Stock")}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            });

            Button modBtn = new()
            {
                Text = options.Count > 0 ? "CYCLE" : "CRAFT",
                Disabled = options.Count == 0
            };
            AttachmentSlot capturedSlot = slot;
            modBtn.Pressed += () =>
            {
                if (options.Count == 0 || _weapon is null) return;
                int idx = current is null ? -1 : options.FindIndex(o => o.Id == current.Id);
                if (idx + 1 < options.Count)
                {
                    _weapon.EquipAttachment(options[idx + 1]);
                }
                else
                {
                    _weapon.RemoveAttachment(capturedSlot);
                }
                if (_player is not null)
                {
                    GameManager.Instance?.SavePlayerState(_player);
                }
                RefreshGunsmith();
            };
            row.AddChild(modBtn);
            _slotsContainer.AddChild(row);
        }
    }

    private void RefreshCraft()
    {
        if (_craftContainer is null || _inventory is null || GameManager.Instance is null) return;

        foreach (Node c in _craftContainer.GetChildren())
        {
            c.QueueFree();
        }

        int scrap = _inventory.GetItemCount("scrap_metal");
        _craftContainer.AddChild(new Label { Text = $"Materials — Scrap Metal: {scrap}" });

        foreach (BlueprintData bp in _blueprints)
        {
            bool alreadyUnlocked = !string.IsNullOrEmpty(bp.OutputAttachmentPath)
                && GameManager.Instance.IsAttachmentUnlocked(bp.OutputAttachmentPath);
            bool canCraft = GameManager.Instance.CanCraftBlueprint(bp, _inventory);

            int cost = bp.RequiredQuantities.Length > 0 ? bp.RequiredQuantities[0] : 1;

            HBoxContainer row = new();
            row.AddChild(new Label
            {
                Text = $"{bp.DisplayName} ({cost} Scrap)\n{bp.Description}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            });

            Button btn = new()
            {
                Text = alreadyUnlocked ? "OWNED" : "CRAFT",
                Disabled = alreadyUnlocked || !canCraft
            };
            BlueprintData captured = bp;
            btn.Pressed += () =>
            {
                if (_player is not null && GameManager.Instance?.CraftBlueprint(captured, _player) == true)
                {
                    RefreshAll();
                }
            };
            row.AddChild(btn);
            _craftContainer.AddChild(row);
        }
    }

    private static void AddCycleButton(VBoxContainer parent, string text, Action onClick)
    {
        Button btn = new() { Text = text };
        btn.Pressed += onClick;
        parent.AddChild(btn);
    }
}
