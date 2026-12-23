using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ProjectHelix.Inventory;

namespace ProjectHelix.Weapons;

/// <summary>
/// Manages equipped weapons, per-weapon 7-slot Gunsmith attachments, real modified stats,
/// per-weapon magazine ammo, cycling, and reloading from backpack ammo.
/// </summary>
public partial class WeaponComponent : Node
{
    [Signal]
    public delegate void AmmoChangedEventHandler(int inMagazine, int magazineSize, int reserve, bool isReloading);

    [Signal]
    public delegate void WeaponChangedEventHandler(string weaponName, string ammoLabel, int slotIndex, int slotCount);

    [Signal]
    public delegate void AttachmentsChangedEventHandler();

    [Export]
    public WeaponData[] StartingWeapons { get; set; } = [];

    [Export]
    public bool AutoReloadWhenEmpty { get; set; } = true;

    public IReadOnlyList<WeaponData> EquippedWeapons => _weapons;
    public int ActiveSlotIndex { get; private set; }
    public WeaponData? ActiveWeapon => _weapons.Count > 0 ? _weapons[ActiveSlotIndex] : null;
    public bool IsReloading { get; private set; }

    public int CurrentAmmo => ActiveWeapon is not null && _magazines.TryGetValue(ActiveWeapon.Id, out int v) ? v : 0;
    public int MagazineSize => ActiveWeapon is null ? 12 : Mathf.Max(1, ActiveWeapon.MagazineSize + SumMagDelta(ActiveWeapon.Id));
    public float ActiveFireRate => ActiveWeapon is null ? 0.2f : Mathf.Max(0.06f, ActiveWeapon.FireRate * ProductFireRate(ActiveWeapon.Id));
    public float ActiveDamage => ActiveWeapon is null ? 25f : Mathf.Max(5f, ActiveWeapon.Damage + SumDamageDelta(ActiveWeapon.Id));
    public float ActiveProjectileSpeed => ActiveWeapon is null ? 900f : Mathf.Max(300f, ActiveWeapon.ProjectileSpeed + SumSpeedDelta(ActiveWeapon.Id));
    public int ActivePellets => ActiveWeapon?.PelletsPerShot ?? 1;
    public float ActiveSpreadDegrees => ActiveWeapon is null ? 2f : Mathf.Max(0.4f, ActiveWeapon.SpreadDegrees + SumSpreadDelta(ActiveWeapon.Id));
    public float ActiveReloadDuration => ActiveWeapon is null ? 1.3f : Mathf.Max(0.4f, ActiveWeapon.ReloadDuration * ProductReload(ActiveWeapon.Id));
    public float ActiveNoiseRadius => ActiveWeapon is null ? 520f : Mathf.Max(120f, 520f * ProductNoise(ActiveWeapon.Id));
    public float ActiveLaserLengthBonus => ActiveWeapon is null ? 0f : SumLaserDelta(ActiveWeapon.Id);

    public Color ActiveLaserColor
    {
        get
        {
            if (ActiveWeapon is not null && _attachments.TryGetValue(ActiveWeapon.Id, out var dict))
            {
                foreach (WeaponAttachmentData att in dict.Values)
                {
                    if (att.OverridesLaserColor)
                    {
                        return att.LaserColor;
                    }
                }
            }
            return new Color(1f, 0.25f, 0.22f, 0.28f);
        }
    }

    private readonly List<WeaponData> _weapons = new();
    private readonly Dictionary<string, int> _magazines = new();
    private readonly Dictionary<string, Dictionary<AttachmentSlot, WeaponAttachmentData>> _attachments = new();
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

    public WeaponAttachmentData? GetEquippedAttachment(AttachmentSlot slot)
    {
        if (ActiveWeapon is not null
            && _attachments.TryGetValue(ActiveWeapon.Id, out var dict)
            && dict.TryGetValue(slot, out var att))
        {
            return att;
        }
        return null;
    }

    public void EquipAttachment(WeaponAttachmentData attachment)
    {
        if (ActiveWeapon is null || attachment is null)
        {
            return;
        }

        if (!_attachments.TryGetValue(ActiveWeapon.Id, out var dict))
        {
            dict = new Dictionary<AttachmentSlot, WeaponAttachmentData>();
            _attachments[ActiveWeapon.Id] = dict;
        }

        dict[attachment.Slot] = attachment;
        ClampActiveMag();
        EmitSignal(SignalName.AttachmentsChanged);
        EmitState();
    }

