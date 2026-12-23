using Godot;
using ProjectHelix.Controls;
using ProjectHelix.Core;
using ProjectHelix.Weapons;
using ProjectHelix.World;

namespace ProjectHelix.Player;

/// <summary>
/// Top-down 2D twin-stick player controller with weapon magazine/reloading,
/// touch interaction hooks for loot crates and zone portals, and state persistence.
/// </summary>
public partial class Player : CharacterBody2D
{
    [Signal]
    public delegate void NearbyLootChangedEventHandler(bool available);

    [Signal]
    public delegate void NearbyPortalChangedEventHandler(bool available, string label);

    [ExportGroup("Movement")]
    [Export]
    public float MoveSpeed { get; set; } = 260f;

    [Export]
    public float Acceleration { get; set; } = 1800f;

    [Export]
    public float Friction { get; set; } = 1600f;

    [ExportGroup("Combat")]
    [Export]
    public PackedScene? ProjectileScene { get; set; }

    [Export]
    public float FireRate { get; set; } = 0.16f;

    [Export(PropertyHint.Range, "0.1,1.0,0.05")]
    public float AimFireThreshold { get; set; } = 0.45f;

    [ExportGroup("Controls")]
    [Export]
    public TouchJoystick? MoveJoystick { get; set; }

    [Export]
    public TouchJoystick? AimJoystick { get; set; }

    [Export]
    public bool UseMouseAimOnDesktop { get; set; } = true;

    private Marker2D _muzzle = null!;
    private WeaponComponent? _weapon;
    private double _fireCooldown;
    private LootCrate? _nearbyLootCrate;
    private ZonePortal? _nearbyPortal;

    public override void _Ready()
    {
        _muzzle = GetNode<Marker2D>("Muzzle");
        _weapon = GetNodeOrNull<WeaponComponent>("WeaponComponent");
        GameManager.Instance?.RestorePlayerState(this);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("reload"))
        {
            RequestReload();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (_fireCooldown > 0.0)
        {
            _fireCooldown -= delta;
        }

        Vector2 moveInput = GetMoveInput();
        UpdateMovement(moveInput, dt);

        (Vector2 aimDirection, bool wantsToFire) = GetAimInput();
        UpdateFacing(aimDirection, moveInput);

        if (wantsToFire && _fireCooldown <= 0.0)
        {
            Fire(aimDirection);
            _fireCooldown = FireRate;
        }
    }

    public void RequestReload()
    {
        _weapon?.TryReload();
    }

    public void RequestLoot()
    {
        if (_nearbyLootCrate is not null && IsInstanceValid(_nearbyLootCrate))
        {
            _nearbyLootCrate.TryLoot(this);
        }
    }

    public void RequestPortalTravel()
    {
        if (_nearbyPortal is not null && IsInstanceValid(_nearbyPortal))
        {
            _nearbyPortal.Activate(this);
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

        Projectile projectile = ProjectileScene.Instantiate<Projectile>();
        projectile.GlobalPosition = _muzzle.GlobalPosition;
        projectile.Direction = direction.Normalized();
        GetParent().AddChild(projectile);
    }
}
