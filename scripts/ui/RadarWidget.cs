using System.Collections.Generic;
using Godot;
using ProjectHelix.World;

namespace ProjectHelix.UI;

/// <summary>
/// Lightweight _Draw()-based extraction compass & radar minimap.
/// Caches static cover/portal references and throttles dynamic group scans to 0.18s
/// for smooth Android performance with minimal GC pressure.
/// </summary>
public partial class RadarWidget : Control
{
    [Export]
    public NodePath PlayerPath { get; set; } = new();

    [Export]
    public float RadarRange { get; set; } = 780f;

    [Export]
    public float RefreshInterval { get; set; } = 0.18f;

    private Node2D? _player;
    private double _refreshTimer;
    private readonly List<Vector2> _coverPositions = new();
    private readonly List<Vector2> _portalPositions = new();
    private readonly List<Vector2> _lootPositions = new();
    private readonly List<Vector2> _enemyPositions = new();
    private bool _staticCached;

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
            RefreshCaches();
            QueueRedraw();
        }
    }

    private void RefreshCaches()
    {
        if (!_staticCached)
        {
            _coverPositions.Clear();
            foreach (Node node in GetTree().GetNodesInGroup("cover"))
            {
                if (node is Node2D obs) _coverPositions.Add(obs.GlobalPosition);
            }

            _portalPositions.Clear();
            foreach (Node node in GetTree().GetNodesInGroup("portals"))
            {
                if (node is Node2D portal) _portalPositions.Add(portal.GlobalPosition);
            }
            _staticCached = true;
        }

        _lootPositions.Clear();
        foreach (Node node in GetTree().GetNodesInGroup("loot"))
        {
            if (node is LootCrate crate && !crate.IsLooted)
            {
                _lootPositions.Add(crate.GlobalPosition);
            }
        }

        _enemyPositions.Clear();
        foreach (Node node in GetTree().GetNodesInGroup("enemies"))
        {
            if (node is Node2D enemy)
            {
                _enemyPositions.Add(enemy.GlobalPosition);
            }
        }
    }

    public override void _Draw()
    {
        Vector2 center = Size * 0.5f;
        float radius = Mathf.Min(Size.X, Size.Y) * 0.5f - 4f;

        DrawCircle(center, radius, new Color(0.06f, 0.09f, 0.1f, 0.78f));
        DrawArc(center, radius, 0f, Mathf.Tau, 32, new Color(0.38f, 0.52f, 0.46f, 0.85f), 2f, true);
        DrawArc(center, radius * 0.5f, 0f, Mathf.Tau, 24, new Color(0.28f, 0.38f, 0.34f, 0.45f), 1f, true);

        _player ??= GetTree().GetFirstNodeInGroup("player") as Node2D;
        if (_player is null || !IsInstanceValid(_player))
        {
            return;
        }

        Vector2 pPos = _player.GlobalPosition;
        float scale = (radius - 6f) / RadarRange;

        foreach (Vector2 pos in _coverPositions)
        {
            Vector2 rel = (pos - pPos) * scale;
            if (rel.Length() > radius - 6f) continue;
            DrawRect(new Rect2(center + rel - new Vector2(3, 3), new Vector2(6, 6)), new Color(0.5f, 0.5f, 0.48f, 0.65f));
        }

        foreach (Vector2 pos in _lootPositions)
        {
            Vector2 rel = (pos - pPos) * scale;
            if (rel.Length() > radius - 5f) continue;
            DrawCircle(center + rel, 2.8f, new Color(0.95f, 0.72f, 0.25f, 0.9f));
        }

        foreach (Vector2 pos in _enemyPositions)
        {
            Vector2 rel = (pos - pPos) * scale;
            if (rel.Length() > radius - 5f) continue;
            DrawCircle(center + rel, 3f, new Color(0.95f, 0.3f, 0.26f, 0.9f));
        }

        foreach (Vector2 pos in _portalPositions)
        {
            Vector2 rel = (pos - pPos) * scale;
            if (rel.Length() > radius - 6f)
            {
                rel = rel.Normalized() * (radius - 6f);
            }
            DrawCircle(center + rel, 4.5f, new Color(0.24f, 0.9f, 0.6f, 1f));
        }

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
