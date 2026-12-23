using Godot;
using ProjectHelix.AI;
using ProjectHelix.Components;
using ProjectHelix.Core;
using ProjectHelix.Inventory;
using ProjectHelix.World;

namespace ProjectHelix.Enemies;

public enum EnemyState
{
    Idle,
    Patrol,
    Investigate,
    Chase,
    SeekCover,
    PeekAndFire,
    Flank,
    ReloadInCover,
    Retreat,
    Attack,
    Dead
}

/// <summary>
/// Modular, mobile-optimized NPC base class driven by an AiProfile resource and AiBlackboard.
/// Staggers perception/tactical ticks across frames via ThinkInterval for smooth Android performance.
/// Subclasses only implement DecideAndMove() for their archetype.
/// </summary>
public abstract partial class EnemyBase : CharacterBody2D
{
    [ExportGroup("AI Profile")]
    [Export]
    public AiProfile? Profile { get; set; }

    [ExportGroup("Fallback Stats (used if no Profile assigned)")]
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

    protected EnemyState State { get; set; } = EnemyState.Patrol;
    protected AiBlackboard Blackboard { get; } = new();
    protected AiProfile EffectiveProfile { get; private set; } = null!;
    protected HealthComponent Health { get; private set; } = null!;
    protected SpriteSheetAnimator? Animator { get; private set; }
    protected Node2D? BodyVisual { get; private set; }
    protected double CooldownRemaining { get; set; }

    private ProgressBar? _healthBar;
    private Label? _stateBadge;
    private Vector2 _knockback;
    private double _flashTimer;
    private double _corpseTimer;
    private double _thinkTimer;

    private Vector2 _spawnPosition;
    private Vector2 _wanderTarget;
    private double _wanderWaitTimer;
    private Vector2 _cachedSeparation;

    public override void _Ready()
    {
        EffectiveProfile = Profile ?? BuildFallbackProfile();
        _spawnPosition = GlobalPosition;
        PickNewWanderTarget();

        // Stagger initial think timer so NPCs don't all raycast on the exact same frame
        _thinkTimer = GD.RandRange(0.0, EffectiveProfile.ThinkInterval);

        Blackboard.AmmoInMag = EffectiveProfile.MagazineSize;
        Blackboard.BurstShotsRemaining = EffectiveProfile.BurstCount;
        Blackboard.FlankDirection = GD.Randf() > 0.5f ? Vector2.Right : Vector2.Left;

        Health = GetNode<HealthComponent>("HealthComponent");
        Animator = GetNodeOrNull<SpriteSheetAnimator>("SpriteSheetAnimator");
        _healthBar = GetNodeOrNull<ProgressBar>("HealthBar");
        BodyVisual = GetNodeOrNull<Node2D>("BodyVisual");

        Health.HealthChanged += OnHealthChanged;
        Health.Damaged += OnDamaged;
        Health.Died += OnDied;

        if (_healthBar is not null)
        {
            _healthBar.MaxValue = Health.MaxHealth;
            _healthBar.Value = Health.CurrentHealth;
            _healthBar.Visible = false;
        }

        // Small tactical state badge (? / ! / CVR / RLD) for clear combat readability
        _stateBadge = new Label
        {
            Visible = false,
            Position = new Vector2(-22f, -52f),
            Size = new Vector2(44f, 18f),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _stateBadge.AddThemeFontSizeOverride("font_size", 11);
        AddChild(_stateBadge);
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
            if (_flashTimer <= 0.0 && BodyVisual is not null)
            {
                BodyVisual.Modulate = Colors.White;
            }
        }

        if (CooldownRemaining > 0.0)
        {
            CooldownRemaining -= delta;
        }

        // Decay suppression smoothly over time
        if (Blackboard.Suppression > 0f)
        {
            Blackboard.Suppression = Mathf.Max(0f, Blackboard.Suppression - 0.25f * dt);
        }

        Blackboard.TimeSinceSeen += dt;
        if (Blackboard.CanSeeTarget)
        {
            Blackboard.ExposureTime += dt;
        }

        // Throttled tactical brain tick (saves raycasts, group queries, and cover searches on Android)
        _thinkTimer -= delta;
        if (_thinkTimer <= 0.0)
        {
            _thinkTimer = EffectiveProfile.ThinkInterval;
            UpdatePerception();
            _cachedSeparation = AiPerception.ComputeSeparation(GetTree(), this, EffectiveProfile.SeparationRadius);
            OnThinkTick(EffectiveProfile.ThinkInterval);
        }

        UpdateMovement(dt);

        // Apply cached separation steering (zero per-frame allocations)
        if (Velocity.LengthSquared() > 25f)
        {
            Velocity += _cachedSeparation * (EffectiveProfile.MoveSpeed * 0.45f);
        }

        Velocity += _knockback;
        _knockback = _knockback.MoveToward(Vector2.Zero, 850f * dt);
        MoveAndSlide();

        if (Animator is not null)
        {
            Animator.SetReloading(Blackboard.IsReloading);
            Animator.SetCover(State == EnemyState.SeekCover && Blackboard.AtCover);
            Animator.SetRunning(State is EnemyState.Retreat or EnemyState.Flank || (State == EnemyState.SeekCover && !Blackboard.AtCover));
        }

        UpdateStateBadge();
    }

