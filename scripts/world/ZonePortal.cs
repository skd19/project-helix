using Godot;
using ProjectHelix.Core;

namespace ProjectHelix.World;

/// <summary>
/// Interactable zone/instance portal that transitions between Safe Zone and Raid Zone scenes.
/// </summary>
public partial class ZonePortal : Area2D
{
    [Export(PropertyHint.File, "*.tscn")]
    public string TargetScenePath { get; set; } = string.Empty;

    [Export]
    public string PortalLabel { get; set; } = "TRAVEL";

    [Export]
    public Color PortalColor { get; set; } = new(0.25f, 0.72f, 0.92f, 0.85f);

    private Label _prompt = null!;
    private Polygon2D _ring = null!;
    private Node2D? _nearbyPlayer;

    public bool HasNearbyPlayer => _nearbyPlayer is not null;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("PromptLabel");
        _ring = GetNode<Polygon2D>("PortalVisual");
        _ring.Color = PortalColor;
        _prompt.Text = $"[E] {PortalLabel}";
        _prompt.Visible = false;

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("interact") && _nearbyPlayer is not null)
        {
            Activate(_nearbyPlayer);
        }
    }

    public void Activate(Node player)
    {
        if (string.IsNullOrEmpty(TargetScenePath))
        {
            return;
        }

        if (GameManager.Instance is not null)
        {
            GameManager.Instance.TravelToScene(TargetScenePath, player);
        }
        else
        {
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, TargetScenePath);
        }
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body.IsInGroup("player"))
        {
            _nearbyPlayer = body;
            _prompt.Visible = true;
            body.Call("SetNearbyPortal", this);
        }
    }

    private void OnBodyExited(Node2D body)
    {
        if (body == _nearbyPlayer)
        {
            _nearbyPlayer = null;
            _prompt.Visible = false;
            body.Call("ClearNearbyPortal", this);
        }
    }
}
