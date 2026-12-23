using Godot;
using ProjectHelix.Weapons;

namespace ProjectHelix.Enemies;

/// <summary>
/// Hostile human raider AI that keeps a preferred range and fires projectiles at the player.
/// </summary>
public partial class HumanEnemy : EnemyBase
{
    [ExportGroup("Ranged Combat")]
    [Export]
    public PackedScene? ProjectileScene { get; set; }

    [Export]
    public float PreferredRange { get; set; } = 240f;

    [Export]
    public float RetreatRange { get; set; } = 150f;

    [Export]
    public float ProjectileSpeed { get; set; } = 520f;

    private Marker2D _muzzle = null!;

    public override void _Ready()
    {
        base._Ready();
        _muzzle = GetNode<Marker2D>("BodyVisual/Muzzle");
    }

    protected override void UpdateBehavior(Vector2 directionToTarget, float distance, float dt)
    {
        if (distance > DetectionRange)
        {
            State = EnemyState.Idle;
            Velocity = Velocity.MoveToward(Vector2.Zero, 600f * dt);
            return;
        }

        if (distance > PreferredRange)
        {
            State = EnemyState.Chase;
            Velocity = directionToTarget * MoveSpeed;
        }
        else if (distance < RetreatRange)
        {
            State = EnemyState.Attack;
            Velocity = -directionToTarget * (MoveSpeed * 0.7f);
        }
        else
        {
            State = EnemyState.Attack;
            Velocity = Velocity.MoveToward(Vector2.Zero, 700f * dt);
        }

        if (distance <= AttackRange && CooldownRemaining <= 0.0)
        {
            Fire(directionToTarget);
            CooldownRemaining = AttackCooldown;
        }
    }

    private void Fire(Vector2 direction)
    {
        if (ProjectileScene is null)
        {
            return;
        }

        Projectile projectile = ProjectileScene.Instantiate<Projectile>();
        projectile.GlobalPosition = _muzzle.GlobalPosition;
        projectile.Direction = direction.Normalized();
        projectile.Speed = ProjectileSpeed;
        projectile.Damage = AttackDamage;
        projectile.CollisionLayer = 16; // Layer 5: Enemy projectile
        projectile.CollisionMask = 3;   // Layers 1 + 2: Walls + Player
        GetParent().AddChild(projectile);
    }
}
