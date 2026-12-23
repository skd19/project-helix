namespace ProjectHelix.Inventory;

/// <summary>
/// Single occupied slot inside an InventoryComponent.
/// </summary>
public sealed class InventorySlot
{
    public ItemData Item { get; }
    public int Quantity { get; set; }

    public InventorySlot(ItemData item, int quantity)
    {
        Item = item;
        Quantity = quantity;
    }
}
