using Godot;
using FosterFight.Utilities;
namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// Pure movement logic: walking, jumping, gravity, dashing. Deliberately does NOT
	/// extend CharacterBody2D and does NOT call MoveAndSlide() itself —
	/// CharacterController owns the physics body and applies the velocity
	/// this component computes. That keeps movement rules unit-testable and
	/// decoupled from the scene tree.
	///
	/// Facing is NOT derived from movement input here — per the project's
	/// facing convention, a fighter always faces its opponent regardless of
	/// which way it's walking (so walking backward while still facing the
	/// opponent is possible, as in classic arcade fighters). CharacterController
	/// computes the desired facing from opponent position each frame and
	/// pushes it in via SetFacing().
	///
	/// Dash (ground): triggered by double-tapping move-left or move-right within
	/// Constants.Movement.DashTapWindowSeconds of the first tap.
	///
	/// Backdash: if the double-tapped direction is opposite to FacingDirection
	/// (i.e. away from the opponent) IsBackDash is true. CharacterController
	/// reads this to mirror the sprite for the duration of the burst so the
	/// character visually retreats while still logically facing the opponent.
	///
	/// Air dash: the same double-tap gesture works in the air, but only ONE
	/// air dash is allowed per jump. _airDashUsed is set the moment an aerial
	/// dash fires and cleared on landing, preventing infinite air dashing.
	/// Air dashes use AirDashSpeed and cancel vertical velocity so the
	/// character moves purely horizontal for the burst.
	///
	/// Physics feel: Guilty Gear XX style — snappy ground acceleration, instant
	/// direction turnaround, lighter jump ascent, brief apex float, fast fall.
	/// All numeric values are configurable in Constants.
	/// </summary>
	public partial class CharacterMovement : Node
	{
		[Signal] public delegate void FacingChangedEventHandler(int direction);
		[Signal] public delegate void JumpedEventHandler();
		[Signal] public delegate void DashStartedEventHandler(int direction);
		[Signal] public delegate void DashEndedEventHandler();

		public float MoveSpeed { get; private set; } = 300f;
		public float JumpForce { get; private set; } = 520f;
		public int FacingDirection { get; private set; } = 1; // 1 = right, -1 = left

		/// <summary>True while a dash burst is in progress. CharacterController reads this to drive the dash animation instead of walk/idle.</summary>
		public bool IsDashing => _dashTimeRemaining > 0f;

		/// <summary>
		/// True when the active dash is heading away from the opponent (backdash).
		/// CharacterController mirrors the sprite for the burst duration so the
		/// character looks like it's retreating rather than dashing forward.
		/// </summary>
		public bool IsBackDash => IsDashing && _dashDirection != FacingDirection;

		private float _dashTimeRemaining;
		private float _dashCooldownRemaining;
		private int _dashDirection = 1;
		private bool _airDashUsed;
		private bool _isAirDash;

		// Post-dash momentum bleed-off.
		private float _postDashTimer;

		// Track whether the character was on floor last frame to detect landing.
		private bool _wasOnFloor;

		private ulong _lastLeftTapMs;
		private ulong _lastRightTapMs;

		public void Initialize(CharacterData data)
		{
			MoveSpeed = data.MoveSpeed;
			JumpForce = data.JumpForce;
		}

		/// <summary>
		/// Given the current velocity and this frame's input, returns the
		/// new velocity. Horizontal input is ignored while attacking or
		/// stunned (movementLocked) so combat feels committed — but any
		/// existing X velocity (e.g. hit knockback) is allowed to bleed off
		/// via friction instead of being snapped to zero. That's what makes
		/// a hit actually push/slide the character during hitstun or a
		/// knockdown, instead of stopping them dead on the very next frame.
		/// </summary>
		public Vector2 ComputeVelocity(Vector2 velocity, double delta, FrameInput input, bool isOnFloor, bool movementLocked, bool flyingKnockdown = false)
		{
			float dt = (float)delta;

			// Reset air-dash token the frame the fighter touches the ground.
			if (isOnFloor)
			{
				_airDashUsed = false;
			}

			// ----------------------------------------------------------------
			// Landing: detect ground contact this frame and apply momentum retention.
			// ----------------------------------------------------------------
			bool justLanded = isOnFloor && !_wasOnFloor;
			if (justLanded)
			{
				// Preserve a fraction of horizontal momentum on landing instead
				// of leaving velocity untouched (which can cause sudden slides)
				// or zeroing it (which feels like hitting a wall).
				velocity.X *= Constants.Physics.LandingMomentumKeep;
			}
			_wasOnFloor = isOnFloor;

			// ----------------------------------------------------------------
			// Variable gravity — Guilty Gear-style jump curve.
			// ----------------------------------------------------------------
			if (!isOnFloor)
			{
				float gravScale;
				float absVelY = Mathf.Abs(velocity.Y);

				if (velocity.Y < 0f && absVelY > Constants.Physics.ApexThreshold)
				{
					// Ascending — lighter gravity gives a floatier, more controllable rise.
					gravScale = Constants.Physics.RisingGravityScale;
				}
				else if (absVelY <= Constants.Physics.ApexThreshold)
				{
					// Near apex — brief near-weightless window at the top of the arc.
					gravScale = Constants.Physics.ApexGravityScale;
				}
				else if (velocity.Y > Constants.Physics.LateFallThreshold)
				{
					// Fast fall — extra weight as you hurtle down.
					gravScale = Constants.Physics.LateFallGravityScale;
				}
				else
				{
					// Normal descent — noticeably faster than rise.
					gravScale = Constants.Physics.FallGravityScale;
				}

				velocity.Y = Mathf.Min(
					velocity.Y + Constants.Physics.DefaultGravity * gravScale * dt,
					Constants.Physics.MaxFallSpeed);
			}
			else if (velocity.Y > 0f)
			{
				velocity.Y = 0f;
			}

			TickDashTimers(dt);
			TickPostDashTimer(dt);

			if (movementLocked)
			{
				if (!flyingKnockdown)
				{
					velocity.X = Mathf.MoveToward(velocity.X, 0f, Constants.Physics.KnockbackFriction * dt);
				}
				return velocity;
			}

			TryDetectDash(input, isOnFloor);

			// ----------------------------------------------------------------
			// Dash — constant velocity burst with a 1-frame initial boost.
			// ----------------------------------------------------------------
			if (IsDashing)
			{
				float dashSpeed = _isAirDash ? Constants.Movement.AirDashSpeed : Constants.Movement.DashSpeed;
				// Burst multiplier on the very first frame of the dash for a snappy launch feel.
				if (_dashTimeRemaining >= Constants.Movement.DashDurationSeconds - dt * 1.5f)
				{
					dashSpeed *= Constants.Movement.DashBurstMultiplier;
				}
				velocity.X = _dashDirection * dashSpeed;
				// Air dash cancels vertical momentum for a clean horizontal burst.
				if (_isAirDash)
				{
					velocity.Y = 0f;
				}
				return velocity;
			}

			// ----------------------------------------------------------------
			// Horizontal movement — smooth accel/decel instead of instant snap.
			// ----------------------------------------------------------------
			if (isOnFloor)
			{
				// Ground movement.
				if (Mathf.Abs(input.Horizontal) > 0.01f)
				{
					// Determine whether the player is reversing direction.
					bool reversing = velocity.X != 0f && Mathf.Sign(input.Horizontal) != Mathf.Sign(velocity.X);
					float accel = reversing ? Constants.Physics.TurnaroundBoost : Constants.Physics.GroundAccel;
					velocity.X = Mathf.MoveToward(velocity.X, input.Horizontal * MoveSpeed, accel * dt);
				}
				else
				{
					// Post-dash momentum bleed: if we just left a dash, the friction
					// is softer for PostDashDuration so momentum carries into attacks.
					float friction = _postDashTimer > 0f
						? Constants.Movement.PostDashFriction
						: Constants.Physics.GroundFriction;
					velocity.X = Mathf.MoveToward(velocity.X, 0f, friction * dt);
				}
			}
			else
			{
				// Air control — less aggressive than ground so jumps feel controllable.
				if (Mathf.Abs(input.Horizontal) > 0.01f)
				{
					velocity.X = Mathf.MoveToward(velocity.X, input.Horizontal * MoveSpeed, Constants.Physics.AirAccel * dt);
				}
				else
				{
					velocity.X = Mathf.MoveToward(velocity.X, 0f, Constants.Physics.AirFriction * dt);
				}
			}

			// ----------------------------------------------------------------
			// Jump.
			// ----------------------------------------------------------------
			if (isOnFloor && input.JumpPressed)
			{
				velocity.Y = -JumpForce;
				EmitSignal(SignalName.Jumped);
			}

			return velocity;
		}

		private void TickDashTimers(float dt)
		{
			bool wasDashing = IsDashing;

			if (_dashTimeRemaining > 0f)
			{
				_dashTimeRemaining -= dt;
				if (_dashTimeRemaining <= 0f)
				{
					_dashTimeRemaining = 0f;
					// Start post-dash momentum window.
					_postDashTimer = Constants.Movement.PostDashDuration;
				}
			}
			if (_dashCooldownRemaining > 0f)
			{
				_dashCooldownRemaining -= dt;
			}

			if (wasDashing && !IsDashing)
			{
				EmitSignal(SignalName.DashEnded);
			}
		}

		private void TickPostDashTimer(float dt)
		{
			if (_postDashTimer > 0f)
			{
				_postDashTimer -= dt;
				if (_postDashTimer < 0f)
				{
					_postDashTimer = 0f;
				}
			}
		}

		/// <summary>
		/// Detects a double-tap of move-left or move-right and starts a dash.
		/// Works both on the ground and in the air. In the air only one dash
		/// is permitted per jump (_airDashUsed gate); the cooldown is shared
		/// between ground and air dashes so you can't immediately follow an
		/// air dash with a ground dash on the same landing frame.
		/// </summary>
		private void TryDetectDash(FrameInput input, bool isOnFloor)
		{
			// Block if already dashing, on cooldown, or (airborne AND air-dash already used).
			if (IsDashing || _dashCooldownRemaining > 0f)
			{
				return;
			}
			if (!isOnFloor && _airDashUsed)
			{
				return;
			}

			ulong now = Time.GetTicksMsec();
			float windowMs = Constants.Movement.DashTapWindowSeconds * 1000f;

			if (input.MoveRightJustPressed)
			{
				bool doubleTapped = now - _lastRightTapMs <= windowMs;
				_lastRightTapMs = now;
				if (doubleTapped)
				{
					StartDash(1, isOnFloor);
					return;
				}
			}

			if (input.MoveLeftJustPressed)
			{
				bool doubleTapped = now - _lastLeftTapMs <= windowMs;
				_lastLeftTapMs = now;
				if (doubleTapped)
				{
					StartDash(-1, isOnFloor);
				}
			}
		}

		private void StartDash(int direction, bool isOnFloor)
		{
			_dashDirection = direction;
			_isAirDash = !isOnFloor;
			_dashTimeRemaining = Constants.Movement.DashDurationSeconds;
			_dashCooldownRemaining = Constants.Movement.DashCooldownSeconds;
			_postDashTimer = 0f;
			if (_isAirDash)
			{
				_airDashUsed = true;
			}
			EmitSignal(SignalName.DashStarted, direction);
		}

		/// <summary>
		/// Sets the character's facing direction (1 = right, -1 = left).
		/// Called by CharacterController every physics frame based on the
		/// opponent's position — not by this class, and not from input.
		/// </summary>
		public void SetFacing(int direction)
		{
			if (direction != 0 && direction != FacingDirection)
			{
				FacingDirection = direction > 0 ? 1 : -1;
				EmitSignal(SignalName.FacingChanged, FacingDirection);
			}
		}

		public void CancelDash()
		{
			_dashTimeRemaining = 0f;
		}

		/// <summary>Clears dash state between rounds so a cooldown/tap-timer from the last round can't bleed into the next.</summary>
		public void ResetForNewRound()
		{
			_dashTimeRemaining = 0f;
			_dashCooldownRemaining = 0f;
			_postDashTimer = 0f;
			_wasOnFloor = false;
			_lastLeftTapMs = 0;
			_lastRightTapMs = 0;
			_airDashUsed = false;
			_isAirDash = false;
		}
	}
}
