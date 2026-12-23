using Godot;
using ProjectHelix.Inventory;

namespace ProjectHelix.Weapons;

/// <summary>
/// Manages magazine capacity, firing consumption, and reloading from backpack ammo.
/// </summary>
public partial class WeaponComponent : Node
{
    [Signal]
    public delegate void AmmoChangedEventHandler(int inMagazine, int magazineSize, int reserve, bool isReloading);

    [Export]
    public string AmmoItemId { get; set; } = "ammo_9mm";

    [Export]
    public int MagazineSize { get; set; } = 12;

    [Export]
    public float ReloadDuration { get; set; } = 1.4f;

    [Export]
    public bool AutoReloadWhenEmpty { get; set; } = true;

    public int CurrentAmmo { get; private set; }
    public bool IsReloading { get; private set; }

    private InventoryComponent? _inventory;
    private double _reloadTimer;

    public override void _Ready()
    {
        CurrentAmmo = MagazineSize;
        _inventory = GetParent()?.GetNodeOrNull<InventoryComponent>("InventoryComponent");
        if (_inventory is not null)
        {
            _inventory.InventoryChanged += EmitAmmoState;
        }

        EmitAmmoState();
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

    public bool TryConsumeRound()
    {
        if (IsReloading)
        {
            return false;
        }

        if (CurrentAmmo <= 0)
        {
            if (AutoReloadWhenEmpty)
            {
                TryReload();
            }
            return false;
        }

        CurrentAmmo -= 1;
        EmitAmmoState();

        if (CurrentAmmo == 0 && AutoReloadWhenEmpty)
        {
            TryReload();
        }

        return true;
    }

    public bool TryReload()
    {
        if (IsReloading || CurrentAmmo >= MagazineSize)
        {
            return false;
        }

        int reserve = GetReserveAmmo();
        if (reserve <= 0)
        {
            return false;
        }

        IsReloading = true;
        _reloadTimer = ReloadDuration;
        EmitAmmoState();
        return true;
    }

    public int GetReserveAmmo() => _inventory?.GetItemCount(AmmoItemId) ?? 0;

    private void FinishReload()
    {
        IsReloading = false;
        int needed = MagazineSize - CurrentAmmo;
        int reserve = GetReserveAmmo();
        int loaded = Mathf.Min(needed, reserve);

        if (loaded > 0 && _inventory is not null)
        {
            _inventory.RemoveItem(AmmoItemId, loaded);
            CurrentAmmo += loaded;
        }

        EmitAmmoState();
    }

    public void SetCurrentAmmo(int ammo)
    {
        CurrentAmmo = Mathf.Clamp(ammo, 0, MagazineSize);
        EmitAmmoState();
    }

    private void EmitAmmoState()
    {
        EmitSignal(SignalName.AmmoChanged, CurrentAmmo, MagazineSize, GetReserveAmmo(), IsReloading);
    }
}
