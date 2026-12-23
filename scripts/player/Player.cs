using Godot;
using ProjectHelix.Components;
using ProjectHelix.Controls;
using ProjectHelix.Core;
using ProjectHelix.Inventory;
using ProjectHelix.Weapons;
using ProjectHelix.World;

namespace ProjectHelix.Player;

/// <summary>
/// Top-down 2D twin-stick player controller with multi-weapon firing/reloading,
/// stamina-based dodge dash, quick-heal, hit-flash/i-frames, aim laser line,
/// gunshot noise alerts, camera shake, and loot/portal/stash hooks.
/// </summary>
public partial class Player : CharacterBody2D
{
    [Signal]
    public delegate void NearbyLootChangedEventHandler(bool available);

    [Signal]
    public delegate void NearbyPortalChangedEventHandler(bool available, string label);

    [Signal]
    public delegate void NearbyStashChangedEventHandler(bool available);

    [Signal]
    public delegate void PlayerDiedEventHandler();

    [Signal]
    public delegate void StashOpenRequestedEventHandler();

    [Signal]
    public delegate void StaminaChangedEventHandler(float current, float max);

    [ExportGroup("Movement")]
    [Export]
    public float MoveSpeed { get; set; } = 260f;

    [Export]
    public float Acceleration { get; set; } = 1800f;

    [Export]
    public float Friction { get; set; } = 1600f;

    [ExportGroup("Dash & Stamina")]
    [Export]
    public float MaxStamina { get; set; } = 100f;

    [Export]
    public float StaminaRegenRate { get; set; } = 26f;

    [Export]
    public float DashCost { get; set; } = 35f;

    [Export]
    public float DashSpeed { get; set; } = 680f;

    [Export]
    public float DashDuration { get; set; } = 0.16f;

    [ExportGroup("Combat")]
    [Export]
    public PackedScene? ProjectileScene { get; set; }

    [Export(PropertyHint.Range, "0.1,1.0,0.05")]
    public float AimFireThreshold { get; set; } = 0.45f;

    [Export]
    public bool ShowAimLaser { get; set; } = true;

    [Export]
    public float AimLaserLength { get; set; } = 220f;

    [ExportGroup("Controls")]
    [Export]
    public TouchJoystick? MoveJoystick { get; set; }

    [Export]
    public TouchJoystick? AimJoystick { get; set; }

    [Export]
    public bool UseMouseAimOnDesktop { get; set; } = true;

    public float CurrentStamina { get; private set; }

    private Marker2D _muzzle = null!;
    private Camera2D _camera = null!;
    private AnimatedSprite2D? _sprite;
    private WeaponComponent? _weapon;
    private HealthComponent? _health;
    private InventoryComponent? _inventory;
    private SpriteSheetAnimator? _animator;

    private double _fireCooldown;
    private double _stepTimer;
    private double _dashTimer;
    private double _flashTimer;
    private Vector2 _dashDirection = Vector2.Right;
    private float _shakeIntensity;
    private bool _isDead;

    private LootCrate? _nearbyLootCrate;
    private ZonePortal? _nearbyPortal;
    private StashBox? _nearbyStash;

    public override void _Ready()
    {
        _muzzle = GetNode<Marker2D>("Muzzle");
        _camera = GetNode<Camera2D>("Camera2D");
        _sprite = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
        _weapon = GetNodeOrNull<WeaponComponent>("WeaponComponent");
        _health = GetNodeOrNull<HealthComponent>("HealthComponent");
        _inventory = GetNodeOrNull<InventoryComponent>("InventoryComponent");
        _animator = GetNodeOrNull<SpriteSheetAnimator>("SpriteSheetAnimator");

        MoveJoystick ??= GetParent()?.GetNodeOrNull<TouchJoystick>("TouchControls/MoveJoystick");
        AimJoystick ??= GetParent()?.GetNodeOrNull<TouchJoystick>("TouchControls/AimJoystick");

        CurrentStamina = MaxStamina;

        if (_health is not null)
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
        }

