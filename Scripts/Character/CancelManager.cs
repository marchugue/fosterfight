using Godot;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// Pure-logic validator for cancel requests (Gatling-style combo chains).
	///
	/// A cancel lets you interrupt your current attack and immediately start a
	/// new one — but only if:
	///   1. Your attack has CONNECTED (hit the opponent) at least once.
	///   2. The attack's hitbox window has already been active (you're past
	///      the activation frame — i.e., you've already "swung").
	///   3. The current attack has CanCancelAfterHit = true.
	///   4. The target attack is allowed (in AllowedCancelTargets, or via the
	///      light-attack string / special-cancel flags).
	///
	/// This class is intentionally stateless — it holds no mutable fields.
	/// CharacterCombat calls it; CancelManager never initiates anything on its own.
	/// </summary>
	public partial class CancelManager : Node
	{
		/// <summary>
		/// Returns true if the current attack can be canceled into the requested input right now.
		/// </summary>
		/// <param name="currentAttack">The AttackData of the move currently playing.</param>
		/// <param name="hitboxWasActive">True if the hitbox has been active at least once this swing (past HitboxStartFrame).</param>
		/// <param name="hasConnected">True if the current attack has hit the opponent.</param>
		/// <param name="requestedInput">The attack button the player is pressing.</param>
		public bool CanCancel(
			AttackData? currentAttack,
			bool hitboxWasActive,
			bool hasConnected,
			AttackInput requestedInput)
		{
			if (currentAttack is null)
			{
				return false;
			}

			// The attack must have CanCancelAfterHit = true.
			if (!currentAttack.CanCancelAfterHit)
			{
				return false;
			}

			// Light attack string chains (Attack1 → Attack1) are allowed on whiff,
			// but we still require the hitbox to have been active (past HitboxStartFrame).
			bool isLightString = currentAttack.LightAttackStringCancel && requestedInput == AttackInput.Attack1;

			// For all other cancels, the attack must have connected.
			if (!hasConnected && !isLightString)
			{
				return false;
			}

			// The hitbox must have activated at least once (prevents canceling out
			// of startup before the attack has even fired).
			if (!hitboxWasActive && !isLightString)
			{
				return false;
			}

			return IsMoveAllowed(currentAttack, requestedInput);
		}

		/// <summary>
		/// Returns true if a jump cancel is valid right now.
		/// Requires the attack to have connected and CanCancelAfterHit to be true.
		/// </summary>
		public bool CanJumpCancel(AttackData? currentAttack, bool hitboxWasActive, bool hasConnected)
		{
			if (currentAttack is null || !currentAttack.CanCancelAfterHit)
			{
				return false;
			}

			return hasConnected && hitboxWasActive;
		}

		/// <summary>
		/// Checks whether the requested input is in the Gatling table or qualifies
		/// via light-attack string self-cancel.
		/// </summary>
		private static bool IsMoveAllowed(AttackData currentAttack, AttackInput requestedInput)
		{
			// Light-attack string self-cancel: Attack1 → Attack1 always allowed
			// when the move has the flag set.
			if (currentAttack.LightAttackStringCancel && requestedInput == AttackInput.Attack1)
			{
				return true;
			}

			// Check the explicit Gatling table.
			return currentAttack.IsCancelTargetAllowed(requestedInput);
		}

		/// <summary>
		/// No-op reset for consistency with other component reset patterns.
		/// </summary>
		public void ResetForNewRound()
		{
			// Intentionally empty — CancelManager holds no mutable state.
		}
	}
}
