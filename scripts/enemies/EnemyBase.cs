using Godot;
using ProjectHelix.Components;
using ProjectHelix.Core;
using ProjectHelix.Inventory;
using ProjectHelix.World;

namespace ProjectHelix.Enemies;

public enum EnemyState
{
    Idle,
    Chase,
    Attack,
    Dead
}

/// <summary>
/// Base class for post-apocalyptic enemies (zombies and hostile humans).
/// Includes hit flash, knockback, attack/death animations, line-of-sight checks,
/// wall-avoidance steering, and loot pouch drops on death.
/// </summary>
public abstract partial class EnemyBase : CharacterBody2D
{
    [ExportGroup("Stats")]
    [Export]
    public float MoveSpeed { get; set; } = 120f;

    [Export]
    public float DetectionRange { get; set; } = 420f;

    [Export]
    public float AttackRange { get; set; } = 46f;

    [Export]
    public float AttackDamage { get; set; } = 12f;

    [Export]
    public float AttackCooldown { get; set; } = 1.0f;

    [ExportGroup("Loot Drops")]
    [Export]
    public PackedScene? LootDropScene { get; set; }

    [Export]
    public ItemData[] DropPool { get; set; } = [];

    protected EnemyState State { get; set; } = EnemyState.Idle;
    protected HealthComponent Health { get; private set; } = null!;
    protected SpriteSheetAnimator? Animator { get; private set; }
    protected Node2D? Target { get; private set; }
    protected double CooldownRemaining { get; set; }

    private ProgressBar? _healthBar;
    private Node2D? _bodyVisual;
    private Vector2 _knockback;
    private double _flashTimer;
    private double _corpseTimer;

    public override void _Ready()
    {
        Health = GetNode<HealthComponent>("HealthComponent");
        Animator = GetNodeOrNull<SpriteSheetAnimator>("SpriteSheetAnimator");
        _healthBar = GetNodeOrNull<ProgressBar>("HealthBar");
        _bodyVisual = GetNodeOrNull<Node2D>("BodyVisual");

        Health.HealthChanged += OnHealthChanged;
        Health.Damaged += OnDamaged;
        Health.Died += OnDied;

        if (_healthBar is not null)
        {
            _healthBar.MaxValue = Health.MaxHealth;
            _healthBar.Value = Health.CurrentHealth;
            _healthBar.Visible = false;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        if (State == EnemyState.Dead)
        {
            _corpseTimer -= delta;
            if (_corpseTimer <= 0.0)
            {
                QueueFree();
            }
            return;
        }

        if (_flashTimer > 0.0)
        {
            _flashTimer -= delta;
            if (_flashTimer <= 0.0 && _bodyVisual is not null)
            {
                _bodyVisual.Modulate = Colors.White;
            }
        }

        if (CooldownRemaining > 0.0)
        {
            CooldownRemaining -= delta;
        }

        Target ??= GetTree().GetFirstNodeInGroup("player") as Node2D;
        if (Target is null || !IsInstanceValid(Target))
        {
            Velocity = Vector2.Zero;
            return;
        }

        Vector2 toTarget = Target.GlobalPosition - GlobalPosition;
        float distance = toTarget.Length();
        Vector2 direction = distance > 0.001f ? toTarget / distance : Vector2.Right;

        if (_bodyVisual is not null && distance <= DetectionRange)
        {
            _bodyVisual.Rotation = direction.Angle();
        }

        UpdateBehavior(direction, distance, dt);
        Velocity += _knockback;
        _knockback = _knockback.MoveToward(Vector2.Zero, 850f * dt);
        MoveAndSlide();
    }

    public void ApplyKnockback(Vector2 impulse)
    {
        _knockback = impulse;
    }

    protected bool HasLineOfSight(Vector2 targetPosition)
    {
        PhysicsDirectSpaceState2D space = GetWorld2D().DirectSpaceState;
        PhysicsRayQueryParameters2D query = PhysicsRayQueryParameters2D.Create(GlobalPosition, targetPosition, 1u);
        Godot.Collections.Dictionary hit = space.IntersectRay(query);
        return hit.Count == 0;
    }

    protected Vector2 SteerAroundWalls(Vector2 desiredDir)
    {
        if (HasLineOfSight(GlobalPosition + desiredDir * 52f))
        {
            return desiredDir;
        }

        Vector2 left = desiredDir.Rotated(-0.65f);
        if (HasLineOfSight(GlobalPosition + left * 52f))
        {
            return left;
        }

        Vector2 right = desiredDir.Rotated(0.65f);
        return HasLineOfSight(GlobalPosition + right * 52f) ? right : desiredDir;
    }

    protected abstract void UpdateBehavior(Vector2 directionToTarget, float distance, float dt);

    protected virtual void OnHealthChanged(float current, float max)
    {
        if (_healthBar is not null)
        {
            _healthBar.MaxValue = max;
            _healthBar.Value = current;
            _healthBar.Visible = current < max && current > 0f;
        }
    }

    protected virtual void OnDamaged(float amount)
    {
        if (_bodyVisual is not null)
        {
            _bodyVisual.Modulate = new Color(2.2f, 1.3f, 1.3f, 1f);
            _flashTimer = 0.08;
        }
    }

    protected virtual void OnDied()
    {
        State = EnemyState.Dead;
        CollisionLayer = 0;
        CollisionMask = 0;
        Velocity = Vector2.Zero;
        if (_healthBar is not null)
        {
            _healthBar.Visible = false;
        }
        Animator?.PlayDeath();
        GameManager.Instance?.PlaySfx("enemy_die", 0.08f);
        SpawnLootDrop();
        _corpseTimer = 2.0;
    }

    private void SpawnLootDrop()
    {
        if (LootDropScene is null || DropPool.Length == 0)
        {
            return;
        }

        if (GD.Randf() > 0.8f)
        {
            return;
        }

        ItemData picked = DropPool[GD.RandRange(0, DropPool.Length - 1)];
        int qty = picked.Category == ItemCategory.Ammo ? GD.RandRange(6, 14) : 1;

        if (LootDropScene.Instantiate() is LootCrate pouch)
        {
            pouch.GlobalPosition = GlobalPosition;
            pouch.LootItems = [picked];
            pouch.LootQuantities = [qty];
            GetParent().CallDeferred(Node.MethodName.AddChild, pouch);
        }
    }
}
