using Godot;

namespace ProjectHelix.Components;

/// <summary>
/// Builds idle, walk, attack, and death SpriteFrames from a 9-frame horizontal sprite sheet
/// (0-1: idle, 2-5: walk, 6-7: attack, 8: death) and drives the target AnimatedSprite2D.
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
    public float AttackFps { get; set; } = 12f;

    [Export]
    public NodePath AnimatedSpritePath { get; set; } = new("../AnimatedSprite2D");

    private AnimatedSprite2D? _sprite;
    private CharacterBody2D? _body;
    private string _currentAnim = string.Empty;
    private double _attackLockTimer;
    private bool _isDead;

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
        if (_sprite is null || _body is null || _isDead)
        {
            return;
        }

        if (_attackLockTimer > 0.0)
        {
            _attackLockTimer -= delta;
            return;
        }

        bool moving = _body.Velocity.LengthSquared() > 25f;
        PlayAnim(moving ? "walk" : "idle");
    }

    public void PlayAttack()
    {
        if (_sprite is null || _isDead)
        {
            return;
        }

        _attackLockTimer = 0.18;
        _currentAnim = "attack";
        _sprite.Play("attack");
    }

    public void PlayDeath()
    {
        if (_sprite is null)
        {
            return;
        }

        _isDead = true;
        _currentAnim = "death";
        _sprite.Play("death");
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
        int totalFrames = sheet.GetWidth() / FrameSize;
        SpriteFrames frames = new();
        frames.RemoveAnimation("default");

        frames.AddAnimation("idle");
        frames.SetAnimationLoopMode("idle", SpriteFrames.LoopMode.Linear);
        frames.SetAnimationSpeed("idle", IdleFps);
        for (int i = 0; i < Mathf.Min(2, totalFrames); i++)
        {
            frames.AddFrame("idle", CreateAtlas(sheet, i));
        }

        frames.AddAnimation("walk");
        frames.SetAnimationLoopMode("walk", SpriteFrames.LoopMode.Linear);
        frames.SetAnimationSpeed("walk", WalkFps);
        for (int i = 2; i < Mathf.Min(6, totalFrames); i++)
        {
            frames.AddFrame("walk", CreateAtlas(sheet, i));
        }

        if (totalFrames >= 8)
        {
            frames.AddAnimation("attack");
            frames.SetAnimationLoopMode("attack", SpriteFrames.LoopMode.None);
            frames.SetAnimationSpeed("attack", AttackFps);
            frames.AddFrame("attack", CreateAtlas(sheet, 6));
            frames.AddFrame("attack", CreateAtlas(sheet, 7));
        }

        if (totalFrames >= 9)
        {
            frames.AddAnimation("death");
            frames.SetAnimationLoopMode("death", SpriteFrames.LoopMode.None);
            frames.SetAnimationSpeed("death", 1f);
            frames.AddFrame("death", CreateAtlas(sheet, 8));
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