    public void RemoveAttachment(AttachmentSlot slot)
    {
        if (ActiveWeapon is null || !_attachments.TryGetValue(ActiveWeapon.Id, out var dict))
        {
            return;
        }

        if (dict.Remove(slot))
        {
            ClampActiveMag();
            EmitSignal(SignalName.AttachmentsChanged);
            EmitState();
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
        if (IsReloading || ActiveWeapon is null || CurrentAmmo >= MagazineSize)
        {
            return false;
        }

        if (GetReserveAmmo() <= 0)
        {
            return false;
        }

        IsReloading = true;
        _reloadTimer = ActiveReloadDuration;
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

    public Dictionary<string, List<string>> ExportAttachments()
    {
        Dictionary<string, List<string>> result = new();
        foreach (var kv in _attachments)
        {
            result[kv.Key] = kv.Value.Values
                .Select(a => a.ResourcePath)
                .Where(p => !string.IsNullOrEmpty(p))
                .ToList();
        }
        return result;
    }

    public void ImportState(
        IReadOnlyList<string> weaponPaths,
        int activeIndex,
        IReadOnlyDictionary<string, int> magazines,
        IReadOnlyDictionary<string, List<string>>? attachmentPaths = null)
    {
        if (attachmentPaths is not null)
        {
            _attachments.Clear();
            foreach (var kv in attachmentPaths)
            {
                Dictionary<AttachmentSlot, WeaponAttachmentData> slotMap = new();
                foreach (string path in kv.Value)
                {
                    if (ResourceLoader.Exists(path) && ResourceLoader.Load<WeaponAttachmentData>(path) is { } att)
                    {
                        slotMap[att.Slot] = att;
                    }
                }
                _attachments[kv.Key] = slotMap;
            }
        }

        if (weaponPaths.Count == 0)
        {
            EmitState();
            return;
        }

        _weapons.Clear();
        _magazines.Clear();

        foreach (string path in weaponPaths)
        {
            if (ResourceLoader.Exists(path) && ResourceLoader.Load<WeaponData>(path) is { } data)
            {
                _weapons.Add(data);
                int maxMag = Mathf.Max(1, data.MagazineSize + SumMagDelta(data.Id));
                _magazines[data.Id] = magazines.TryGetValue(data.Id, out int ammo)
                    ? Mathf.Clamp(ammo, 0, maxMag)
                    : maxMag;
            }
        }

        if (_weapons.Count > 0)
        {
            ActiveSlotIndex = Mathf.Clamp(activeIndex, 0, _weapons.Count - 1);
        }

        EmitSignal(SignalName.AttachmentsChanged);
        EmitState();
    }

    public void SetCurrentAmmo(int ammo)
    {
        if (ActiveWeapon is null)
        {
            return;
        }
        _magazines[ActiveWeapon.Id] = Mathf.Clamp(ammo, 0, MagazineSize);
        EmitState();
    }

    private void ClampActiveMag()
    {
        if (ActiveWeapon is not null)
        {
            _magazines[ActiveWeapon.Id] = Mathf.Clamp(CurrentAmmo, 0, MagazineSize);
        }
    }

    private void FinishReload()
    {
        IsReloading = false;
        if (ActiveWeapon is not null && _inventory is not null)
        {
            int needed = MagazineSize - CurrentAmmo;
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

    private IEnumerable<WeaponAttachmentData> GetMods(string weaponId)
        => _attachments.TryGetValue(weaponId, out var dict) ? dict.Values : Array.Empty<WeaponAttachmentData>();

    private float SumDamageDelta(string id) => GetMods(id).Sum(m => m.DamageDelta);
    private float SumSpreadDelta(string id) => GetMods(id).Sum(m => m.SpreadDeltaDegrees);
    private int SumMagDelta(string id) => GetMods(id).Sum(m => m.MagazineSizeDelta);
    private float SumSpeedDelta(string id) => GetMods(id).Sum(m => m.ProjectileSpeedDelta);
    private float SumLaserDelta(string id) => GetMods(id).Sum(m => m.LaserLengthDelta);
    private float ProductFireRate(string id) => GetMods(id).Aggregate(1f, (acc, m) => acc * m.FireRateMultiplier);
    private float ProductReload(string id) => GetMods(id).Aggregate(1f, (acc, m) => acc * m.ReloadMultiplier);
    private float ProductNoise(string id) => GetMods(id).Aggregate(1f, (acc, m) => acc * m.NoiseRadiusMultiplier);
}
