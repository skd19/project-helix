using System.Collections.Generic;
using Godot;
using ProjectHelix.Components;
using ProjectHelix.Weapons;

namespace ProjectHelix.Inventory;

/// <summary>
/// Reusable backpack / stash inventory component with stacking, splitting, dropping, and item use/equip.
/// </summary>
public partial class InventoryComponent : Node
{
    [Signal]
    public delegate void InventoryChangedEventHandler();

    [Export]
    public int Capacity { get; set; } = 12;

    public IReadOnlyList<InventorySlot> Slots => _slots;

    private readonly List<InventorySlot> _slots = new();

    public int AddItem(ItemData item, int quantity = 1)
    {
        if (item is null || quantity <= 0)
        {
            return quantity;
        }

        int remaining = quantity;
        int maxStack = Mathf.Max(1, item.MaxStack);

        foreach (InventorySlot slot in _slots)
        {
            if (slot.Item.Id != item.Id || slot.Quantity >= maxStack)
            {
                continue;
            }

            int space = maxStack - slot.Quantity;
            int toAdd = Mathf.Min(space, remaining);
            slot.Quantity += toAdd;
            remaining -= toAdd;

            if (remaining == 0)
            {
                EmitSignal(SignalName.InventoryChanged);
                return 0;
            }
        }

        while (remaining > 0 && _slots.Count < Capacity)
        {
            int toAdd = Mathf.Min(maxStack, remaining);
            _slots.Add(new InventorySlot(item, toAdd));
            remaining -= toAdd;
        }

        if (remaining != quantity)
        {
            EmitSignal(SignalName.InventoryChanged);
        }

        return remaining;
    }

    public int GetItemCount(string itemId)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            return 0;
        }

        int total = 0;
        foreach (InventorySlot slot in _slots)
        {
            if (slot.Item.Id == itemId)
            {
                total += slot.Quantity;
            }
        }
        return total;
    }

    public bool RemoveItem(string itemId, int quantity = 1)
    {
        if (string.IsNullOrEmpty(itemId) || quantity <= 0)
        {
            return false;
        }

        int remaining = quantity;
        for (int i = _slots.Count - 1; i >= 0 && remaining > 0; i--)
        {
            if (_slots[i].Item.Id != itemId)
            {
                continue;
            }

            int take = Mathf.Min(_slots[i].Quantity, remaining);
            _slots[i].Quantity -= take;
            remaining -= take;

            if (_slots[i].Quantity <= 0)
            {
                _slots.RemoveAt(i);
            }
        }

        if (remaining != quantity)
        {
            EmitSignal(SignalName.InventoryChanged);
        }

        return remaining == 0;
    }

    public bool UseSlot(int slotIndex, Node target)
    {
        if (slotIndex < 0 || slotIndex >= _slots.Count)
        {
            return false;
        }

        InventorySlot slot = _slots[slotIndex];

        // Equippable weapon item
        if (!string.IsNullOrEmpty(slot.Item.WeaponPath) && ResourceLoader.Exists(slot.Item.WeaponPath))
        {
            if (target.GetNodeOrNull<WeaponComponent>("WeaponComponent") is { } weaponComp
                && ResourceLoader.Load<WeaponData>(slot.Item.WeaponPath) is { } weaponData)
            {
                weaponComp.AddOrSelectWeapon(weaponData, true);
                return true;
            }
        }

        // Healing consumable
        if (slot.Item.HealAmount > 0f && target.GetNodeOrNull<HealthComponent>("HealthComponent") is { } health)
        {
            if (!health.IsDead && health.CurrentHealth < health.MaxHealth)
            {
                health.Heal(slot.Item.HealAmount);
                slot.Quantity -= 1;
                if (slot.Quantity <= 0)
                {
                    _slots.RemoveAt(slotIndex);
                }
                EmitSignal(SignalName.InventoryChanged);
                return true;
            }
        }

        return false;
    }

    public bool SplitSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slots.Count || _slots.Count >= Capacity)
        {
            return false;
        }

        InventorySlot slot = _slots[slotIndex];
        if (slot.Quantity < 2)
        {
            return false;
        }

        int half = slot.Quantity / 2;
        slot.Quantity -= half;
        _slots.Add(new InventorySlot(slot.Item, half));
        EmitSignal(SignalName.InventoryChanged);
        return true;
    }

    public bool DropSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slots.Count)
        {
            return false;
        }

        _slots.RemoveAt(slotIndex);
        EmitSignal(SignalName.InventoryChanged);
        return true;
    }

    public void Clear()
    {
        if (_slots.Count == 0)
        {
            return;
        }
        _slots.Clear();
        EmitSignal(SignalName.InventoryChanged);
    }
}
