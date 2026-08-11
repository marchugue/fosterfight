using Godot;
using FosterFight.Utilities;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// Tracks the attacker's combo count using hitstun-driven logic
	/// (Guilty Gear style) instead of a flat time window.
	///
	/// A combo continues as long as the defender is still in hitstun when
	/// the next hit lands.  The combo ends the moment hitstun expires
	/// without another hit connecting — at that point EndCombo() fires
	/// and reports the final tally.
	///
	/// Hitstun deterioration:
	///   Each successive hit in a combo reduces the effective hitstun
	///   applied to the defender.  This naturally makes long combos
	///   harder and eventually impossible without frame-perfect timing.
	///   Formula: effectiveHitstun = base * (deterioration ^ (count - 1))
	///
	/// Gravity scaling:
	///   Each successive hit increases the gravity multiplier on the
	///   defender while they are airborne (juggle state).  This pulls
	///   them down faster, shrinking the juggle window.
	///   Formula: gravityScale = 1.0 + scalePerHit * (count - 1)
	///
	/// The combo counter is owned by the ATTACKER but is driven by the
	/// DEFENDER's hitstun state.  CharacterController bridges the two:
	///   - On hit:       attacker.Combo.RegisterHit()
	///   - On stun end:  attacker.Combo.EndCombo()  (via opponent ref)
	/// </summary>
	public partial class CharacterCombo : Node
	{
		[Signal] public delegate void ComboChangedEventHandler(int count);
		[Signal] public delegate void ComboEndedEventHandler(int finalCount);

		/// <summary>Current number of consecutive hits in this combo.</summary>
		public int CurrentCombo { get; private set; } = 0;

		/// <summary>
		/// The current gravity scale factor derived from the combo count.
		/// CharacterController reads this to multiply gravity on the
		/// defender while they are being juggled.
		/// </summary>
		public float CurrentGravityScale { get; private set; } = 1f;

		/// <summary>
		/// Returns the hitstun deterioration multiplier for the NEXT hit
		/// in this combo.  The attacker's controller reads this before
		/// applying hitstun to the defender so each successive hit in the
		/// combo stuns for less time.
		///
		/// First hit (CurrentCombo == 0 before RegisterHit): returns 1.0.
		/// Second hit (CurrentCombo == 1): returns DeteriorationBase^1.
		/// Third hit (CurrentCombo == 2): returns DeteriorationBase^2.
		/// etc.
		/// </summary>
		public float NextHitstunMultiplier
		{
			get
			{
				if (CurrentCombo <= 0)
				{
					return 1f;
				}
				return Mathf.Pow(
					Constants.Combat.HitstunDeteriorationBase,
					CurrentCombo);
			}
		}

		/// <summary>
		/// Call whenever this character's attack successfully connects.
		/// Increments the combo counter, recalculates gravity scaling,
		/// and emits ComboChanged.
		/// </summary>
		public void RegisterHit()
		{
			CurrentCombo++;
			RecalculateGravityScale();
			EmitSignal(SignalName.ComboChanged, CurrentCombo);
		}

		/// <summary>
		/// Called when the defender exits hitstun without being hit again,
		/// or when the combo is otherwise terminated (round reset, KO).
		/// Emits ComboEnded with the final count, then resets.
		/// </summary>
		public void EndCombo()
		{
			int finalCount = CurrentCombo;
			CurrentCombo = 0;
			CurrentGravityScale = 1f;

			if (finalCount > 0)
			{
				EmitSignal(SignalName.ComboEnded, finalCount);
			}
			EmitSignal(SignalName.ComboChanged, CurrentCombo);
		}

		/// <summary>
		/// Recalculates gravity scaling based on the current combo count.
		/// Gravity scale increases linearly per hit up to the hard cap.
		/// </summary>
		private void RecalculateGravityScale()
		{
			float raw = 1f + Constants.Combat.GravityScalePerComboHit * (CurrentCombo - 1);
			CurrentGravityScale = Mathf.Min(raw, Constants.Combat.MaxComboGravityScale);
		}

		/// <summary>Clears all combo state between rounds.</summary>
		public void ResetForNewRound()
		{
			CurrentCombo = 0;
			CurrentGravityScale = 1f;
			EmitSignal(SignalName.ComboChanged, CurrentCombo);
		}
	}
}
