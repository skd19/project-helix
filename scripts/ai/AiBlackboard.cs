using Godot;

namespace ProjectHelix.AI;

/// <summary>
/// Shared tactical state bag (blackboard) for an NPC brain and its sensors.
/// Keeping state decoupled from movement/rendering makes AI behaviors easy to reuse.
/// </summary>
public sealed class AiBlackboard
{
    public Node2D? Target { get; set; }
    public Vector2? LastKnownPosition { get; set; }
    public bool CanSeeTarget { get; set; }
    public float TimeSinceSeen { get; set; } = 999f;
    public float ExposureTime { get; set; }

    public Vector2? CoverPosition { get; set; }
    public bool AtCover { get; set; }
    public bool IsPeeking { get; set; }
    public float PeekTimer { get; set; }

    public float Suppression { get; set; }
    public int AmmoInMag { get; set; }
    public bool IsReloading { get; set; }
    public float ReloadTimer { get; set; }
    public int BurstShotsRemaining { get; set; }
    public float BurstPauseTimer { get; set; }

    public Vector2 FlankDirection { get; set; } = Vector2.Right;
    public float FlankTimer { get; set; }
    public float LungeTimer { get; set; }
    public Vector2 LungeDirection { get; set; } = Vector2.Right;

    public float AlertCooldown { get; set; }
    public bool HasAlertedAllies { get; set; }

    public void RecordSighting(Node2D target)
    {
        Target = target;
        LastKnownPosition = target.GlobalPosition;
        CanSeeTarget = true;
        TimeSinceSeen = 0f;
    }

    public void RecordSound(Vector2 position)
    {
        LastKnownPosition = position;
        TimeSinceSeen = Mathf.Min(TimeSinceSeen, 1.5f);
    }

    public void AddSuppression(float amount)
    {
        Suppression = Mathf.Clamp(Suppression + amount, 0f, 1.5f);
    }

    public void ClearMemory()
    {
        LastKnownPosition = null;
        CanSeeTarget = false;
        ExposureTime = 0f;
        HasAlertedAllies = false;
    }
}