    public void HearNoise(Vector2 noisePosition, float radius)
    {
        if (State == EnemyState.Dead)
        {
            return;
        }

        float effectiveRadius = Mathf.Min(radius, EffectiveProfile.HearingRange);
        if (GlobalPosition.DistanceTo(noisePosition) <= effectiveRadius)
        {
            Blackboard.RecordSound(noisePosition);
            if (State is EnemyState.Idle or EnemyState.Patrol)
            {
                State = EnemyState.Investigate;
            }
        }
    }

    public void OnAllyAlert(Vector2 threatPosition)
    {
        if (State == EnemyState.Dead || Blackboard.CanSeeTarget)
        {
            return;
        }

        Blackboard.RecordSound(threatPosition);
        if (State is EnemyState.Idle or EnemyState.Patrol)
        {
            State = EnemyState.Investigate;
        }
    }

    public void ApplyKnockback(Vector2 impulse)
    {
        _knockback = impulse;
    }

    protected virtual void OnThinkTick(float thinkDt)
    {
    }

    protected abstract void UpdateMovement(float dt);

    protected void UpdatePerception()
    {
        Node2D? player = Blackboard.Target;
        if (player is null || !IsInstanceValid(player))
        {
            player = GetTree().GetFirstNodeInGroup("player") as Node2D;
            Blackboard.Target = player;
        }

        if (player is null)
        {
            Blackboard.CanSeeTarget = false;
            return;
        }

        float facing = BodyVisual?.Rotation ?? Rotation;
        bool visible = AiPerception.CanSeeTarget(
            GetWorld2D().DirectSpaceState,
            GlobalPosition,
            facing,
            player.GlobalPosition,
            EffectiveProfile
        );

        if (visible)
        {
            bool newlySpotted = !Blackboard.CanSeeTarget;
            Blackboard.RecordSighting(player);

            if (newlySpotted && !Blackboard.HasAlertedAllies)
            {
                Blackboard.HasAlertedAllies = true;
                AiPerception.AlertNearbyAllies(GetTree(), this, player.GlobalPosition, EffectiveProfile.AlertAlliesRadius);
            }
        }
        else
        {
            Blackboard.CanSeeTarget = false;
            if (Blackboard.TimeSinceSeen > EffectiveProfile.MemoryDuration)
            {
                Blackboard.ClearMemory();
            }
        }
    }

    protected void FacePoint(Vector2 point, float dt, float turnSpeed = 10f)
    {
        if (BodyVisual is null)
        {
            return;
        }

        float targetAngle = (point - GlobalPosition).Angle();
        BodyVisual.Rotation = Mathf.LerpAngle(BodyVisual.Rotation, targetAngle, Mathf.Clamp(turnSpeed * dt, 0f, 1f));
    }

    protected Vector2 SteerAroundWalls(Vector2 desiredDir)
    {
        PhysicsDirectSpaceState2D space = GetWorld2D().DirectSpaceState;
        if (AiPerception.HasLineOfSight(space, GlobalPosition, GlobalPosition + desiredDir * 56f))
        {
            return desiredDir;
        }

        Vector2 left = desiredDir.Rotated(-0.65f);
        if (AiPerception.HasLineOfSight(space, GlobalPosition, GlobalPosition + left * 56f))
        {
            return left;
        }

        Vector2 right = desiredDir.Rotated(0.65f);
        return AiPerception.HasLineOfSight(space, GlobalPosition, GlobalPosition + right * 56f) ? right : desiredDir;
    }

