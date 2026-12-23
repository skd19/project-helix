using Godot;
using ProjectHelix.Controls;
using ProjectHelix.Weapons;

namespace ProjectHelix.Player;

/// <summary>
/// Top-down 2D twin-stick player controller.
/// Reads from on-screen VirtualJoysticks on Android, with WASD/mouse and gamepad fallbacks for desktop testing.
/// </summary>
public partial class Player : CharacterBody2D
{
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
    private double _fireCooldown;

    public override void _Ready()
    {
        _muzzle = GetNode<Marker2D>("Muzzle");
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

        // Gamepad left stick fallback
        Vector2 pad = new(
            Input.GetJoyAxis(0, JoyAxis.LeftX),
            Input.GetJoyAxis(0, JoyAxis.LeftY)
        );
        return pad.Length() > 0.2f ? pad.LimitLength(1f) : Vector2.Zero;
    }

    private (Vector2 Direction, bool WantsToFire) GetAimInput()
    {
        // Priority 1: On-screen right virtual joystick (Android touch)
        if (AimJoystick is { IsActive: true })
        {
            Vector2 aim = AimJoystick.Output;
            if (aim.LengthSquared() > 0.001f)
            {
                return (aim.Normalized(), aim.Length() >= AimFireThreshold);
            }
            return (Vector2.Zero, false);
        }

        // Priority 2: Gamepad right stick
        Vector2 padAim = new(
            Input.GetJoyAxis(0, JoyAxis.RightX),
            Input.GetJoyAxis(0, JoyAxis.RightY)
        );
        if (padAim.Length() > 0.2f)
        {
            return (padAim.Normalized(), padAim.Length() >= AimFireThreshold);
        }

        // Priority 3: Desktop mouse aim + left click fire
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

        Projectile projectile = ProjectileScene.Instantiate<Projectile>();
        projectile.GlobalPosition = _muzzle.GlobalPosition;
        projectile.Direction = direction.Normalized();
        GetParent().AddChild(projectile);
    }
}
