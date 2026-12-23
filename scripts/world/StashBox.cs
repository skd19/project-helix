using Godot;

namespace ProjectHelix.World;

/// <summary>
/// Interactable Safe Zone stash box allowing players to store and retrieve items across raids.
/// </summary>
public partial class StashBox : Area2D
{
    private Label _prompt = null!;
    private Node2D? _nearbyPlayer;

    public override void _Ready()
    {
        _prompt = GetNode<Label>("PromptLabel");
        _prompt.Visible = false;

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("interact") && _nearbyPlayer is not null)
        {
            _nearbyPlayer.Call("RequestOpenStash");
        }
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body.IsInGroup("player"))
        {
            _nearbyPlayer = body;
            _prompt.Visible = true;
            body.Call("SetNearbyStash", this);
        }
    }

    private void OnBodyExited(Node2D body)
    {
        if (body == _nearbyPlayer)
        {
            _nearbyPlayer = null;
            _prompt.Visible = false;
            body.Call("ClearNearbyStash", this);
        }
    }
}
