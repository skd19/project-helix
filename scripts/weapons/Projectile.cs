using Godot;

namespace ProjectHelix.Weapons;

/// <summary>
/// Lightweight projectile fired by the player's weapon.
/// </summary>
public partial class Projectile : Area2D
{
    [Export]
    public float Speed { get; set; } = 900f;

    [Export]
    public float Lifetime { get; set; } = 1.5f;

    [Export]
    public float Damage { get; set; } = 25f;

    public Vector2 Direction { get; set; } = Vector2.Right;

    private double _elapsed;

    public override void _Ready()
    {
        Rotation = Direction.Angle();
        BodyEntered += OnBodyEntered;
    }

    public override void _PhysicsProcess(double delta)
    {
        GlobalPosition += Direction * Speed * (float)delta;
        _elapsed += delta;

        if (_elapsed >= Lifetime)
        {
            QueueFree();
        }
    }

    private void OnBodyEntered(Node2D body)
    {
        QueueFree();
    }
}
