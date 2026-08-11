using Godot;
using FosterFight.Utilities;

namespace FosterFight.CharacterSystem
{
    /// <summary>
    /// Tracks a single fighter's hit points. Knows nothing about combat,
    /// animation, or input — it only reacts to ApplyDamage() calls and
    /// reports state changes via signals so other systems (UI, animation,
    /// round manager) can react without a hard dependency on this class.
    /// </summary>
    public partial class CharacterHealth : Node
    {
        [Signal] public delegate void HealthChangedEventHandler(float current, float max);
        [Signal] public delegate void KnockedOutEventHandler();

        public float MaxHealth { get; private set; } = 1000f;
        public float CurrentHealth { get; private set; } = 1000f;
        public bool IsKnockedOut => CurrentHealth <= 0f;

        public void Initialize(float maxHealth)
        {
            MaxHealth = maxHealth;
            CurrentHealth = maxHealth;
            EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        }

        /// <summary>Applies incoming damage; emits KnockedOut exactly once when HP crosses zero.</summary>
        public void ApplyDamage(float amount)
        {
            if (IsKnockedOut || amount <= 0f)
            {
                return;
            }

            CurrentHealth = (CurrentHealth - amount).ClampPositive(MaxHealth);
            EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);

            if (IsKnockedOut)
            {
                EmitSignal(SignalName.KnockedOut);
            }
        }

        public void ResetForNewRound()
        {
            CurrentHealth = MaxHealth;
            EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
        }
    }
}
