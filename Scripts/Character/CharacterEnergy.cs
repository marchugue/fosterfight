using Godot;
using FosterFight.Utilities;

namespace FosterFight.CharacterSystem
{
    /// <summary>
    /// Tracks the special-attack energy meter. Gains energy on landing or
    /// taking hits, spends it on special attacks. Single responsibility:
    /// this class never decides whether a special attack is allowed to
    /// start, it only answers "do we have enough energy" when asked.
    /// </summary>
    public partial class CharacterEnergy : Node
    {
        [Signal] public delegate void EnergyChangedEventHandler(float current, float max);

        public float MaxEnergy { get; private set; } = Constants.Combat.MaxEnergy;
        public float CurrentEnergy { get; private set; } = 0f;

        public void Initialize(float maxEnergy = Constants.Combat.MaxEnergy)
        {
            MaxEnergy = maxEnergy;
            CurrentEnergy = 0f;
            EmitSignal(SignalName.EnergyChanged, CurrentEnergy, MaxEnergy);
        }

        public void AddEnergy(float amount)
        {
            if (amount <= 0f) return;
            CurrentEnergy = (CurrentEnergy + amount).ClampPositive(MaxEnergy);
            EmitSignal(SignalName.EnergyChanged, CurrentEnergy, MaxEnergy);
        }

        public bool HasEnough(float cost) => CurrentEnergy >= cost;

        /// <summary>Attempts to spend energy; returns false without side effects if insufficient.</summary>
        public bool TrySpend(float cost)
        {
            if (!HasEnough(cost))
            {
                return false;
            }

            CurrentEnergy = (CurrentEnergy - cost).ClampPositive(MaxEnergy);
            EmitSignal(SignalName.EnergyChanged, CurrentEnergy, MaxEnergy);
            return true;
        }

        public void ResetForNewRound()
        {
            CurrentEnergy = 0f;
            EmitSignal(SignalName.EnergyChanged, CurrentEnergy, MaxEnergy);
        }
    }
}
