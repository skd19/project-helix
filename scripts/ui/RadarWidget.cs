using Godot;
using ProjectHelix.Core;
using ProjectHelix.World;

namespace ProjectHelix.UI;

/// <summary>
/// Lightweight _Draw()-based extraction compass & radar minimap.
/// Zero extra render passes for smooth Android performance.
/// Shows player facing arrow, cover blocks, green EXTRACT beacons, amber loot crates,
/// and nearby red enemy blips.
/// </summary>
public partial class RadarWidget : Control
{
    [Export]
    public NodePath PlayerPath { get; set; } = new();

    [Export]
    public float RadarRange { get; set; } = 780f;

    [Export]
    public float RefreshInterval { get; set; } = 0.08f;

    private Node2D? _player;
    private double _refreshTimer;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(124, 124);
        MouseFilter = MouseFilterEnum.Ignore;
        _player = GetNodeOrNull<Node2D>(PlayerPath);
    }

    public override void _Process(double delta)
    {
        _refreshTimer -= delta;
        if (_refreshTimer <= 0.0)
        {
            _refreshTimer = RefreshInterval;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Vector2 center = Size * 0.5f;
        float radius = Mathf.Min(Size.X, Size.Y) * 0.5f - 4f;

        // Radar background
        DrawCircle(center, radius, new Color(0.06f, 0.09f, 0.1f, 0.78f));
        DrawArc(center, radius, 0f, Mathf.Tau, 40, new Color(0.38f, 0.52f, 0.46f, 0.85f), 2f, true);
        DrawArc(center, radius * 0.5f, 0f, Mathf.Tau, 28, new Color(0.28f, 0.38f, 0.34f, 0.45f), 1f, true);

        _player ??= GetTree().GetFirstNodeInGroup("player") as Node2D;
        if (_player is null || !IsInstanceValid(_player))
        {
            return;
        }

        Vector2 pPos = _player.GlobalPosition;
        float scale = (radius - 6f) / RadarRange;

        // Cover obstacles (subtle gray rects)
        foreach (Node node in GetTree().GetNodesInGroup("cover"))
        {
            if (node is not Node2D obs) continue;
            Vector2 rel = (obs.GlobalPosition - pPos) * scale;
            if (rel.Length() > radius - 6f) continue;
            DrawRect(new Rect2(center + rel - new Vector2(3, 3), new Vector2(6, 6)), new Color(0.5f, 0.5f, 0.48f, 0.65f));
        }

        // Loot crates (amber dots)
        foreach (Node node in GetTree().GetNodesInGroup("loot"))
        {
            if (node is not LootCrate crate || crate.IsLooted) continue;
            Vector2 rel = (crate.GlobalPosition - pPos) * scale;
            if (rel.Length() > radius - 5f) continue;
            DrawCircle(center + rel, 2.8f, new Color(0.95f, 0.72f, 0.25f, 0.9f));
        }

        // Enemies (red blips inside radar range)
        foreach (Node node in GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not Node2D enemy) continue;
            Vector2 rel = (enemy.GlobalPosition - pPos) * scale;
            if (rel.Length() > radius - 5f) continue;
            DrawCircle(center + rel, 3f, new Color(0.95f, 0.3f, 0.26f, 0.9f));
        }

        // Extraction / Travel portals (green/cyan beacon clamped to edge so it acts as a compass!)
        foreach (Node node in GetTree().GetNodesInGroup("portals"))
        {
            if (node is not Node2D portal) continue;
            Vector2 rel = (portal.GlobalPosition - pPos) * scale;
            if (rel.Length() > radius - 6f)
            {
                rel = rel.Normalized() * (radius - 6f);
            }
            DrawCircle(center + rel, 4.5f, new Color(0.24f, 0.9f, 0.6f, 1f));
        }

        // Player arrow at center
        Vector2 dir = Vector2.FromAngle(_player.Rotation);
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2[] tri =
        [
            center + dir * 7f,
            center - dir * 4f + perp * 4f,
            center - dir * 4f - perp * 4f
        ];
        DrawColoredPolygon(tri, new Color(0.88f, 1f, 0.92f, 1f));
    }
}
