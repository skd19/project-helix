using Godot;
using ProjectHelix.Components;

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
/// Uses a child HealthComponent and a simple Idle / Chase / Attack state machine.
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

    protected EnemyState State { get; set; } = EnemyState.Idle;
    protected HealthComponent Health { get; private set; } = null!;
    protected Node2D? Target { get; private set; }
    protected double CooldownRemaining { get; set; }

    private ProgressBar? _healthBar;
    private Node2D? _bodyVisual;

    public override void _Ready()
    {
        Health = GetNode<HealthComponent>("HealthComponent");
        _healthBar = GetNodeOrNull<ProgressBar>("HealthBar");
        _bodyVisual = GetNodeOrNull<Node2D>("BodyVisual");

        Health.HealthChanged += OnHealthChanged;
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
        if (State == EnemyState.Dead)
        {
            return;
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

        UpdateBehavior(direction, distance, (float)delta);
        MoveAndSlide();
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

    protected virtual void OnDied()
    {
        State = EnemyState.Dead;
        QueueFree();
    }
}
