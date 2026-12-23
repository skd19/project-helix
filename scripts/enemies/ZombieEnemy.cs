using Godot;
using ProjectHelix.Components;

namespace ProjectHelix.Enemies;

/// <summary>
/// Melee zombie enemy that rushes the player when detected and deals bite damage on cooldown.
/// </summary>
public partial class ZombieEnemy : EnemyBase
{
    protected override void UpdateBehavior(Vector2 directionToTarget, float distance, float dt)
    {
        if (distance > DetectionRange)
        {
            State = EnemyState.Idle;
            Velocity = Velocity.MoveToward(Vector2.Zero, 600f * dt);
            return;
        }

        if (distance <= AttackRange)
        {
            State = EnemyState.Attack;
            Velocity = Vector2.Zero;

            if (CooldownRemaining <= 0.0 && Target is not null)
            {
                HealthComponent? targetHealth = Target.GetNodeOrNull<HealthComponent>("HealthComponent");
                targetHealth?.TakeDamage(AttackDamage);
                CooldownRemaining = AttackCooldown;
            }
            return;
        }

        State = EnemyState.Chase;
        Velocity = directionToTarget * MoveSpeed;
    }
}
