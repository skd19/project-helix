using Godot;

namespace ProjectHelix.Components;

/// <summary>
/// Builds idle and walk SpriteFrames from a horizontal 6-frame sprite sheet
/// (frames 0-1: idle, frames 2-5: walk) and drives the target AnimatedSprite2D.
/// </summary>
public partial class SpriteSheetAnimator : Node
{
    [Export]
    public Texture2D? Sheet { get; set; }

    [Export]
    public int FrameSize { get; set; } = 64;

    [Export]
    public float IdleFps { get; set; } = 3f;

    [Export]
    public float WalkFps { get; set; } = 8f;

    [Export]
    public NodePath AnimatedSpritePath { get; set; } = new("../AnimatedSprite2D");

    private AnimatedSprite2D? _sprite;
    private CharacterBody2D? _body;
    private string _currentAnim = string.Empty;

    public override void _Ready()
    {
        _sprite = GetNodeOrNull<AnimatedSprite2D>(AnimatedSpritePath);
        _body = GetParent() as CharacterBody2D;

        if (_sprite is null || Sheet is null)
        {
            return;
        }

        _sprite.SpriteFrames = BuildFrames(Sheet);
        PlayAnim("idle");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_sprite is null || _body is null)
        {
            return;
        }

        bool moving = _body.Velocity.LengthSquared() > 25f;
        PlayAnim(moving ? "walk" : "idle");
    }

    private void PlayAnim(string animName)
    {
        if (_sprite is null || _currentAnim == animName)
        {
            return;
        }

        _currentAnim = animName;
        _sprite.Play(animName);
    }

    private SpriteFrames BuildFrames(Texture2D sheet)
    {
        SpriteFrames frames = new();
        frames.RemoveAnimation("default");

        frames.AddAnimation("idle");
        frames.SetAnimationLoopMode("idle", SpriteFrames.LoopMode.Linear);
        frames.SetAnimationSpeed("idle", IdleFps);
        for (int i = 0; i < 2; i++)
        {
            frames.AddFrame("idle", CreateAtlas(sheet, i));
        }

        frames.AddAnimation("walk");
        frames.SetAnimationLoopMode("walk", SpriteFrames.LoopMode.Linear);
        frames.SetAnimationSpeed("walk", WalkFps);
        for (int i = 2; i < 6; i++)
        {
            frames.AddFrame("walk", CreateAtlas(sheet, i));
        }

        return frames;
    }

    private AtlasTexture CreateAtlas(Texture2D sheet, int index)
    {
        return new AtlasTexture
        {
            Atlas = sheet,
            Region = new Rect2(index * FrameSize, 0, FrameSize, FrameSize)
        };
    }
}
