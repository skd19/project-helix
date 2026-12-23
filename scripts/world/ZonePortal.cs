using Godot;
using ProjectHelix.Core;

namespace ProjectHelix.World;

/// <summary>
/// Interactable zone/instance portal that transitions between Safe Zone and Raid Zone scenes.
/// Supports an optional extraction hold timer (e.g., 3s for EXTRACT) with progress display.
/// </summary>
public partial class ZonePortal : Area2D
{
    [Export(PropertyHint.File, "*.tscn")]
    public string TargetScenePath { get; set; } = string.Empty;

    [Export]
    public string PortalLabel { get; set; } = "TRAVEL";

    [Export]
    public Color PortalColor { get; set; } = new(0.25f, 0.72f, 0.92f, 0.85f);

    [Export]
    public float ExtractionHoldSeconds { get; set; } = 0f;

    [Export]
    public bool ShowSummaryOnComplete { get; set; } = false;

    private Label _prompt = null!;
    private Polygon2D _ring = null!;
    private Node2D? _nearbyPlayer;
    private float _holdProgress;
    private bool _extracting;
    private bool _completed;

    public bool HasNearbyPlayer => _nearbyPlayer is not null;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("PromptLabel");
        _ring = GetNode<Polygon2D>("PortalVisual");
        _ring.Color = PortalColor;
        _prompt.Text = ExtractionHoldSeconds > 0f ? PortalLabel : $"[E] {PortalLabel}";
        _prompt.Visible = false;

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    public override void _Process(double delta)
    {
        if (!_extracting || _completed || _nearbyPlayer is null)
        {
            return;
        }

        _holdProgress += (float)delta;
        float remaining = Mathf.Max(0f, ExtractionHoldSeconds - _holdProgress);
        _prompt.Text = $"EXTRACTING... {remaining:0.0}s";

        if (_holdProgress >= ExtractionHoldSeconds)
        {
            _completed = true;
            _extracting = false;
            FinishTravel(_nearbyPlayer);
        }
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
        if (string.IsNullOrEmpty(TargetScenePath) || _completed)
        {
            return;
        }

        if (ExtractionHoldSeconds > 0f && !_extracting)
        {
            _extracting = true;
            _holdProgress = 0f;
            _prompt.Visible = true;
            return;
        }

        if (ExtractionHoldSeconds <= 0f)
        {
            _completed = true;
            FinishTravel(player);
        }
    }

    private void FinishTravel(Node player)
    {
        if (ShowSummaryOnComplete && GameManager.Instance is not null)
        {
            GameManager.Instance.CompleteExtraction(player, TargetScenePath);
        }
        else if (GameManager.Instance is not null)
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
            if (ExtractionHoldSeconds > 0f && !_completed)
            {
                _extracting = true;
                _holdProgress = 0f;
            }
            body.Call("SetNearbyPortal", this);
        }
    }

    private void OnBodyExited(Node2D body)
    {
        if (body == _nearbyPlayer)
        {
            _nearbyPlayer = null;
            _extracting = false;
            _holdProgress = 0f;
            _prompt.Text = ExtractionHoldSeconds > 0f ? PortalLabel : $"[E] {PortalLabel}";
            _prompt.Visible = false;
            body.Call("ClearNearbyPortal", this);
        }
    }
}
