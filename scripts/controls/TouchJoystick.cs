using Godot;

namespace ProjectHelix.Controls;

/// <summary>
/// Multi-touch-safe on-screen joystick for mobile twin-stick controls.
/// Tracks its own touch index and uses canvas-inverse transforms so it works
/// accurately across all Android resolutions, aspect ratios, and joystick scales.
/// </summary>
public partial class TouchJoystick : Control
{
    [Export]
    public float BaseRadius { get; set; } = 72f;

    [Export]
    public float KnobRadius { get; set; } = 32f;

    [Export(PropertyHint.Range, "0.0,0.5,0.01")]
    public float Deadzone { get; set; } = 0.15f;

    [Export]
    public Color BaseColor { get; set; } = new(1f, 1f, 1f, 0.18f);

    [Export]
    public Color BaseOutlineColor { get; set; } = new(1f, 1f, 1f, 0.45f);

    [Export]
    public Color KnobColor { get; set; } = new(0.95f, 0.95f, 0.95f, 0.65f);

    [Export]
    public Color KnobActiveColor { get; set; } = new(0.95f, 0.65f, 0.25f, 0.85f);

    /// <summary>Normalized direction vector (length 0..1) after deadzone filtering.</summary>
    public Vector2 Output { get; private set; } = Vector2.Zero;

    /// <summary>True while a finger/pointer is actively dragging this joystick.</summary>
    public bool IsActive => _touchIndex != -1;

    private int _touchIndex = -1;
    private Vector2 _knobOffset = Vector2.Zero;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(BaseRadius * 2f, BaseRadius * 2f);
        PivotOffset = Size * 0.5f;
        MouseFilter = MouseFilterEnum.Stop;
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventScreenTouch touch)
        {
            HandleTouch(touch);
        }
        else if (@event is InputEventScreenDrag drag && drag.Index == _touchIndex)
        {
            UpdateKnob(drag.Position);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Draw()
    {
        Vector2 center = Size * 0.5f;
        DrawCircle(center, BaseRadius, BaseColor);
        DrawArc(center, BaseRadius, 0f, Mathf.Tau, 48, BaseOutlineColor, 2.5f, true);
        DrawCircle(center + _knobOffset, KnobRadius, IsActive ? KnobActiveColor : KnobColor);
    }

    private Vector2 ToLocalCanvasPos(Vector2 screenPosition)
    {
        return GetGlobalTransformWithCanvas().AffineInverse() * screenPosition;
    }

    private void HandleTouch(InputEventScreenTouch touch)
    {
        if (touch.Pressed)
        {
            if (_touchIndex != -1)
            {
                return;
            }

            Vector2 localPos = ToLocalCanvasPos(touch.Position);
            Vector2 center = Size * 0.5f;
            if (localPos.DistanceTo(center) <= BaseRadius * 1.45f)
            {
                _touchIndex = touch.Index;
                UpdateKnob(touch.Position);
                GetViewport().SetInputAsHandled();
            }
        }
        else if (touch.Index == _touchIndex)
        {
            Reset();
            GetViewport().SetInputAsHandled();
        }
    }

    private void UpdateKnob(Vector2 screenPosition)
    {
        Vector2 localPos = ToLocalCanvasPos(screenPosition);
        Vector2 center = Size * 0.5f;
        Vector2 delta = localPos - center;
        float distance = delta.Length();

        if (distance > BaseRadius)
        {
            delta = delta / distance * BaseRadius;
            distance = BaseRadius;
        }

        _knobOffset = delta;

        float normalizedLength = distance / BaseRadius;
        if (normalizedLength <= Deadzone)
        {
            Output = Vector2.Zero;
        }
        else
        {
            float scaled = (normalizedLength - Deadzone) / (1f - Deadzone);
            Output = delta.Normalized() * scaled;
        }

        QueueRedraw();
    }

    private void Reset()
    {
        _touchIndex = -1;
        _knobOffset = Vector2.Zero;
        Output = Vector2.Zero;
        QueueRedraw();
    }
}
