using Godot;
using ProjectHelix.Components;
using ProjectHelix.Core;
using ProjectHelix.UI;

namespace ProjectHelix.Weapons;

/// <summary>
/// Lightweight projectile fired by player or enemy weapons.
/// Applies damage, floating damage numbers, knockback, and impact SFX.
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
        HealthComponent? health = body.GetNodeOrNull<HealthComponent>("HealthComponent");
        if (health is not null && !health.IsDead)
        {
            health.TakeDamage(Damage);
            GameManager.Instance?.PlaySfx("hit", 0.08f);

            Color color = body.IsInGroup("player")
                ? new Color(1f, 0.35f, 0.32f, 1f)
                : new Color(1f, 0.92f, 0.45f, 1f);
            DamageNumber.Spawn(GetParent(), body.GlobalPosition, Damage, color);

            if (body.HasMethod("ApplyKnockback"))
            {
                body.Call("ApplyKnockback", Direction * 160f);
            }
        }

        QueueFree();
    }
}
