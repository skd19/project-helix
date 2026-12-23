using System.Collections.Generic;
using Godot;
using ProjectHelix.Components;

namespace ProjectHelix.Inventory;

/// <summary>
/// Reusable backpack / container inventory component.
/// </summary>
public partial class InventoryComponent : Node
{
    [Signal]
    public delegate void InventoryChangedEventHandler();

    [Export]
    public int Capacity { get; set; } = 12;

    public IReadOnlyList<InventorySlot> Slots => _slots;

    private readonly List<InventorySlot> _slots = new();

    /// <summary>
    /// Adds up to <paramref name="quantity"/> of <paramref name="item"/> and returns leftover count.
    /// </summary>
    public int AddItem(ItemData item, int quantity = 1)
    {
        if (item is null || quantity <= 0)
        {
            return quantity;
        }

        int remaining = quantity;
        int maxStack = Mathf.Max(1, item.MaxStack);

        // First stack into existing matching slots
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

        // Then create new slots while capacity allows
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
        bool consumed = false;

        if (slot.Item.HealAmount > 0f && target.GetNodeOrNull<HealthComponent>("HealthComponent") is { } health)
        {
            if (!health.IsDead && health.CurrentHealth < health.MaxHealth)
            {
                health.Heal(slot.Item.HealAmount);
                consumed = true;
            }
        }

        if (consumed)
        {
            slot.Quantity -= 1;
            if (slot.Quantity <= 0)
            {
                _slots.RemoveAt(slotIndex);
            }
            EmitSignal(SignalName.InventoryChanged);
        }

        return consumed;
    }
}
