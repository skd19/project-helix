using Godot;

namespace ProjectHelix.World;

/// <summary>
/// Populates a TileMapLayer from the 4-tile world_tiles.png sheet
/// (0: cracked asphalt, 1: mossy wasteland dirt, 2: concrete, 3: bunker steel).
/// </summary>
public partial class ZoneFloorBuilder : TileMapLayer
{
    [Export]
    public Texture2D? TilesTexture { get; set; }

    [Export]
    public int HalfWidth { get; set; } = 14;

    [Export]
    public int HalfHeight { get; set; } = 10;

    [Export]
    public int PrimaryTile { get; set; } = 0;

    [Export]
    public int SecondaryTile { get; set; } = 1;

    [Export]
    public float SecondaryChance { get; set; } = 0.28f;

    [Export]
    public int Seed { get; set; } = 1337;

    public override void _Ready()
    {
        if (TilesTexture is null)
        {
            return;
        }

        TileSetAtlasSource source = new()
        {
            Texture = TilesTexture,
            TextureRegionSize = new Vector2I(64, 64)
        };
        for (int i = 0; i < 4; i++)
        {
            source.CreateTile(new Vector2I(i, 0));
        }

        TileSet tileSet = new()
        {
            TileSize = new Vector2I(64, 64)
        };
        tileSet.AddSource(source, 0);
        TileSet = tileSet;

        RandomNumberGenerator rng = new() { Seed = (ulong)Seed };
        for (int y = -HalfHeight; y <= HalfHeight; y++)
        {
            for (int x = -HalfWidth; x <= HalfWidth; x++)
            {
                int tile = rng.Randf() < SecondaryChance ? SecondaryTile : PrimaryTile;
                SetCell(new Vector2I(x, y), 0, new Vector2I(tile, 0));
            }
        }
    }
}
