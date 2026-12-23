using Godot;

namespace ProjectHelix.Components;

/// <summary>
/// Reusable health and delayed passive regeneration component.
/// Attach as a child node to the player, zombies, humans, or destructible props.
/// </summary>
public partial class HealthComponent : Node
{
    [Signal]
    public delegate void HealthChangedEventHandler(float current, float max);

    [Signal]
    public delegate void DamagedEventHandler(float amount);

    [Signal]
    public delegate void HealedEventHandler(float amount);

    [Signal]
    public delegate void DiedEventHandler();

    [Export]
    public float MaxHealth { get; set; } = 100f;

    [Export]
    public bool RegenEnabled { get; set; } = false;

    [Export]
    public float RegenDelay { get; set; } = 4.0f;

    [Export]
    public float RegenRate { get; set; } = 5.0f;

    [Export]
    public float InvulnerabilityDuration { get; set; } = 0.0f;

    [Export(PropertyHint.Range, "0.0,0.75,0.05")]
    public float DamageReduction { get; set; } = 0.0f;

    public float CurrentHealth { get; private set; }
    public bool IsDead => CurrentHealth <= 0f;
    public bool IsInvulnerable => _invulnTimer > 0.0;

    private double _timeSinceLastDamage;
    private double _invulnTimer;

    public override void _Ready()
    {
        CurrentHealth = MaxHealth;
        _timeSinceLastDamage = RegenDelay;
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
    }

    public override void _Process(double delta)
    {
        if (_invulnTimer > 0.0)
        {
            _invulnTimer -= delta;
        }

        if (IsDead || !RegenEnabled || CurrentHealth >= MaxHealth)
        {
            return;
        }

        _timeSinceLastDamage += delta;
        if (_timeSinceLastDamage >= RegenDelay)
        {
            Heal(RegenRate * (float)delta);
        }
    }

    public void GrantInvulnerability(double duration)
    {
        if (duration > _invulnTimer)
        {
            _invulnTimer = duration;
        }
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f || _invulnTimer > 0.0)
        {
            return;
        }

        float mitigated = amount * (1f - Mathf.Clamp(DamageReduction, 0f, 0.75f));
        CurrentHealth = Mathf.Max(0f, CurrentHealth - mitigated);
        _timeSinceLastDamage = 0.0;
        if (InvulnerabilityDuration > 0f)
        {
            _invulnTimer = InvulnerabilityDuration;
        }

        EmitSignal(SignalName.Damaged, mitigated);
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);

        if (CurrentHealth <= 0f)
        {
            EmitSignal(SignalName.Died);
        }
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f || CurrentHealth >= MaxHealth)
        {
            return;
        }

        float previous = CurrentHealth;
        CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
        float actualHealed = CurrentHealth - previous;

        if (actualHealed > 0f)
        {
            EmitSignal(SignalName.Healed, actualHealed);
            EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        }
    }

    public void ResetHealth()
    {
        CurrentHealth = MaxHealth;
        _timeSinceLastDamage = RegenDelay;
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
    }

    public void RestoreHealth(float value)
    {
        CurrentHealth = Mathf.Clamp(value, 1f, MaxHealth);
        _timeSinceLastDamage = RegenDelay;
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
    }
}
