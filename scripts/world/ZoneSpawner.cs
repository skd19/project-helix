using Godot;
using ProjectHelix.AI;
using ProjectHelix.Enemies;
using ProjectHelix.Inventory;

namespace ProjectHelix.World;

/// <summary>
/// Dynamic per-raid spawner that scatters bonus loot crates and enemy squads
/// around the zone so every deployment feels fresh.
/// </summary>
public partial class ZoneSpawner : Node2D
{
    [ExportGroup("Loot Spawning")]
    [Export]
    public PackedScene? LootCrateScene { get; set; }

    [Export]
    public ItemData[] LootPool { get; set; } = [];

    [Export]
    public int BonusCrateCount { get; set; } = 2;

    [ExportGroup("Enemy Spawning")]
    [Export]
    public PackedScene? ZombieScene { get; set; }

    [Export]
    public PackedScene? RaiderScene { get; set; }

    [Export]
    public AiProfile[] ZombieProfiles { get; set; } = [];

    [Export]
    public AiProfile[] RaiderProfiles { get; set; } = [];

    [Export]
    public int BonusZombies { get; set; } = 1;

    [Export]
    public int BonusRaiders { get; set; } = 1;

    [ExportGroup("Bounds")]
    [Export]
    public float MinRadiusFromOrigin { get; set; } = 260f;

    [Export]
    public float MaxX { get; set; } = 740f;

    [Export]
    public float MaxY { get; set; } = 480f;

    public override void _Ready()
    {
        SpawnBonusLoot();
        SpawnBonusEnemies(ZombieScene, ZombieProfiles, BonusZombies);
        SpawnBonusEnemies(RaiderScene, RaiderProfiles, BonusRaiders);
    }

    private void SpawnBonusLoot()
    {
        if (LootCrateScene is null || LootPool.Length == 0 || BonusCrateCount <= 0)
        {
            return;
        }

        for (int i = 0; i < BonusCrateCount; i++)
        {
            if (LootCrateScene.Instantiate() is not LootCrate crate)
            {
                continue;
            }
            crate.GlobalPosition = PickSpawnPosition();
            ItemData first = LootPool[GD.RandRange(0, LootPool.Length - 1)];
            ItemData second = LootPool[GD.RandRange(0, LootPool.Length - 1)];
            crate.LootItems = [first, second];
            crate.LootQuantities = [
                first.Category == ItemCategory.Ammo ? GD.RandRange(8, 18) : GD.RandRange(1, 2),
                second.Category == ItemCategory.Ammo ? GD.RandRange(8, 18) : GD.RandRange(1, 2)
            ];
            GetParent().CallDeferred(Node.MethodName.AddChild, crate);
        }
    }

    private void SpawnBonusEnemies(PackedScene? scene, AiProfile[] profiles, int count)
    {
        if (scene is null || count <= 0)
        {
            return;
        }

        for (int i = 0; i < count; i++)
        {
            if (scene.Instantiate() is not EnemyBase enemy)
            {
                continue;
            }
            enemy.GlobalPosition = PickSpawnPosition();
            if (profiles.Length > 0)
            {
                enemy.Profile = profiles[GD.RandRange(0, profiles.Length - 1)];
            }
            GetParent().CallDeferred(Node.MethodName.AddChild, enemy);
        }
    }

    private Vector2 PickSpawnPosition()
    {
        for (int attempt = 0; attempt < 16; attempt++)
        {
            Vector2 pos = new(
                (float)GD.RandRange(-MaxX, MaxX),
                (float)GD.RandRange(-MaxY, MaxY)
            );
            if (pos.Length() >= MinRadiusFromOrigin)
            {
                return pos;
            }
        }
        return new Vector2(MaxX * 0.7f, MaxY * 0.5f);
    }
}
