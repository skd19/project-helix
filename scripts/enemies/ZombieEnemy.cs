using Godot;
using ProjectHelix.Components;
using ProjectHelix.Core;
using ProjectHelix.UI;

namespace ProjectHelix.Enemies;

/// <summary>
/// Melee zombie enemy that steers around walls toward the player and attacks on cooldown.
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
                Animator?.PlayAttack();
                HealthComponent? targetHealth = Target.GetNodeOrNull<HealthComponent>("HealthComponent");
                if (targetHealth is not null && !targetHealth.IsDead)
                {
                    targetHealth.TakeDamage(AttackDamage);
                    GameManager.Instance?.PlaySfx("hit", 0.08f);
                    DamageNumber.Spawn(GetParent(), Target.GlobalPosition, AttackDamage, new Color(1f, 0.35f, 0.32f, 1f));
                }
                CooldownRemaining = AttackCooldown;
            }
            return;
        }

        State = EnemyState.Chase;
        Vector2 steered = SteerAroundWalls(directionToTarget);
        Velocity = steered * MoveSpeed;
    }
}
