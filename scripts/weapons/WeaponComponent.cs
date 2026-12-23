using System.Collections.Generic;
using Godot;
using ProjectHelix.Inventory;

namespace ProjectHelix.Weapons;

/// <summary>
/// Manages equipped weapons, per-weapon magazine ammo, cycling, and reloading from backpack ammo.
/// </summary>
public partial class WeaponComponent : Node
{
    [Signal]
    public delegate void AmmoChangedEventHandler(int inMagazine, int magazineSize, int reserve, bool isReloading);

    [Signal]
    public delegate void WeaponChangedEventHandler(string weaponName, string ammoLabel, int slotIndex, int slotCount);

    [Export]
    public WeaponData[] StartingWeapons { get; set; } = [];

    [Export]
    public bool AutoReloadWhenEmpty { get; set; } = true;

    public IReadOnlyList<WeaponData> EquippedWeapons => _weapons;
    public int ActiveSlotIndex { get; private set; }
    public WeaponData? ActiveWeapon => _weapons.Count > 0 ? _weapons[ActiveSlotIndex] : null;
    public bool IsReloading { get; private set; }

    public int CurrentAmmo => ActiveWeapon is not null && _magazines.TryGetValue(ActiveWeapon.Id, out int v) ? v : 0;
    public int MagazineSize => ActiveWeapon?.MagazineSize ?? 12;
    public float ActiveFireRate => ActiveWeapon?.FireRate ?? 0.2f;
    public float ActiveDamage => ActiveWeapon?.Damage ?? 25f;
    public float ActiveProjectileSpeed => ActiveWeapon?.ProjectileSpeed ?? 900f;
    public int ActivePellets => ActiveWeapon?.PelletsPerShot ?? 1;
    public float ActiveSpreadDegrees => ActiveWeapon?.SpreadDegrees ?? 2f;

    private readonly List<WeaponData> _weapons = new();
    private readonly Dictionary<string, int> _magazines = new();
    private InventoryComponent? _inventory;
    private double _reloadTimer;

    public override void _Ready()
    {
        _inventory = GetParent()?.GetNodeOrNull<InventoryComponent>("InventoryComponent");
        if (_inventory is not null)
        {
            _inventory.InventoryChanged += EmitState;
        }

        if (_weapons.Count == 0 && StartingWeapons.Length > 0)
        {
            foreach (WeaponData weapon in StartingWeapons)
            {
                AddOrSelectWeapon(weapon, false);
            }
            ActiveSlotIndex = 0;
        }

        EmitState();
    }

    public override void _Process(double delta)
    {
        if (!IsReloading)
        {
            return;
        }

        _reloadTimer -= delta;
        if (_reloadTimer <= 0.0)
        {
            FinishReload();
        }
    }

    public void AddOrSelectWeapon(WeaponData weapon, bool selectImmediately = true)
    {
        if (weapon is null)
        {
            return;
        }

        int existingIndex = _weapons.FindIndex(w => w.Id == weapon.Id);
        if (existingIndex == -1)
        {
            _weapons.Add(weapon);
            _magazines[weapon.Id] = weapon.MagazineSize;
            existingIndex = _weapons.Count - 1;
        }

        if (selectImmediately)
        {
            SelectSlot(existingIndex);
        }
    }

    public void SelectSlot(int index)
    {
        if (index < 0 || index >= _weapons.Count || index == ActiveSlotIndex)
        {
            return;
        }

        IsReloading = false;
        ActiveSlotIndex = index;
        EmitState();
    }

    public void CycleWeapon()
    {
        if (_weapons.Count <= 1)
        {
            return;
        }

        IsReloading = false;
        ActiveSlotIndex = (ActiveSlotIndex + 1) % _weapons.Count;
        EmitState();
    }

    public bool TryConsumeRound()
    {
        if (IsReloading || ActiveWeapon is null)
        {
            return false;
        }

        int current = CurrentAmmo;
        if (current <= 0)
        {
            if (AutoReloadWhenEmpty)
            {
                TryReload();
            }
            return false;
        }

        _magazines[ActiveWeapon.Id] = current - 1;
        EmitState();

        if (current - 1 == 0 && AutoReloadWhenEmpty)
        {
            TryReload();
        }

        return true;
    }

    public bool TryReload()
    {
        if (IsReloading || ActiveWeapon is null || CurrentAmmo >= ActiveWeapon.MagazineSize)
        {
            return false;
        }

        if (GetReserveAmmo() <= 0)
        {
            return false;
        }

        IsReloading = true;
        _reloadTimer = ActiveWeapon.ReloadDuration;
        EmitState();
        return true;
    }

    public int GetReserveAmmo()
    {
        if (ActiveWeapon is null || _inventory is null)
        {
            return 0;
        }
        return _inventory.GetItemCount(ActiveWeapon.AmmoItemId);
    }

    public Dictionary<string, int> ExportMagazines() => new(_magazines);

    public void ImportState(IReadOnlyList<string> weaponPaths, int activeIndex, IReadOnlyDictionary<string, int> magazines)
    {
        if (weaponPaths.Count == 0)
        {
            return;
        }

        _weapons.Clear();
        _magazines.Clear();

        foreach (string path in weaponPaths)
        {
            if (ResourceLoader.Exists(path) && ResourceLoader.Load<WeaponData>(path) is { } data)
            {
                _weapons.Add(data);
                _magazines[data.Id] = magazines.TryGetValue(data.Id, out int ammo)
                    ? Mathf.Clamp(ammo, 0, data.MagazineSize)
                    : data.MagazineSize;
            }
        }

        if (_weapons.Count > 0)
        {
            ActiveSlotIndex = Mathf.Clamp(activeIndex, 0, _weapons.Count - 1);
        }

        EmitState();
    }

    public void SetCurrentAmmo(int ammo)
    {
        if (ActiveWeapon is null)
        {
            return;
        }
        _magazines[ActiveWeapon.Id] = Mathf.Clamp(ammo, 0, ActiveWeapon.MagazineSize);
        EmitState();
    }

    private void FinishReload()
    {
        IsReloading = false;
        if (ActiveWeapon is not null && _inventory is not null)
        {
            int needed = ActiveWeapon.MagazineSize - CurrentAmmo;
            int loaded = Mathf.Min(needed, GetReserveAmmo());
            if (loaded > 0)
            {
                _inventory.RemoveItem(ActiveWeapon.AmmoItemId, loaded);
                _magazines[ActiveWeapon.Id] = CurrentAmmo + loaded;
            }
        }

        EmitState();
    }

    private void EmitState()
    {
        string weaponName = ActiveWeapon?.DisplayName ?? "Unarmed";
        string ammoLabel = ActiveWeapon?.AmmoLabel ?? "--";
        EmitSignal(SignalName.WeaponChanged, weaponName, ammoLabel, ActiveSlotIndex, _weapons.Count);
        EmitSignal(SignalName.AmmoChanged, CurrentAmmo, MagazineSize, GetReserveAmmo(), IsReloading);
    }
}
