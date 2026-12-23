using Godot;

namespace ProjectHelix.UI;

/// <summary>
/// Floating damage number popup that rises and fades out over 0.65s.
/// </summary>
public partial class DamageNumber : Label
{
    private float _elapsed;
    private const float Duration = 0.65f;

    public static void Spawn(Node parent, Vector2 globalPosition, float amount, Color color)
    {
        DamageNumber label = new()
        {
            Text = Mathf.CeilToInt(amount).ToString(),
            GlobalPosition = globalPosition + new Vector2((float)GD.RandRange(-10, 10), -26f),
            Modulate = color,
            ZIndex = 50
        };
        label.AddThemeFontSizeOverride("font_size", 16);
        parent.AddChild(label);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _elapsed += dt;
        GlobalPosition += new Vector2(0f, -42f * dt);

        Color c = Modulate;
        c.A = Mathf.Clamp(1f - (_elapsed / Duration), 0f, 1f);
        Modulate = c;

        if (_elapsed >= Duration)
        {
            QueueFree();
        }
    }
}