    protected void MoveTowardPoint(Vector2 destination, float speed, float dt)
    {
        Vector2 toDest = destination - GlobalPosition;
        float dist = toDest.Length();
        if (dist <= 6f)
        {
            Velocity = Velocity.MoveToward(Vector2.Zero, 600f * dt);
            return;
        }

        Vector2 dir = SteerAroundWalls(toDest / dist);
        FacePoint(GlobalPosition + dir * 40f, dt, 9f);
        Velocity = Velocity.MoveToward(dir * speed, 900f * dt);
    }

    protected void UpdatePatrol(float dt)
    {
        if (_wanderWaitTimer > 0.0)
        {
            _wanderWaitTimer -= dt;
            Velocity = Velocity.MoveToward(Vector2.Zero, 420f * dt);
            State = EnemyState.Idle;
            return;
        }

        Vector2 toWander = _wanderTarget - GlobalPosition;
        if (toWander.Length() <= 20f)
        {
            _wanderWaitTimer = GD.RandRange(1.4, 3.0);
            PickNewWanderTarget();
            return;
        }

        State = EnemyState.Patrol;
        MoveTowardPoint(_wanderTarget, EffectiveProfile.PatrolSpeed, dt);
    }

    protected void UpdateInvestigate(float dt)
    {
        if (!Blackboard.LastKnownPosition.HasValue)
        {
            State = EnemyState.Patrol;
            return;
        }

        Vector2 target = Blackboard.LastKnownPosition.Value;
        if (GlobalPosition.DistanceTo(target) <= 30f)
        {
            Blackboard.ClearMemory();
            State = EnemyState.Patrol;
            Velocity = Vector2.Zero;
            return;
        }

        State = EnemyState.Investigate;
        MoveTowardPoint(target, EffectiveProfile.MoveSpeed * 0.85f, dt);
    }

    private void UpdateStateBadge()
    {
        if (_stateBadge is null)
        {
            return;
        }

        switch (State)
        {
            case EnemyState.Investigate:
                _stateBadge.Visible = true;
                _stateBadge.Text = "?";
                _stateBadge.Modulate = new Color(1f, 0.86f, 0.35f, 0.95f);
                break;
            case EnemyState.ReloadInCover:
                _stateBadge.Visible = true;
                _stateBadge.Text = "RLD";
                _stateBadge.Modulate = new Color(0.7f, 0.85f, 1f, 0.95f);
                break;
            case EnemyState.SeekCover:
            case EnemyState.Retreat:
                _stateBadge.Visible = true;
                _stateBadge.Text = "CVR";
                _stateBadge.Modulate = new Color(1f, 0.6f, 0.25f, 0.95f);
                break;
            case EnemyState.Attack:
            case EnemyState.PeekAndFire:
                _stateBadge.Visible = true;
                _stateBadge.Text = "!";
                _stateBadge.Modulate = new Color(1f, 0.32f, 0.28f, 0.95f);
                break;
            default:
                _stateBadge.Visible = false;
                break;
        }
    }

    private void PickNewWanderTarget()
    {
        float angle = (float)GD.RandRange(0, Mathf.Tau);
        float radius = (float)GD.RandRange(30f, EffectiveProfile.PatrolRadius);
        _wanderTarget = _spawnPosition + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    private AiProfile BuildFallbackProfile()
    {
        return new AiProfile
        {
            MoveSpeed = MoveSpeed,
            VisionRange = DetectionRange,
            AttackRange = AttackRange,
            AttackDamage = AttackDamage,
            AttackCooldown = AttackCooldown
        };
    }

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
        if (BodyVisual is not null)
        {
            BodyVisual.Modulate = new Color(2.2f, 1.3f, 1.3f, 1f);
            _flashTimer = 0.08;
        }
        Animator?.PlayHit();

        Blackboard.AddSuppression(0.45f);

        if (Blackboard.Target is not null && IsInstanceValid(Blackboard.Target))
        {
            Blackboard.RecordSound(Blackboard.Target.GlobalPosition);
            if (!Blackboard.HasAlertedAllies)
            {
                Blackboard.HasAlertedAllies = true;
                AiPerception.AlertNearbyAllies(GetTree(), this, Blackboard.Target.GlobalPosition, EffectiveProfile.AlertAlliesRadius);
            }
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
        if (_stateBadge is not null)
        {
            _stateBadge.Visible = false;
        }
        Animator?.PlayDeath();
        GameManager.Instance?.PlaySfx("enemy_die", 0.08f);
        GameManager.Instance?.RecordKill();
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
