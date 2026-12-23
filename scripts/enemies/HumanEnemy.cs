using Godot;
using ProjectHelix.AI;
using ProjectHelix.Weapons;

namespace ProjectHelix.Enemies;

/// <summary>
/// Tactical human AI inspired by Escape from Tarkov (SAIN) and Zero Sievert:
/// - Vision cones, reaction delay, Last Known Position memory, and ally callouts
/// - Evaluates and sprints to real LOS-blocking cover when suppressed, low HP, or reloading
/// - Peeks laterally from cover to fire controlled bursts with realistic spread
/// - Reloads behind cover and flanks aggressive targets that break line of sight
/// </summary>
public partial class HumanEnemy : EnemyBase
{
    [ExportGroup("Ranged Combat")]
    [Export]
    public PackedScene? ProjectileScene { get; set; }

    private Marker2D _muzzle = null!;

    public override void _Ready()
    {
        base._Ready();
        _muzzle = GetNode<Marker2D>("BodyVisual/Muzzle");
    }

    protected override void OnThinkTick(float thinkDt)
    {
        if (Blackboard.IsReloading)
        {
            Blackboard.ReloadTimer -= thinkDt;
            if (Blackboard.ReloadTimer <= 0f)
            {
                Blackboard.IsReloading = false;
                Blackboard.AmmoInMag = EffectiveProfile.MagazineSize;
                Blackboard.BurstShotsRemaining = EffectiveProfile.BurstCount;
            }
        }

        if (Blackboard.BurstPauseTimer > 0f)
        {
            Blackboard.BurstPauseTimer -= thinkDt;
            if (Blackboard.BurstPauseTimer <= 0f)
            {
                Blackboard.BurstShotsRemaining = EffectiveProfile.BurstCount;
            }
        }

        if (Blackboard.Target is null || !IsInstanceValid(Blackboard.Target))
        {
            return;
        }

        Vector2 threatPos = Blackboard.LastKnownPosition ?? Blackboard.Target.GlobalPosition;
        float healthRatio = Health.MaxHealth > 0f ? Health.CurrentHealth / Health.MaxHealth : 1f;
        bool lowHealth = healthRatio <= EffectiveProfile.RetreatHealthRatio;
        bool suppressed = Blackboard.Suppression >= EffectiveProfile.SuppressionThreshold;
        bool needsCover = EffectiveProfile.UsesCover && (Blackboard.IsReloading || lowHealth || suppressed || EffectiveProfile.Personality == AiPersonality.Defensive);

        if (needsCover && (!Blackboard.CoverPosition.HasValue || Blackboard.AtCover == false))
        {
            Blackboard.CoverPosition = AiCoverFinder.FindBestCover(
                GetTree(),
                GetWorld2D().DirectSpaceState,
                GlobalPosition,
                threatPos,
                EffectiveProfile.CoverSearchRadius
            );
        }

        // Toggle peek timer while holding cover
        if (Blackboard.AtCover && !Blackboard.IsReloading)
        {
            Blackboard.PeekTimer -= thinkDt;
            if (Blackboard.PeekTimer <= 0f)
            {
                Blackboard.IsPeeking = !Blackboard.IsPeeking;
                Blackboard.PeekTimer = Blackboard.IsPeeking
                    ? (float)GD.RandRange(0.9, 1.5)
                    : (float)GD.RandRange(0.7, 1.3);
            }
        }
    }

