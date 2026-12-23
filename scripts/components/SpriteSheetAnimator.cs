using Godot;

namespace ProjectHelix.Components;

/// <summary>
/// Full animation state controller driven by an 18-frame 64x64 horizontal sprite sheet
/// (backward-compatible with shorter 6/9-frame sheets):
/// 0-1: idle | 2-5: walk | 6-7: attack | 8: death | 9-10: run | 11-12: hit | 13-14: cover | 15-16: reload | 17: interact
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
    public float RunFps { get; set; } = 12f;

    [Export]
    public float AttackFps { get; set; } = 12f;

    [Export]
    public float HitFps { get; set; } = 10f;

    [Export]
    public float CoverFps { get; set; } = 3f;

    [Export]
    public float ReloadFps { get; set; } = 5f;

    [Export]
    public float RunSpeedThreshold { get; set; } = 155f;

    [Export]
    public NodePath AnimatedSpritePath { get; set; } = new("../AnimatedSprite2D");

    public string CurrentAnimation => _currentAnim;

    private AnimatedSprite2D? _sprite;
    private CharacterBody2D? _body;
    private SpriteFrames? _frames;
    private string _currentAnim = string.Empty;
    private double _actionLockTimer;
    private bool _isDead;
    private bool _inCover;
    private bool _isReloading;
    private bool _forceRun;

    public override void _Ready()
    {
        _sprite = GetNodeOrNull<AnimatedSprite2D>(AnimatedSpritePath);
        _body = GetParent() as CharacterBody2D;

        if (_sprite is null || Sheet is null)
        {
            return;
        }

        _frames = BuildFrames(Sheet);
        _sprite.SpriteFrames = _frames;
        PlayAnim("idle");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_sprite is null || _body is null || _isDead)
        {
            return;
        }

        if (_actionLockTimer > 0.0)
        {
            _actionLockTimer -= delta;
            return;
        }

        if (_isReloading && HasAnim("reload"))
        {
            PlayAnim("reload");
            return;
        }

        if (_inCover && HasAnim("cover"))
        {
            PlayAnim("cover");
            return;
        }

        float speedSq = _body.Velocity.LengthSquared();
        if (speedSq <= 25f)
        {
            PlayAnim("idle");
        }
        else if ((_forceRun || speedSq >= RunSpeedThreshold * RunSpeedThreshold) && HasAnim("run"))
        {
            PlayAnim("run");
        }
        else
        {
            PlayAnim("walk");
        }
    }

    public void SetCover(bool inCover) => _inCover = inCover;
    public void SetReloading(bool reloading) => _isReloading = reloading;
    public void SetRunning(bool running) => _forceRun = running;

    public void PlayAttack(double lockSeconds = 0.18)
    {
        PlayOneShot("attack", lockSeconds);
    }

    public void PlayHit(double lockSeconds = 0.16)
    {
        PlayOneShot("hit", lockSeconds);
    }

    public void PlayInteract(double lockSeconds = 0.25)
    {
        PlayOneShot("interact", lockSeconds);
    }

    public void PlayDeath()
    {
        if (_sprite is null)
        {
            return;
        }

        _isDead = true;
        _inCover = false;
        _isReloading = false;
        _forceRun = false;
        if (HasAnim("death"))
        {
            _currentAnim = "death";
            _sprite.Play("death");
        }
    }

    private void PlayOneShot(string animName, double lockSeconds)
    {
        if (_sprite is null || _isDead || !HasAnim(animName))
        {
            return;
        }

        _actionLockTimer = lockSeconds;
        _currentAnim = animName;
        _sprite.Play(animName);
    }

    private void PlayAnim(string animName)
    {
        if (_sprite is null || _currentAnim == animName || !HasAnim(animName))
        {
            return;
        }

        _currentAnim = animName;
        _sprite.Play(animName);
    }

    private bool HasAnim(string name) => _frames is not null && _frames.HasAnimation(name);

    private SpriteFrames BuildFrames(Texture2D sheet)
    {
        int totalFrames = sheet.GetWidth() / FrameSize;
        SpriteFrames frames = new();
        frames.RemoveAnimation("default");

        AddAnim(frames, sheet, "idle", 0, Mathf.Min(2, totalFrames), IdleFps, SpriteFrames.LoopMode.Linear);
        AddAnim(frames, sheet, "walk", 2, Mathf.Min(6, totalFrames), WalkFps, SpriteFrames.LoopMode.Linear);

        if (totalFrames >= 8)
            AddAnim(frames, sheet, "attack", 6, 8, AttackFps, SpriteFrames.LoopMode.None);
        if (totalFrames >= 9)
            AddAnim(frames, sheet, "death", 8, 9, 1f, SpriteFrames.LoopMode.None);
        if (totalFrames >= 11)
            AddAnim(frames, sheet, "run", 9, 11, RunFps, SpriteFrames.LoopMode.Linear);
        if (totalFrames >= 13)
            AddAnim(frames, sheet, "hit", 11, 13, HitFps, SpriteFrames.LoopMode.None);
        if (totalFrames >= 15)
            AddAnim(frames, sheet, "cover", 13, 15, CoverFps, SpriteFrames.LoopMode.Linear);
        if (totalFrames >= 17)
            AddAnim(frames, sheet, "reload", 15, 17, ReloadFps, SpriteFrames.LoopMode.Linear);
        if (totalFrames >= 18)
            AddAnim(frames, sheet, "interact", 17, 18, 4f, SpriteFrames.LoopMode.None);

        return frames;
    }

    private void AddAnim(
        SpriteFrames frames,
        Texture2D sheet,
        string name,
        int startFrame,
        int endFrameExclusive,
        float fps,
        SpriteFrames.LoopMode loopMode)
    {
        frames.AddAnimation(name);
        frames.SetAnimationLoopMode(name, loopMode);
        frames.SetAnimationSpeed(name, fps);
        for (int i = startFrame; i < endFrameExclusive; i++)
        {
            frames.AddFrame(name, CreateAtlas(sheet, i));
        }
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
