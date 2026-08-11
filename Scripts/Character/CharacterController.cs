using Godot;
using FosterFight.Utilities;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// The physics body and orchestrator for a single fighter. Owns the
	/// CharacterBody2D and wires together the single-responsibility
	/// components (Movement, Combat, Animation, Health, Energy, Combo,
	/// CancelManager) via signals. This class intentionally contains
	/// almost no gameplay rules itself — it reads input, delegates, and
	/// applies the results.
	///
	/// Hitstun is tracked in frames (_hitStunFrames) and decremented once
	/// per _PhysicsProcess tick. When the defender's hitstun expires, the
	/// attacker's Combo.EndCombo() is called to finalise the combo count.
	///
	/// Gravity scaling from the attacker's combo is applied to the
	/// defender while they are airborne in hitstun (juggle state), making
	/// long juggle combos progressively harder.
	/// </summary>
	public partial class CharacterController : CharacterBody2D
	{
		[Signal] public delegate void RoundLossEventHandler(CharacterController loser);

		[Export] public CharacterData? Data { get; set; }
		[Export] public bool IsPlayerTwo { get; set; } = false;

		[Export] public NodePath MovementPath { get; set; } = "CharacterMovement";
		[Export] public NodePath CombatPath { get; set; } = "CharacterCombat";
		[Export] public NodePath AnimationPath { get; set; } = "CharacterAnimation";
		[Export] public NodePath HealthPath { get; set; } = "CharacterHealth";
		[Export] public NodePath EnergyPath { get; set; } = "CharacterEnergy";
		[Export] public NodePath ComboPath { get; set; } = "CharacterCombo";
		[Export] public NodePath CommandComboPath { get; set; } = "CommandComboSystem";
		[Export] public NodePath CancelManagerPath { get; set; } = "CancelManager";
		[Export] public NodePath HurtboxPath { get; set; } = "Hurtbox";
		[Export] public NodePath PlayerIndicatorPath { get; set; } = "PlayerIndicator";
		[Export] public Texture2D? Player1IndicatorTexture { get; set; }
		[Export] public Texture2D? Player2IndicatorTexture { get; set; }


		public CharacterMovement Movement { get; private set; } = null!;
		public CharacterCombat Combat { get; private set; } = null!;
		public CharacterAnimation Anim { get; private set; } = null!;
		public CharacterHealth Health { get; private set; } = null!;
		public CharacterEnergy Energy { get; private set; } = null!;
		public CharacterCombo Combo { get; private set; } = null!;
		public CommandComboSystem CommandCombos { get; private set; } = null!;
		public CancelManager? CancelMgr { get; private set; }
		public Area2D? Hurtbox { get; private set; }
		public TextureRect? PlayerIndicator { get; private set; } 

		public bool InputLocked { get; set; } = false;
		public bool IsBlocking { get; private set; } = false;

		/// <summary>
		/// True while getting up from a knockdown. The hurtbox is also
		/// physically un-monitorable during this window (see StartStandup),
		/// so this flag is a second, code-level guard: even if Combat's hit
		/// detection doesn't go through Godot's area-overlap system, a hit
		/// arriving while this is true is ignored in ReceiveHit.
		/// </summary>
		public bool IsInvulnerable => _standupRemaining > 0f;

		/// <summary>
		/// Remaining hitstun measured in physics frames.  Decremented by 1
		/// each _PhysicsProcess tick.  While > 0 the defender cannot act.
		/// When this transitions from > 0 to 0, the attacker's combo is
		/// ended (see TickHitstunFrames).
		/// </summary>
		public int HitStunFramesRemaining => _hitStunFrames;

		private CharacterController? _opponent;
		private int _hitStunFrames;
		private float _standupRemaining;
		private bool _knockedDown;
		private bool _airborneKnockdown;
		private float _knockdownMeter;
		private float _knockdownMeterWindowRemaining;
		private bool _matchOver;
		private bool _isStunned;
		private CollisionShape2D? _bodyShape;

		/// <summary>
		/// Gravity scale imposed on this fighter by the opponent's combo
		/// system.  1.0 = normal.  Increases as the combo extends.
		/// </summary>
		private float _comboGravityScale = 1f;

		public override void _Ready()
		{
			_bodyShape = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
			Movement = GetNode<CharacterMovement>(MovementPath);
			Combat = GetNode<CharacterCombat>(CombatPath);
			Anim = GetNode<CharacterAnimation>(AnimationPath);
			Health = GetNode<CharacterHealth>(HealthPath);
			Energy = GetNode<CharacterEnergy>(EnergyPath);
			Combo = GetNode<CharacterCombo>(ComboPath);
			CommandCombos = GetNode<CommandComboSystem>(CommandComboPath);
			CancelMgr = GetNodeOrNull<CancelManager>(CancelManagerPath);
			if (CancelMgr is null)
			{
				CancelMgr = new CancelManager();
				AddChild(CancelMgr);
			}
			Hurtbox = GetNodeOrNull<Area2D>(HurtboxPath);
			PlayerIndicator = GetNodeOrNull<TextureRect>(PlayerIndicatorPath);
			
			if (PlayerIndicator is not null)
			{
				PlayerIndicator.Texture = IsPlayerTwo ? Player2IndicatorTexture : Player1IndicatorTexture;
			}

			if (Data is not null)
			{
				InitializeFromData(Data);
			}

			Combat.AttackHit += OnOwnAttackHit;
			Combat.AttackStarted += OnOwnAttackStarted;
			Combat.AttackSwing += OnOwnAttackSwing;
			Combat.AttackStartSfx += OnOwnAttackSwing;
			Combat.ProjectileSpawnRequested += OnProjectileSpawnRequested;
			Health.KnockedOut += OnKnockedOut;
			Movement.FacingChanged += direction => Anim.SetFacing(direction);
			// Restore real facing as soon as a backdash burst ends, so the sprite
			// isn't left mirrored after the character stops moving.
			Movement.DashEnded += () => Anim.SetFacing(Movement.FacingDirection);

			// Supply the scene's Hitbox Area2D and Sprite to CharacterCombat.
			// This captures and stores the character-specific hitbox transform snapshot.
			var hitbox = GetNodeOrNull<Area2D>("Hitbox");
			if (hitbox is not null)
			{
				Combat.SetHitbox(hitbox);
			}

			// Wire the sprite so CharacterCombat can listen to FrameChanged
			// for animation-frame-driven hitbox activation.
			var sprite = GetNodeOrNull<AnimatedSprite2D>("Sprite");
			if (sprite is not null)
			{
				Combat.SetSprite(sprite);
			}
		}

		public void InitializeFromData(CharacterData data)
		{
			Data = data;
			Movement.Initialize(data);
			Combat.Initialize(data);
			Anim.Initialize(data);
			Health.Initialize(data.MaxHealth);
			Energy.Initialize(Constants.Combat.MaxEnergy);
			CommandCombos.LoadForCharacter(data);
		}

		/// <summary>Links this fighter to their opponent so hit detection and facing-each-other logic can work.</summary>
		public void SetOpponent(CharacterController opponent)
		{
			_opponent = opponent;
		}

		public void ResetForNewRound()
		{
			Health.ResetForNewRound();
			Energy.ResetForNewRound();
			Combo.ResetForNewRound();
			CommandCombos.ResetForNewRound();
			Movement.ResetForNewRound();
			CancelMgr?.ResetForNewRound();
			Combat.CancelAttack();
			Combat.ResetCooldowns();
			_hitStunFrames = 0;
			_standupRemaining = 0f;
			_knockedDown = false;
			_airborneKnockdown = false;
			_knockdownMeter = 0f;
			_knockdownMeterWindowRemaining = 0f;
			_comboGravityScale = 1f;
			_matchOver = false;
			if (_isStunned)
			{
				_isStunned = false;
				Anim.UnfreezeAnimation();
			}
			// Restore dash phasing in case a round ended mid-dash.
			if (_dashPhasingActive)
			{
				_dashPhasingActive = false;
				CollisionLayer = Constants.Physics.PlayerLayer;
				CollisionMask = Constants.Physics.PlayerCollisionMask;
				if (_bodyShape is not null)
				{
					_bodyShape.Disabled = false;
				}
				if (_opponent is not null)
				{
					RemoveCollisionExceptionWith(_opponent);
				}
			}
			if (Hurtbox is not null)
			{
				Hurtbox.Monitorable = true;
			}
			Anim.PlayState(CharacterState.Idle);
		}

		/// <summary>Intro pose shown while the camera focuses on this fighter.</summary>
		public void PlayIntroPose()
		{
			Anim.PlayState(CharacterState.Attack1);
		}

		/// <summary>Returns the fighter to idle during intro transitions.</summary>
		public void PlayIntroIdle()
		{
			Anim.PlayState(CharacterState.Idle);
		}

		public override void _PhysicsProcess(double delta)
		{
			if (_matchOver)
			{
				return;
			}

			TickHitReactionTimers((float)delta);

			bool inHitstun = _hitStunFrames > 0;
			bool locked = InputLocked || inHitstun || _standupRemaining > 0f;
			FrameInput input = InputLocked ? FrameInput.None : (IsPlayerTwo ? InputHelper.ReadPlayerTwo() : InputHelper.ReadPlayerOne());

			UpdateFacingTowardOpponent();

			// --- Block Check (S Key / Down Input) ---
			IsBlocking = input.CrouchHeld && IsTrulyOnFloor() && !Combat.IsAttacking && _hitStunFrames <= 0 && _standupRemaining <= 0f && !_knockedDown && !InputLocked;

			// Apply combo gravity scaling when the defender is in hitstun
			// and airborne (juggle state).  ComputeVelocity uses the
			// default gravity internally; we scale the Y velocity after
			// the fact when the combo system demands it.
			Velocity = Movement.ComputeVelocity(Velocity, delta, input, IsTrulyOnFloor(), locked || Combat.IsAttacking || IsBlocking, IsFlyingKnockdown());

			// Extra gravity from combo scaling (applied only while in
			// hitstun and airborne, i.e. being juggled).
			if (inHitstun && !IsTrulyOnFloor() && _comboGravityScale > 1f)
			{
				float extraGravity = Constants.Physics.DefaultGravity * (_comboGravityScale - 1f) * (float)delta;
				var vel = Velocity;
				vel.Y = Mathf.Min(vel.Y + extraGravity, Constants.Physics.MaxFallSpeed);
				Velocity = vel;
			}

			UpdateDashPhasing();
			MoveAndSlide();
			if (_opponent is not null)
			{
				SeparateFighters(this, _opponent);
			}
			if (_airborneKnockdown && IsTrulyOnFloor())
			{
				_airborneKnockdown = false;
			}
			ClampToStageBounds();

			Combat.SetFacing(Movement.FacingDirection);

			CommandCombos.UpdateBuffer((float)delta);

			// --- Attack input processing ---
			// Three paths:
			//   1. Mid-attack + input  → try cancel (Gatling / jump cancel)
			//   2. Not attacking + input → try start new attack
			//   3. No input or locked   → do nothing
			if (!InputLocked && !inHitstun && _standupRemaining <= 0f)
			{
				TryProcessAttackInput(input);
			}

			UpdateAnimationState(input);

			if (Combat.IsAttacking && _opponent?.Hurtbox is not null)
			{
				Combat.CheckHit(_opponent.Hurtbox);
			}
		}

		// =============================================================
		// Hitstun / knockdown / standup timers
		// =============================================================

		/// <summary>
		/// Counts down hitstun (frame-based), knockdown-meter decay
		/// (seconds), then — if the hit that caused it was a knockdown —
		/// chains into the standup window once stun expires and the
		/// fighter has landed.
		/// </summary>
		private void TickHitReactionTimers(float dt)
		{
			TickKnockdownMeter(dt);

			if (_hitStunFrames > 0)
			{
				int previousFrames = _hitStunFrames;
				_hitStunFrames--;

				// Hitstun just expired → tell the opponent's combo system.
				if (_hitStunFrames <= 0 && previousFrames > 0)
				{
					OnHitstunExpired();
				}
			}
			else if (_knockedDown && IsOnFloor())
			{
				_knockedDown = false;
				_airborneKnockdown = false;
				StartStandup();
			}

			if (_standupRemaining > 0f)
			{
				_standupRemaining -= dt;
				if (_standupRemaining <= 0f)
				{
					EndStandup();
				}
			}
		}

		/// <summary>
		/// When this defender's hitstun expires, the opponent's combo
		/// is over.  We signal the opponent's Combo component so it
		/// can finalise the combo count and emit ComboEnded.
		/// </summary>
		private void OnHitstunExpired()
		{
			_comboGravityScale = 1f;

			if (_isStunned)
			{
				_isStunned = false;
				Anim.UnfreezeAnimation();
			}

			if (_opponent is not null)
			{
				_opponent.Combo.EndCombo();
			}
		}

		private void TickKnockdownMeter(float dt)
		{
			if (_knockdownMeterWindowRemaining <= 0f)
			{
				return;
			}

			_knockdownMeterWindowRemaining -= dt;
			if (_knockdownMeterWindowRemaining <= 0f)
			{
				_knockdownMeter = 0f;
			}
		}

		/// <summary>
		/// Begins the post-knockdown standup window: locks movement/attacks
		/// (via _standupRemaining feeding into the `locked` check in
		/// _PhysicsProcess) and makes the hurtbox un-monitorable so an
		/// opponent's hitbox physically cannot overlap it — combined with
		/// the IsInvulnerable guard in ReceiveHit, standup cannot be hit.
		/// </summary>
		private void StartStandup()
		{
			_standupRemaining = Constants.Combat.StandupSeconds;
			if (Hurtbox is not null)
			{
				Hurtbox.Monitorable = false;
			}
			Anim.PlayState(CharacterState.Hurt);
		}

		private void EndStandup()
		{
			_standupRemaining = 0f;
			_knockdownMeter = 0f;
			_knockdownMeterWindowRemaining = 0f;
			if (Hurtbox is not null)
			{
				Hurtbox.Monitorable = true;
			}
		}

		private bool IsFlyingKnockdown() => _airborneKnockdown || (_knockedDown && !IsOnFloor());

		/// <summary>
		/// A fighter always faces its opponent, regardless of movement
		/// input or which way it's walking — this is what lets "walking
		/// backward while still facing forward" work like a classic arcade
		/// fighter instead of a generic platformer.
		/// </summary>
		private void UpdateFacingTowardOpponent()
		{
			if (_opponent is null)
			{
				return;
			}

			int desiredFacing = _opponent.GlobalPosition.X >= GlobalPosition.X ? 1 : -1;
			Movement.SetFacing(desiredFacing);
		}

		/// <summary>
		/// Keeps both fighters within the stage's playable width so neither
		/// can be pushed off-screen or through a stage edge — the "corner"
		/// a cornered fighter is stuck in is this clamp, not a wall object.
		/// Body-to-body pushing is handled by CharacterBody2D collision on
		/// the player layer; dashes temporarily drop player-layer collision
		/// so the fighter can pass through the opponent.
		///
		/// Also zeroes X velocity when clamping to prevent momentum buildup
		/// against the stage wall at high speeds (e.g. during knockback or dashes).
		/// </summary>
		private void ClampToStageBounds()
		{
			var pos = GlobalPosition;
			float clampedX = Mathf.Clamp(pos.X, Constants.Stage.MinX, Constants.Stage.MaxX);
			if (clampedX != pos.X)
			{
				pos.X = clampedX;
				GlobalPosition = pos;
				// Zero horizontal velocity so the fighter doesn't keep accelerating
				// into the wall — this prevents high-speed tunneling through stage bounds.
				var vel = Velocity;
				vel.X = 0f;
				Velocity = vel;
			}
			else
			{
				GlobalPosition = pos;
			}
		}

		/// <summary>
		/// During a dash the fighter is removed from the player collision layer
		/// and a collision exception is added against the opponent so the dashing
		/// player passes through them without being stopped by MoveAndSlide.
		/// </summary>
		private bool _dashPhasingActive;

		private void UpdateDashPhasing()
		{
			if (Movement.IsDashing)
			{
				if (!_dashPhasingActive)
				{
					_dashPhasingActive = true;
					CollisionLayer = 0;
					CollisionMask = Constants.Physics.GroundCollisionMask;
					if (_bodyShape is not null)
					{
						_bodyShape.Disabled = true;
					}
					// Collision exception ensures MoveAndSlide ignores the
					// opponent from both sides, regardless of layer timing.
					if (_opponent is not null)
					{
						AddCollisionExceptionWith(_opponent);
					}
				}
			}
			else
			{
				if (_dashPhasingActive)
				{
					_dashPhasingActive = false;
					CollisionLayer = Constants.Physics.PlayerLayer;
					CollisionMask = Constants.Physics.PlayerCollisionMask;
					if (_bodyShape is not null)
					{
						_bodyShape.Disabled = false;
					}
					if (_opponent is not null)
					{
						RemoveCollisionExceptionWith(_opponent);
						// Snap apart if the dash landed us inside the opponent to prevent
						// a physics pop / random velocity burst on the first solid frame.
						SeparateFighters(this, _opponent);
					}
				}
			}
		}

		/// <summary>
		/// Returns true only if the fighter is resting on real stage floor,
		/// NOT when balancing on top of the opponent's collider.
		/// </summary>
		private bool IsTrulyOnFloor()
		{
			if (!IsOnFloor())
			{
				return false;
			}

			if (_opponent is null)
			{
				return true;
			}

			int count = GetSlideCollisionCount();
			for (int i = 0; i < count; i++)
			{
				KinematicCollision2D collision = GetSlideCollision(i);
				if (collision.GetCollider() == _opponent)
				{
					// If colliding with opponent from above (normal pointing up),
					// don't treat opponent as ground floor.
					if (collision.GetNormal().Y < -0.5f)
					{
						return false;
					}
				}
			}

			return true;
		}

		/// <summary>
		/// Corner-aware separation: pushes two overlapping fighters apart.
		/// When one fighter is pinned against a stage wall, 100% of the separation
		/// force goes to the other fighter so neither gets pushed through the wall.
		/// If one fighter is stacked on top of the other, slides the top fighter
		/// off horizontally and prevents standing on heads.
		/// </summary>
		public static void SeparateFighters(CharacterController a, CharacterController b)
		{
			if (a.Movement.IsDashing || b.Movement.IsDashing)
			{
				return;
			}

			float minSeparation = Constants.Physics.PlayerPushSeparation;
			float dx = b.GlobalPosition.X - a.GlobalPosition.X;
			float absDx = Mathf.Abs(dx);

			if (absDx >= minSeparation)
			{
				return;
			}

			float overlap = minSeparation - absDx;
			float dy = b.GlobalPosition.Y - a.GlobalPosition.Y;
			bool isVerticalStack = Mathf.Abs(dy) > 4f;

			int sign;
			if (absDx > 0.01f)
			{
				sign = dx > 0 ? 1 : -1;
			}
			else
			{
				// Exact vertical stack (dx == 0): push top fighter towards facing or right
				sign = a.Movement.FacingDirection != 0 ? a.Movement.FacingDirection : 1;
			}

			// Determine if either player is cornered (at or near the stage wall).
			float aDistFromWall = Mathf.Min(
				a.GlobalPosition.X - Constants.Stage.MinX,
				Constants.Stage.MaxX - a.GlobalPosition.X);
			float bDistFromWall = Mathf.Min(
				b.GlobalPosition.X - Constants.Stage.MinX,
				Constants.Stage.MaxX - b.GlobalPosition.X);

			bool aIsCorned = aDistFromWall <= Constants.Physics.CornerMargin;
			bool bIsCorned = bDistFromWall <= Constants.Physics.CornerMargin;

			// Calculate how much to push each fighter.
			float pushA, pushB;
			if (aIsCorned && !bIsCorned)
			{
				// A is against the wall — push all separation onto B.
				pushA = 0f;
				pushB = overlap;
			}
			else if (bIsCorned && !aIsCorned)
			{
				// B is against the wall — push all separation onto A.
				pushA = overlap;
				pushB = 0f;
			}
			else
			{
				// Neither cornered (or both) — split evenly.
				pushA = overlap * 0.5f;
				pushB = overlap * 0.5f;
			}

			// If one is stacked on top of the other, apply smooth horizontal slide off velocity
			if (isVerticalStack)
			{
				CharacterController top = dy < 0 ? b : a;
				float topSign = top == b ? sign : -sign;
				float desiredSlideX = topSign * 200f;
				var topVel = top.Velocity;
				if (Mathf.Sign(topVel.X) != topSign || Mathf.Abs(topVel.X) < 150f)
				{
					topVel.X = desiredSlideX;
					top.Velocity = topVel;
				}
			}

			a.GlobalPosition = new Vector2(a.GlobalPosition.X - pushA * sign, a.GlobalPosition.Y);
			b.GlobalPosition = new Vector2(b.GlobalPosition.X + pushB * sign, b.GlobalPosition.Y);

			a.ClampToStageBounds();
			b.ClampToStageBounds();
		}

		// =============================================================
		// Attack input — cancel path + fresh-attack path
		// =============================================================

		private AttackInput? _bufferedAttackInput;
		private int _bufferedAttackFrames;

		/// <summary>Processes attack button presses with a 12-frame buffer.</summary>
		private void TryProcessAttackInput(FrameInput input)
		{
			// Capture fresh button presses into the buffer
			if (input.Attack1) { _bufferedAttackInput = AttackInput.Attack1; _bufferedAttackFrames = 12; }
			else if (input.Attack2) { _bufferedAttackInput = AttackInput.Attack2; _bufferedAttackFrames = 12; }
			else if (input.Attack3) { _bufferedAttackInput = AttackInput.Attack3; _bufferedAttackFrames = 12; }

			if (_bufferedAttackFrames > 0 && _bufferedAttackInput.HasValue)
			{
				AttackInput targetInput = _bufferedAttackInput.Value;

				if (Combat.IsAttacking)
				{
					if (CancelMgr is not null && Combat.TryCancelInto(targetInput, Energy, CancelMgr))
					{
						_bufferedAttackInput = null;
						_bufferedAttackFrames = 0;
						return;
					}

					// Jump cancel.
					if (input.JumpPressed && CancelMgr is not null && CancelMgr.CanJumpCancel(
						Combat.CurrentAttackData, Combat.IsHitboxActive, Combat.HasConnected))
					{
						Combat.CancelAttack();
						_bufferedAttackInput = null;
						_bufferedAttackFrames = 0;
						return;
					}
				}
				else
				{
					// --- Fresh attack path (not currently attacking) ---
					if (CommandCombos.TryExecute(input, Combat, Energy))
					{
						_bufferedAttackInput = null;
						_bufferedAttackFrames = 0;
						return;
					}

					if (CommandCombos.TryReleaseExpiredBuffer(Combat, Energy))
					{
						_bufferedAttackInput = null;
						_bufferedAttackFrames = 0;
						return;
					}

					if (Combat.TryStartAttack(targetInput, Energy))
					{
						_bufferedAttackInput = null;
						_bufferedAttackFrames = 0;
						return;
					}
				}

				_bufferedAttackFrames--;
				if (_bufferedAttackFrames <= 0)
				{
					_bufferedAttackInput = null;
				}
			}
		}

		// =============================================================
		// Animation state
		// =============================================================

		private void UpdateAnimationState(FrameInput input)
		{
			if (Health.IsKnockedOut)
			{
				Anim.PlayState(CharacterState.KO);
				return;
			}

			if (Combat.IsAttacking)
			{
				return; // attack animation already triggered by AttackStarted
			}

			if (_hitStunFrames > 0 || _knockedDown)
			{
				return; // hurt/knockdown animation already triggered by ReceiveHit
			}

			if (_standupRemaining > 0f)
			{
				return; // hurt standup
			}

			if (!IsOnFloor())
			{
				if (Movement.IsDashing)
				{
					// Dash plays Run animation; ghost trail is handled by DashTrail component.
					Anim.PlayState(CharacterState.Run);
					Anim.SetFacing(Movement.IsBackDash ? -Movement.FacingDirection : Movement.FacingDirection);
				}
				else
				{
					Anim.PlayState(CharacterState.Jump);
				}
			}
			else if (Movement.IsDashing)
			{
				// Dash plays Run animation; ghost trail is handled by DashTrail component.
				Anim.PlayState(CharacterState.Run);
				Anim.SetFacing(Movement.IsBackDash ? -Movement.FacingDirection : Movement.FacingDirection);
			}
			else if (IsBlocking)
			{
				Anim.PlayState(CharacterState.Block);
			}
			else if (Mathf.Abs(Velocity.X) > 5f)
			{
				Anim.PlayState(CharacterState.Walk);
			}
			else
			{
				Anim.PlayState(CharacterState.Idle);
			}
		}

		// =============================================================
		// Attack signals
		// =============================================================

		/// <summary>
		/// Fired the instant an attack begins (startup phase) — triggers the
		/// matching animation. Reads AttackSpeed and CustomSpriteFrames off
		/// the resolved AttackData so per-move sprite sheets and playback
		/// speed both come from the same resource that supplied animationKey.
		/// </summary>
		private void OnOwnAttackStarted(string animationKey)
		{
			AttackData? attackData = Combat.CurrentAttackData;
			float speedScale = attackData?.AttackSpeed ?? 1.0f;
			if (Anim.TryPlayAnimationKey(animationKey, speedScale, attackData?.CustomSpriteFrames))
			{
				return;
			}

			CharacterState state = animationKey switch
			{
				"attack1" => CharacterState.Attack1,
				"attack2" => CharacterState.Attack2,
				"attack3" => CharacterState.Attack3,
				_ => CharacterState.Idle
			};
			Anim.SetSpeedScale(speedScale);
			Anim.PlayState(state);
		}

		/// <summary>
		/// Fired when this character's hitbox activates. Plays the attack's swing SFX.
		/// </summary>
		private void OnOwnAttackSwing(AudioStream? sfx)
		{
			if (sfx is not null)
			{
				Managers.AudioManager.Instance?.PlaySfx(sfx);
			}
		}


		/// <summary>
		/// Fired when THIS character's own attack connects with the
		/// opponent's hurtbox.  Grants energy, registers the combo hit,
		/// and tells the defender to process the hit.
		///
		/// Hitstun deterioration is applied here: the attacker's combo
		/// count determines a multiplier that reduces the effective
		/// hitstun on each successive hit.
		/// </summary>
		private void OnOwnAttackHit(Node2D targetHurtbox, float damage, float knockback, float hitStun, float energyGained, int direction, int attackInput)
		{
			Energy.AddEnergy(energyGained);

			// Grab the deterioration multiplier BEFORE registering the hit
			// (so hit 1 gets 1.0×, hit 2 gets 0.85×, etc.).
			float deterioration = Combo.NextHitstunMultiplier;
			Combo.RegisterHit();

			if (targetHurtbox.GetParent() is CharacterController target)
			{
				// Apply hitstun deterioration: scale the base hitstun down
				// so long combos become progressively harder.
				float deterioratedHitStun = hitStun * deterioration;

				// Convert to frames and enforce the minimum floor.
				int hitstunFrames = Mathf.Max(
					Mathf.RoundToInt(deterioratedHitStun * 60f),
					Constants.Combat.MinHitstunFrames);

				// Pass the attacker's current gravity scale so the defender
				// can apply it during the juggle.
				float gravityScale = Combo.CurrentGravityScale;

				// Read launch force and hit effect from the current attack data.
				Vector2 launchForce = Combat.CurrentAttackData?.LaunchForce ?? Vector2.Zero;
				HitEffect hitEffect = Combat.CurrentAttackData?.Effect ?? HitEffect.Normal;

				int knockdownMeterGain = Combat.CurrentCommandMove?.KnockdownMeterGain ?? 0;

				target.ReceiveHit(
					damage, knockback, hitstunFrames,
					direction, (AttackInput)attackInput,
					launchForce, gravityScale, hitEffect, knockdownMeterGain);
			}
		}

		// =============================================================
		// Projectile system
		// =============================================================

		/// <summary>
		/// Spawns a projectile when a command move with ProjectileScene
		/// enters its Active phase.
		/// </summary>
		private void OnProjectileSpawnRequested()
		{
			var move = Combat.CurrentCommandMove;
			if (move?.ProjectileScene is null || move.AttackStats is null || _opponent is null)
			{
				return;
			}

			var projectile = move.ProjectileScene.Instantiate<Projectile>();
			projectile.Direction = Movement.FacingDirection;
			projectile.AttackStats = move.AttackStats;
			projectile.TargetHurtbox = _opponent.Hurtbox;
			projectile.Owner = this;
			if (move.ProjectileSpeed > 0f)
			{
				projectile.Speed = move.ProjectileSpeed;
			}

			// Spawn in front of the character.
			float spawnOffsetX = 50f * Movement.FacingDirection;
			projectile.GlobalPosition = new Vector2(
				GlobalPosition.X + spawnOffsetX,
				GlobalPosition.Y - 5f);

			// Add to the scene tree (parent to the stage, not the character).
			GetTree().CurrentScene.AddChild(projectile);
		}

		/// <summary>
		/// Called by a Projectile when it hits the opponent's hurtbox.
		/// Runs the same damage/hitstun pipeline as a melee hit.
		/// </summary>
		public void OnProjectileHit(Projectile projectile)
		{
			if (projectile.AttackStats is null || _opponent is null)
			{
				return;
			}

			var stats = projectile.AttackStats;
			Energy.AddEnergy(stats.EnergyGainedOnHit);

			float deterioration = Combo.NextHitstunMultiplier;
			Combo.RegisterHit();

			float deterioratedHitStun = stats.Hitstun * deterioration;
			// Convert hitstun seconds to physics frames (60 FPS) for the defender.
			int hitstunFrames = Mathf.Max(
				Mathf.RoundToInt(deterioratedHitStun * 60f),
				Constants.Combat.MinHitstunFrames);

			float gravityScale = Combo.CurrentGravityScale;
			Vector2 launchForce = stats.LaunchForce;
			HitEffect hitEffect = stats.Effect;
			int knockdownMeterGain = Combat.CurrentCommandMove?.KnockdownMeterGain ?? 0;

			// Mark the melee combat system as connected so cancels work.
			Combat.MarkConnected();

			_opponent.ReceiveHit(
				stats.Damage, stats.Knockback, hitstunFrames,
				projectile.Direction, AttackInput.Command,
				launchForce, gravityScale, hitEffect, knockdownMeterGain);
		}

		// =============================================================
		// Receiving a hit (defender side)
		// =============================================================

		/// <summary>
		/// Called on the DEFENDING character when an opponent's attack connects.
		///
		/// Behavior depends on the attack's HitEffect:
		///   Normal    — grounded hitstun with knockback, knockdown-meter accumulation
		///   Airborne  — launch into air using LaunchForce, knockdown→standup on landing
		///   Stun      — extended hitstun (×1.5), zero knockback, frozen in place
		///   Crumple   — slow-gravity fall, knockdown animation, combo-starter
		///   WallBounce— bounces off stage edge; falls back to Airborne if not near edge
		///
		/// Hitstun is received as a frame count (already deteriorated by
		/// the attacker's combo system).  The combo gravity scale is stored
		/// so extra gravity can be applied while being juggled.
		/// </summary>
		public void ReceiveHit(
			float damage, float knockback, int hitstunFrames,
			int attackerFacing, AttackInput attackInput,
			Vector2 launchForce, float comboGravityScale,
			HitEffect hitEffect = HitEffect.Normal,
			int knockdownMeterGain = 0)
		{
			if (Health.IsKnockedOut || IsInvulnerable)
			{
				return;
			}

			// --- Check for Block (S Key / Down Input) ---
			FrameInput currentInput = IsPlayerTwo ? InputHelper.ReadPlayerTwo() : InputHelper.ReadPlayerOne();
			bool isHoldingBlockNow = IsTrulyOnFloor() && currentInput.CrouchHeld;
			bool isBlockingHit = IsBlocking || (isHoldingBlockNow && !Combat.IsAttacking && _hitStunFrames <= 0 && _standupRemaining <= 0f && !_knockedDown);

			if (isBlockingHit)
			{
				float chipDamage = damage * Constants.Combat.BlockDamageMultiplier;
				Health.ApplyDamage(chipDamage);
				Energy.AddEnergy(Constants.Combat.EnergyPerHitTaken);

				if (Data?.SfxHurt is not null && !Health.IsKnockedOut)
				{
					Managers.AudioManager.Instance?.PlaySfx(Data.SfxHurt);
				}

				float blockKnockback = Mathf.Max(knockback * Constants.Combat.BlockKnockbackMultiplier, Constants.Combat.MinHurtKnockback);
				Velocity = new Vector2(blockKnockback * attackerFacing, Velocity.Y);

				_hitStunFrames = Mathf.RoundToInt(Constants.Combat.BlockStunSeconds * 60f);

				if (!Health.IsKnockedOut)
				{
					Anim.PlayState(CharacterState.Block);
				}
				return;
			}

			Health.ApplyDamage(damage);
			Energy.AddEnergy(Constants.Combat.EnergyPerHitTaken);

			if (Data?.SfxHurt is not null && !Health.IsKnockedOut)
			{
				Managers.AudioManager.Instance?.PlaySfx(Data.SfxHurt);
			}

			// Store the gravity scale imposed by the attacker's combo.
			_comboGravityScale = comboGravityScale;

			// --- Knockdown meter (Normal path only) ---
			// Airborne/Stun/Crumple/WallBounce bypass the meter entirely
			// because they directly control the defender's state.
			bool isKnockdown = false;
			if (hitEffect == HitEffect.Normal)
			{
				int meterGain = knockdownMeterGain > 0
					? knockdownMeterGain
					: attackInput switch
				{
					AttackInput.Attack1 => Constants.Combat.KnockdownMeterLightGain,
					AttackInput.Attack2 => Constants.Combat.KnockdownMeterLightGain,
					AttackInput.Attack3 or AttackInput.Command => Constants.Combat.KnockdownMeterHeavyGain,
					_ => Constants.Combat.KnockdownMeterLightGain
				};

				_knockdownMeter += meterGain;
				_knockdownMeterWindowRemaining = Constants.Combat.KnockdownMeterWindowSeconds;

				isKnockdown = _knockdownMeter >= Constants.Combat.KnockdownMeterMax;
				if (isKnockdown)
				{
					_knockdownMeter = 0f;
					_knockdownMeterWindowRemaining = 0f;
				}
			}

			// --- Apply hit effect ---
			CharacterState hitAnimation;

			switch (hitEffect)
			{
				case HitEffect.Airborne:
					ApplyAirborneHit(launchForce, knockback, hitstunFrames, attackerFacing);
					hitAnimation = CharacterState.Hurt;
					break;

				case HitEffect.Stun:
					ApplyStunHit(hitstunFrames);
					hitAnimation = CharacterState.Hurt;
					break;

				case HitEffect.Crumple:
					ApplyCrumpleHit(hitstunFrames, attackerFacing);
					hitAnimation = CharacterState.KO;
					break;

				case HitEffect.WallBounce:
					ApplyWallBounceHit(launchForce, knockback, hitstunFrames, attackerFacing);
					hitAnimation = CharacterState.KO;
					break;

				default: // HitEffect.Normal
					ApplyNormalHit(knockback, hitstunFrames, attackerFacing, launchForce, isKnockdown);
					hitAnimation = isKnockdown ? CharacterState.KO : CharacterState.Hurt;
					break;
			}

			// Cancel any in-progress attack on the defender (getting hit
			// interrupts your move — this is a "trade" scenario).
			if (Combat.IsAttacking)
			{
				Combat.CancelAttack();
			}

			if (!Health.IsKnockedOut)
			{
				Anim.PlayState(hitAnimation);
				if (_isStunned)
				{
					Anim.FreezeAnimation();
				}
			}
		}

		// --- HitEffect sub-methods ---

		/// <summary>Normal hit path: knockback + optional meter-driven knockdown.</summary>
		private void ApplyNormalHit(float knockback, int hitstunFrames, int attackerFacing, Vector2 launchForce, bool isKnockdown)
		{
			float minKnockback = isKnockdown ? Constants.Combat.KnockdownKnockback : Constants.Combat.MinHurtKnockback;
			float appliedKnockback = Mathf.Max(knockback, minKnockback);

			if (isKnockdown)
			{
				Velocity = new Vector2(
					appliedKnockback * attackerFacing,
					Constants.Combat.KnockdownLaunchVelocity);
				_hitStunFrames = Mathf.RoundToInt(Constants.Combat.KnockdownStunSeconds * 60f);
				_knockedDown = true;
				_airborneKnockdown = true;
			}
			else
			{
				if (launchForce != Vector2.Zero)
				{
					Velocity = new Vector2(
						launchForce.X * attackerFacing,
						launchForce.Y);
				}
				else
				{
					Velocity = new Vector2(appliedKnockback * attackerFacing, Velocity.Y);
				}

				_hitStunFrames = hitstunFrames;
			}
		}

		/// <summary>
		/// Airborne (launcher) hit: launches the defender into the air.
		/// Uses LaunchForce if specified, otherwise creates a default upward launch.
		/// Sets knockdown flags so the defender enters knockdown→standup on landing.
		/// </summary>
		private void ApplyAirborneHit(Vector2 launchForce, float knockback, int hitstunFrames, int attackerFacing)
		{
			if (launchForce != Vector2.Zero)
			{
				Velocity = new Vector2(
					launchForce.X * attackerFacing,
					launchForce.Y);
			}
			else
			{
				// Default uppercut trajectory if no LaunchForce specified.
				Velocity = new Vector2(
					Mathf.Max(knockback, Constants.Combat.MinHurtKnockback) * attackerFacing,
					Constants.Combat.KnockdownLaunchVelocity);
			}

			_hitStunFrames = hitstunFrames;
			_knockedDown = true;
			_airborneKnockdown = true;
		}

		/// <summary>
		/// Stun hit: extended hitstun, zero horizontal movement. Defender
		/// stands frozen in the Hurt animation like a stagger.
		/// </summary>
		private void ApplyStunHit(int hitstunFrames)
		{
			Velocity = new Vector2(0f, Velocity.Y);
			_hitStunFrames = Mathf.RoundToInt(hitstunFrames * Constants.Combat.StunHitstunMultiplier);
			_isStunned = true;
		}

		/// <summary>
		/// Crumple hit: defender slowly falls with reduced gravity. Plays
		/// knockdown animation and enters knockdown→standup on landing.
		/// Great as a combo starter because the defender is vulnerable
		/// for a long time while slowly crumpling.
		/// </summary>
		private void ApplyCrumpleHit(int hitstunFrames, int attackerFacing)
		{
			// Minimal horizontal movement, slight downward drift.
			Velocity = new Vector2(0f, 20f);
			_comboGravityScale = Constants.Combat.CrumpleGravityScale;
			_hitStunFrames = hitstunFrames;
			_knockedDown = true;
			_airborneKnockdown = !IsOnFloor();
		}

		/// <summary>
		/// Wall bounce hit: if near a stage edge, bounces the defender away
		/// from the wall with inverted horizontal velocity and a vertical
		/// launch. If not near a wall, falls back to Airborne behavior.
		/// </summary>
		private void ApplyWallBounceHit(Vector2 launchForce, float knockback, int hitstunFrames, int attackerFacing)
		{
			float distToLeft = GlobalPosition.X - Constants.Stage.MinX;
			float distToRight = Constants.Stage.MaxX - GlobalPosition.X;
			float minDist = Mathf.Min(distToLeft, distToRight);

			if (minDist <= Constants.Combat.WallBounceProximity)
			{
				// Near a wall — bounce away from it.
				int bounceDir = distToLeft < distToRight ? 1 : -1;
				float bounceSpeed = Mathf.Max(knockback, Constants.Combat.MinHurtKnockback);
				Velocity = new Vector2(
					bounceSpeed * bounceDir * Mathf.Abs(Constants.Combat.WallBounceVelocityMultiplier),
					Constants.Combat.WallBounceLaunchY);
				_hitStunFrames = hitstunFrames;
				_knockedDown = true;
				_airborneKnockdown = true;
			}
			else
			{
				// Not near a wall — fall back to Airborne.
				ApplyAirborneHit(launchForce, knockback, hitstunFrames, attackerFacing);
			}
		}

		private void OnKnockedOut()
		{
			_matchOver = true;
			if (Data?.SfxKO is not null)
			{
				Managers.AudioManager.Instance?.PlaySfx(Data.SfxKO);
			}
			Anim.PlayState(CharacterState.KO);
			EmitSignal(SignalName.RoundLoss, this);
		}
	}
}