        GameManager.Instance?.RestorePlayerState(this);
        if (_weapon is not null)
        {
            _weapon.AttachmentsChanged += QueueRedraw;
        }
        ApplyAppearance();
        EmitSignal(SignalName.StaminaChanged, CurrentStamina, MaxStamina);
    }

    public void ApplyAppearance()
    {
        if (GameManager.Instance is null)
        {
            return;
        }

        var appearance = GameManager.Instance.Data.Appearance;
        if (_sprite is not null && _flashTimer <= 0.0)
        {
            _sprite.Modulate = appearance.GetOutfitTint();
        }
        if (_health is not null)
        {
            _health.DamageReduction = appearance.GetDamageReduction();
        }
        if (_inventory is not null)
        {
            _inventory.Capacity = appearance.GetBackpackCapacity();
        }
    }

    public override void _Draw()
    {
        if (!ShowAimLaser || _isDead)
        {
            return;
        }

        float length = AimLaserLength + (_weapon?.ActiveLaserLengthBonus ?? 0f);
        Color laserColor = _weapon?.ActiveLaserColor ?? new Color(1f, 0.25f, 0.22f, 0.28f);

        Vector2 start = _muzzle.Position;
        Vector2 end = start + new Vector2(length, 0f);
        DrawLine(start, end, laserColor, 1.8f, true);
        DrawCircle(end, 2.5f, new Color(laserColor.R, laserColor.G, laserColor.B, 0.7f));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_isDead)
        {
            return;
        }

        if (@event.IsActionPressed("reload"))
        {
            RequestReload();
        }
        else if (@event.IsActionPressed("switch_weapon"))
        {
            RequestCycleWeapon();
        }
        else if (@event.IsActionPressed("dash"))
        {
            RequestDash();
        }
        else if (@event.IsActionPressed("quick_heal"))
        {
            RequestQuickHeal();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        UpdateCameraShake(dt);

        if (_flashTimer > 0.0)
        {
            _flashTimer -= delta;
            if (_flashTimer <= 0.0 && _sprite is not null)
            {
                _sprite.Modulate = GameManager.Instance?.Data.Appearance.GetOutfitTint() ?? Colors.White;
            }
        }

        if (_isDead)
        {
            Velocity = Vector2.Zero;
            return;
        }

        if (_fireCooldown > 0.0)
        {
            _fireCooldown -= delta;
        }

        // Regenerate stamina when not dashing (emit signal only on >=1.0 change)
        if (_dashTimer <= 0.0 && CurrentStamina < MaxStamina)
        {
            float prev = CurrentStamina;
            CurrentStamina = Mathf.Min(MaxStamina, CurrentStamina + StaminaRegenRate * dt);
            if (Mathf.FloorToInt(prev) != Mathf.FloorToInt(CurrentStamina) || CurrentStamina >= MaxStamina)
            {
                EmitSignal(SignalName.StaminaChanged, CurrentStamina, MaxStamina);
            }
        }

        Vector2 moveInput = GetMoveInput();

        if (_dashTimer > 0.0)
        {
            _dashTimer -= delta;
            Velocity = _dashDirection * DashSpeed;
            MoveAndSlide();
        }
        else
        {
            UpdateMovement(moveInput, dt);
        }

        _animator?.SetRunning(_dashTimer > 0.0);
        _animator?.SetReloading(_weapon?.IsReloading ?? false);

        (Vector2 aimDirection, bool wantsToFire) = GetAimInput();
        UpdateFacing(aimDirection, moveInput);

        if (wantsToFire && _fireCooldown <= 0.0 && _dashTimer <= 0.0)
        {
            Fire(aimDirection);
            _fireCooldown = _weapon?.ActiveFireRate ?? 0.2f;
        }
    }

    public void RequestDash()
    {
        if (_isDead || _dashTimer > 0.0 || CurrentStamina < DashCost)
        {
            return;
        }

        Vector2 dir = GetMoveInput();
        _dashDirection = dir.LengthSquared() > 0.001f ? dir.Normalized() : Vector2.FromAngle(Rotation);
        _dashTimer = DashDuration;
        CurrentStamina -= DashCost;
        _health?.GrantInvulnerability(DashDuration + 0.08);
        GameManager.Instance?.PlaySfx("footstep", 0.14f);
        EmitSignal(SignalName.StaminaChanged, CurrentStamina, MaxStamina);
    }

    public bool RequestQuickHeal()
    {
        if (_isDead || _inventory is null || _health is null || _health.CurrentHealth >= _health.MaxHealth)
        {
            return false;
        }

        // Prefer bandage first, then any other healing item (e.g. canned food)
        int healIndex = -1;
        for (int i = 0; i < _inventory.Slots.Count; i++)
        {
            if (_inventory.Slots[i].Item.Id == "bandage")
            {
                healIndex = i;
                break;
            }
            if (healIndex == -1 && _inventory.Slots[i].Item.HealAmount > 0f)
            {
                healIndex = i;
            }
        }

        if (healIndex == -1)
        {
            return false;
        }

        bool used = _inventory.UseSlot(healIndex, this);
        if (used)
        {
            GameManager.Instance?.PlaySfx("loot", 0.06f);
        }
        return used;
    }

    public void RequestReload()
    {
        if (_weapon is not null && _weapon.TryReload())
        {
            GameManager.Instance?.PlaySfx("reload", 0.04f);
        }
    }

    public void RequestCycleWeapon()
    {
        _weapon?.CycleWeapon();
    }

    public void RequestLoot()
    {
        if (_nearbyLootCrate is not null && IsInstanceValid(_nearbyLootCrate))
        {
            if (_nearbyLootCrate.TryLoot(this))
            {
                _animator?.PlayInteract();
                GameManager.Instance?.PlaySfx("loot", 0.05f);
            }
        }
    }

    public void RequestPortalTravel()
    {
        if (_nearbyPortal is not null && IsInstanceValid(_nearbyPortal))
        {
            _nearbyPortal.Activate(this);
        }
    }

    public void RequestOpenStash()
    {
        if (_nearbyStash is not null && IsInstanceValid(_nearbyStash))
        {
            _animator?.PlayInteract();
            EmitSignal(SignalName.StashOpenRequested);
        }
    }

    public void SetNearbyLootCrate(LootCrate crate)
    {
        _nearbyLootCrate = crate;
        EmitSignal(SignalName.NearbyLootChanged, true);
    }

    public void ClearNearbyLootCrate(LootCrate crate)
    {
        if (_nearbyLootCrate == crate)
        {
            _nearbyLootCrate = null;
            EmitSignal(SignalName.NearbyLootChanged, false);
        }
    }

    public void SetNearbyPortal(ZonePortal portal)
    {
        _nearbyPortal = portal;
        EmitSignal(SignalName.NearbyPortalChanged, true, portal.PortalLabel);
    }

    public void ClearNearbyPortal(ZonePortal portal)
    {
        if (_nearbyPortal == portal)
        {
            _nearbyPortal = null;
            EmitSignal(SignalName.NearbyPortalChanged, false, string.Empty);
        }
    }

    public void SetNearbyStash(StashBox stash)
    {
        _nearbyStash = stash;
        EmitSignal(SignalName.NearbyStashChanged, true);
    }

    public void ClearNearbyStash(StashBox stash)
    {
        if (_nearbyStash == stash)
        {
            _nearbyStash = null;
            EmitSignal(SignalName.NearbyStashChanged, false);
        }
    }

    public void AddCameraShake(float amount)
    {
        _shakeIntensity = Mathf.Max(_shakeIntensity, amount);
    }

    private void OnDamaged(float amount)
    {
        AddCameraShake(6.5f);
        _animator?.PlayHit();
        if (_sprite is not null)
        {
            _sprite.Modulate = new Color(2.4f, 0.85f, 0.85f, 1f);
            _flashTimer = 0.14;
        }
    }

    private void OnDied()
    {
        _isDead = true;
        _animator?.PlayDeath();
        CollisionLayer = 0;
        QueueRedraw();
        EmitSignal(SignalName.PlayerDied);
    }

    private void UpdateCameraShake(float dt)
    {
        if (_shakeIntensity > 0.1f)
        {
            _camera.Offset = new Vector2(
                (float)GD.RandRange(-_shakeIntensity, _shakeIntensity),
                (float)GD.RandRange(-_shakeIntensity, _shakeIntensity)
            );
            _shakeIntensity = Mathf.MoveToward(_shakeIntensity, 0f, 32f * dt);
        }
        else
        {
            _camera.Offset = Vector2.Zero;
        }
    }

    private Vector2 GetMoveInput()
    {
        if (MoveJoystick is { IsActive: true })
        {
            return MoveJoystick.Output;
        }

        Vector2 keyboard = Input.GetVector("move_left", "move_right", "move_up", "move_down");
        if (keyboard.LengthSquared() > 0.001f)
        {
            return keyboard;
        }

        Vector2 pad = new(
            Input.GetJoyAxis(0, JoyAxis.LeftX),
            Input.GetJoyAxis(0, JoyAxis.LeftY)
        );
        return pad.Length() > 0.2f ? pad.LimitLength(1f) : Vector2.Zero;
    }

    private (Vector2 Direction, bool WantsToFire) GetAimInput()
    {
        if (AimJoystick is { IsActive: true })
        {
            Vector2 aim = AimJoystick.Output;
            if (aim.LengthSquared() > 0.001f)
            {
                return (aim.Normalized(), aim.Length() >= AimFireThreshold);
            }
            return (Vector2.Zero, false);
        }

        Vector2 padAim = new(
            Input.GetJoyAxis(0, JoyAxis.RightX),
            Input.GetJoyAxis(0, JoyAxis.RightY)
        );
        if (padAim.Length() > 0.2f)
        {
            return (padAim.Normalized(), padAim.Length() >= AimFireThreshold);
        }

        if (UseMouseAimOnDesktop && !OS.HasFeature("mobile"))
        {
            Vector2 toMouse = GetGlobalMousePosition() - GlobalPosition;
            if (toMouse.LengthSquared() > 1f)
            {
                return (toMouse.Normalized(), Input.IsActionPressed("fire"));
            }
        }

        return (Vector2.Zero, false);
    }

    private void UpdateMovement(Vector2 moveInput, float dt)
    {
        Vector2 targetVelocity = moveInput * MoveSpeed;
        float rate = moveInput.LengthSquared() > 0.001f ? Acceleration : Friction;
        Velocity = Velocity.MoveToward(targetVelocity, rate * dt);
        MoveAndSlide();

        if (Velocity.LengthSquared() > 1600f)
        {
            _stepTimer -= dt;
            if (_stepTimer <= 0.0)
            {
                GameManager.Instance?.PlaySfx("footstep", 0.1f);
                _stepTimer = 0.34;
            }
        }
    }

    private void UpdateFacing(Vector2 aimDirection, Vector2 moveInput)
    {
        if (aimDirection.LengthSquared() > 0.001f)
        {
            Rotation = aimDirection.Angle();
        }
        else if (moveInput.LengthSquared() > 0.001f)
        {
            Rotation = moveInput.Angle();
        }
    }

    private void Fire(Vector2 direction)
    {
        if (ProjectileScene is null || direction.LengthSquared() <= 0.001f)
        {
            return;
        }

        if (_weapon is not null && !_weapon.TryConsumeRound())
        {
            return;
        }

        _animator?.PlayAttack();
        GameManager.Instance?.PlaySfx("shoot", 0.07f);
        AddCameraShake(_weapon is { ActivePellets: > 1 } ? 5.5f : 2.5f);

        // Alert nearby enemies to gunshot noise (lowered by suppressor)
        float noiseRadius = _weapon?.ActiveNoiseRadius ?? 520f;
        GetTree().CallGroup("enemies", "HearNoise", GlobalPosition, noiseRadius);

        int pellets = _weapon?.ActivePellets ?? 1;
        float spreadRad = Mathf.DegToRad(_weapon?.ActiveSpreadDegrees ?? 2f);
        float speed = _weapon?.ActiveProjectileSpeed ?? 920f;
        float damage = _weapon?.ActiveDamage ?? 25f;

        for (int i = 0; i < pellets; i++)
        {
            float offset = (float)GD.RandRange(-spreadRad * 0.5f, spreadRad * 0.5f);
            Vector2 shotDir = direction.Normalized().Rotated(offset);

            Projectile projectile = ProjectileScene.Instantiate<Projectile>();
            projectile.GlobalPosition = _muzzle.GlobalPosition;
            projectile.Direction = shotDir;
            projectile.Speed = speed;
            projectile.Damage = damage;
            GetParent().AddChild(projectile);
        }
    }
}
