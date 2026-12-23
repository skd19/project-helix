using Godot;
using ProjectHelix.Components;
using ProjectHelix.Core;
using ProjectHelix.UI;

namespace ProjectHelix.Enemies;

/// <summary>
/// Melee infected / horde AI:
/// - Patrols lazily around spawn point
/// - Responds to sight cones, footsteps, gunshots, and allied zombie screeches
/// - Uses swarm separation and a telegraphed lunge attack when close
/// </summary>
public partial class ZombieEnemy : EnemyBase
{
    protected override void UpdateMovement(float dt)
    {
        // Active lunge burst
        if (Blackboard.LungeTimer > 0f)
        {
            Blackboard.LungeTimer -= dt;
            Velocity = Blackboard.LungeDirection * EffectiveProfile.LungeSpeed;
            TryDealMeleeDamage();
            return;
        }

        if (!Blackboard.CanSeeTarget)
        {
            if (Blackboard.LastKnownPosition.HasValue)
            {
                UpdateInvestigate(dt);
            }
            else
            {
                UpdatePatrol(dt);
            }
            return;
        }

        Vector2 targetPos = Blackboard.Target!.GlobalPosition;
        float distance = GlobalPosition.DistanceTo(targetPos);
        Vector2 dirToTarget = (targetPos - GlobalPosition).Normalized();
        FacePoint(targetPos, dt, 10f);

        if (distance <= EffectiveProfile.AttackRange)
        {
            State = EnemyState.Attack;
            Velocity = Vector2.Zero;
            TryDealMeleeDamage();
            return;
        }

        // Telegraphed short lunge when within 2.1x attack range
        if (distance <= EffectiveProfile.AttackRange * 2.1f && CooldownRemaining <= 0.0)
        {
            State = EnemyState.Attack;
            Blackboard.LungeDirection = dirToTarget;
            Blackboard.LungeTimer = EffectiveProfile.LungeDuration;
            Animator?.PlayAttack();
            return;
        }

        State = EnemyState.Chase;
        Animator?.SetRunning(EffectiveProfile.MoveSpeed >= 150f);
        Vector2 steered = SteerAroundWalls(dirToTarget);
        Velocity = steered * EffectiveProfile.MoveSpeed;
    }

    private void TryDealMeleeDamage()
    {
        if (CooldownRemaining > 0.0 || Blackboard.Target is null || !IsInstanceValid(Blackboard.Target))
        {
            return;
        }

        if (GlobalPosition.DistanceTo(Blackboard.Target.GlobalPosition) > EffectiveProfile.AttackRange + 14f)
        {
            return;
        }

        Animator?.PlayAttack();
        HealthComponent? targetHealth = Blackboard.Target.GetNodeOrNull<HealthComponent>("HealthComponent");
        if (targetHealth is not null && !targetHealth.IsDead)
        {
            targetHealth.TakeDamage(EffectiveProfile.AttackDamage);
            GameManager.Instance?.PlaySfx("hit", 0.08f);
            DamageNumber.Spawn(GetParent(), Blackboard.Target.GlobalPosition, EffectiveProfile.AttackDamage, new Color(1f, 0.35f, 0.32f, 1f));
        }

        CooldownRemaining = EffectiveProfile.AttackCooldown;
    }
}
