using System.Collections.Generic;
using Godot;
using ProjectHelix.Components;
using ProjectHelix.Inventory;
using ProjectHelix.Weapons;

namespace ProjectHelix.Core;

/// <summary>
/// Autoload singleton that persists player state (HP, backpack items, magazine ammo)
/// across zone/instance scene transitions (e.g., Safe Zone <-> Raid Zone).
/// </summary>
public partial class GameManager : Node
{
    public static GameManager? Instance { get; private set; }

    private bool _hasSavedState;
    private float _savedHealth = 100f;
    private int _savedMagazineAmmo = 12;
    private readonly List<(ItemData Item, int Quantity)> _savedItems = new();

    public override void _EnterTree()
    {
        Instance = this;
    }

    public void SavePlayerState(Node player)
    {
        if (player.GetNodeOrNull<HealthComponent>("HealthComponent") is { } health)
        {
            _savedHealth = health.CurrentHealth;
        }

        if (player.GetNodeOrNull<WeaponComponent>("WeaponComponent") is { } weapon)
        {
            _savedMagazineAmmo = weapon.CurrentAmmo;
        }

        _savedItems.Clear();
        if (player.GetNodeOrNull<InventoryComponent>("InventoryComponent") is { } inventory)
        {
            foreach (InventorySlot slot in inventory.Slots)
            {
                _savedItems.Add((slot.Item, slot.Quantity));
            }
        }

        _hasSavedState = true;
    }

    public void RestorePlayerState(Node player)
    {
        if (!_hasSavedState)
        {
            return;
        }

        if (player.GetNodeOrNull<InventoryComponent>("InventoryComponent") is { } inventory)
        {
            foreach ((ItemData item, int qty) in _savedItems)
            {
                inventory.AddItem(item, qty);
            }
        }

        if (player.GetNodeOrNull<HealthComponent>("HealthComponent") is { } health)
        {
            health.RestoreHealth(_savedHealth);
        }

        if (player.GetNodeOrNull<WeaponComponent>("WeaponComponent") is { } weapon)
        {
            weapon.SetCurrentAmmo(_savedMagazineAmmo);
        }
    }

    public void TravelToScene(string scenePath, Node? player = null)
    {
        if (player is not null)
        {
            SavePlayerState(player);
        }

        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, scenePath);
    }
}