    protected override void UpdateMovement(float dt)
    {
        if (Blackboard.IsReloading)
        {
            if (Blackboard.CoverPosition.HasValue)
            {
                State = EnemyState.ReloadInCover;
                MoveTowardPoint(Blackboard.CoverPosition.Value, EffectiveProfile.MoveSpeed * 1.05f, dt);
                Blackboard.AtCover = GlobalPosition.DistanceTo(Blackboard.CoverPosition.Value) <= 22f;
            }
            else
            {
                State = EnemyState.ReloadInCover;
                if (Blackboard.LastKnownPosition.HasValue)
                {
                    Vector2 away = (GlobalPosition - Blackboard.LastKnownPosition.Value).Normalized();
                    Velocity = SteerAroundWalls(away) * (EffectiveProfile.MoveSpeed * 0.7f);
                }
            }
            return;
        }

        if (!Blackboard.CanSeeTarget)
        {
            if (Blackboard.LastKnownPosition.HasValue)
            {
                // Aggressive raiders flank around Last Known Position
                if (EffectiveProfile.Personality == AiPersonality.Aggressive && Blackboard.TimeSinceSeen < 4f)
                {
                    State = EnemyState.Flank;
                    Vector2 toLkp = (Blackboard.LastKnownPosition.Value - GlobalPosition).Normalized();
                    Vector2 flankDir = toLkp.Rotated(Blackboard.FlankDirection.X > 0 ? 0.55f : -0.55f);
                    FacePoint(Blackboard.LastKnownPosition.Value, dt, 10f);
                    Velocity = SteerAroundWalls(flankDir) * (EffectiveProfile.MoveSpeed * 0.95f);
                    return;
                }
                UpdateInvestigate(dt);
            }
            else
            {
                Blackboard.CoverPosition = null;
                Blackboard.AtCover = false;
                UpdatePatrol(dt);
            }
            return;
        }

        Vector2 targetPos = Blackboard.Target!.GlobalPosition;
        float distance = GlobalPosition.DistanceTo(targetPos);
        float healthRatio = Health.MaxHealth > 0f ? Health.CurrentHealth / Health.MaxHealth : 1f;
        bool lowHealth = healthRatio <= EffectiveProfile.RetreatHealthRatio;

        // Tactical cover movement & peeking
        if (EffectiveProfile.UsesCover && Blackboard.CoverPosition.HasValue && (lowHealth || Blackboard.Suppression >= EffectiveProfile.SuppressionThreshold || EffectiveProfile.Personality == AiPersonality.Defensive))
        {
            Vector2 coverPos = Blackboard.CoverPosition.Value;
            float distToCover = GlobalPosition.DistanceTo(coverPos);

            if (!Blackboard.AtCover && distToCover > 22f)
            {
                State = lowHealth ? EnemyState.Retreat : EnemyState.SeekCover;
                MoveTowardPoint(coverPos, EffectiveProfile.MoveSpeed * 1.12f, dt);
                return;
            }

            Blackboard.AtCover = true;
            if (Blackboard.IsPeeking)
            {
                State = EnemyState.PeekAndFire;
                Vector2 peekPos = AiCoverFinder.ComputePeekPosition(
                    GetWorld2D().DirectSpaceState,
                    coverPos,
                    targetPos,
                    Blackboard.FlankDirection.X >= 0f ? 1f : -1f
                );
                MoveTowardPoint(peekPos, EffectiveProfile.MoveSpeed * 0.85f, dt);
                FacePoint(targetPos, dt, 12f);
                TryFireBurst(targetPos);
            }
            else
            {
                State = EnemyState.SeekCover;
                MoveTowardPoint(coverPos, EffectiveProfile.MoveSpeed * 0.7f, dt);
                FacePoint(targetPos, dt, 8f);
            }
            return;
        }

        // Open-field tactical spacing & strafing
        FacePoint(targetPos, dt, 12f);
        Vector2 toTarget = (targetPos - GlobalPosition).Normalized();

        if (distance > EffectiveProfile.PreferredRange)
        {
            State = EnemyState.Chase;
            Velocity = SteerAroundWalls(toTarget) * EffectiveProfile.MoveSpeed;
        }
        else if (distance < EffectiveProfile.RetreatRange)
        {
            State = EnemyState.Retreat;
            Velocity = SteerAroundWalls(-toTarget) * (EffectiveProfile.MoveSpeed * 0.8f);
        }
        else
        {
            State = EnemyState.Attack;
            Vector2 strafe = new Vector2(-toTarget.Y, toTarget.X) * (Blackboard.FlankDirection.X >= 0f ? 1f : -1f);
            Velocity = SteerAroundWalls(strafe) * (EffectiveProfile.MoveSpeed * 0.45f);
        }

        if (distance <= EffectiveProfile.AttackRange)
        {
            TryFireBurst(targetPos);
        }
    }

    private void TryFireBurst(Vector2 targetPos)
    {
        // Realistic reaction delay on first sighting
        if (Blackboard.ExposureTime < EffectiveProfile.ReactionTime)
        {
            return;
        }

        if (CooldownRemaining > 0.0 || Blackboard.BurstPauseTimer > 0f || ProjectileScene is null)
        {
            return;
        }

        if (Blackboard.AmmoInMag <= 0)
        {
            StartReload();
            return;
        }

        // Double-check LOS so raiders never shoot blindly into walls
        if (!AiPerception.HasLineOfSight(GetWorld2D().DirectSpaceState, _muzzle.GlobalPosition, targetPos))
        {
            return;
        }

        float suppressionPenalty = Blackboard.Suppression * 8f;
        float spreadRad = Mathf.DegToRad(EffectiveProfile.AimSpreadDegrees + suppressionPenalty);
        float angleOffset = (float)GD.RandRange(-spreadRad * 0.5f, spreadRad * 0.5f);
        Vector2 dir = (targetPos - _muzzle.GlobalPosition).Normalized().Rotated(angleOffset);

        Animator?.PlayAttack();
        Projectile projectile = ProjectileScene.Instantiate<Projectile>();
        projectile.GlobalPosition = _muzzle.GlobalPosition;
        projectile.Direction = dir;
        projectile.Speed = EffectiveProfile.ProjectileSpeed;
        projectile.Damage = EffectiveProfile.AttackDamage;
        projectile.CollisionLayer = 16; // Layer 5: Enemy projectile
        projectile.CollisionMask = 3;   // Layers 1 + 2: Walls + Player
        GetParent().AddChild(projectile);

        Blackboard.AmmoInMag -= 1;
        Blackboard.BurstShotsRemaining -= 1;
        CooldownRemaining = EffectiveProfile.AttackCooldown;

        if (Blackboard.AmmoInMag <= 0)
        {
            StartReload();
        }
        else if (Blackboard.BurstShotsRemaining <= 0)
        {
            Blackboard.BurstPauseTimer = EffectiveProfile.BurstCooldown;
        }
    }

    private void StartReload()
    {
        Blackboard.IsReloading = true;
        Blackboard.ReloadTimer = EffectiveProfile.ReloadDuration;
        Blackboard.AtCover = false;
    }
}
