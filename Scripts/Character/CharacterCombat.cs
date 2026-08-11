using System.Collections.Generic;
using Godot;
using FosterFight.Utilities;

namespace FosterFight.CharacterSystem
{
	public enum AttackInput
	{
		Attack1,
		Attack2,
		Attack3,
		Command
	}

	/// <summary>
	/// Drives the animation-frame-based attack system.
	///
	/// Instead of counting physics frames (Startup/Active/Recovery), this system
	/// listens to AnimatedSprite2D.FrameChanged and enables/disables the hitbox
	/// based on the animation frame index configured on AttackData.
	///
	/// The attack ends when the animation finishes (AnimationFinished signal).
	/// </summary>
	public partial class CharacterCombat : Node
	{
		// -----------------------------------------------------------------
		// Signals
		// -----------------------------------------------------------------
		[Signal] public delegate void AttackStartedEventHandler(string animationKey);
		[Signal] public delegate void AttackHitEventHandler(Node2D targetHurtbox, float damage, float knockback, float hitStun, float energyGained, int direction, int attackInput);
		[Signal] public delegate void AttackEndedEventHandler();
		[Signal] public delegate void AttackSwingEventHandler(AudioStream? sfx);
		[Signal] public delegate void AttackStartSfxEventHandler(AudioStream? sfx);
		[Signal] public delegate void ProjectileSpawnRequestedEventHandler();

		// -----------------------------------------------------------------
		// Per-button attack data (three slots — one per button)
		// -----------------------------------------------------------------
		[ExportGroup("Attack Data")]
		[Export] public AttackData? Attack1Data { get; set; }
		[Export] public AttackData? Attack2Data { get; set; }
		[Export] public AttackData? Attack3Data { get; set; }

		// -----------------------------------------------------------------
		// Internals
		// -----------------------------------------------------------------
		/// <summary>
		/// Cached transform parameters captured directly from the character scene component.
		/// </summary>
		public struct HitboxTransformData
		{
			public Vector2 AreaPosition;
			public Vector2 AreaScale;
			public Vector2 ShapePosition;
			public Vector2 ShapeScale;
			public bool IsValid;
		}

		private Area2D? _hitbox;
		private CollisionShape2D? _hitboxShape;
		private HitboxTransformData _baseHitboxTransform;
		private AnimatedSprite2D? _sprite;

		/// <summary>True while an attack animation is playing.</summary>
		public bool IsAttacking { get; private set; }

		/// <summary>True while the hitbox is currently active (within hitbox activation window).</summary>
		public bool IsHitboxActive { get; private set; }

		/// <summary>True if the current attack has connected at least once.</summary>
		public bool HasConnected { get; private set; }

		/// <summary>The AttackData of the move currently in progress (null when idle).</summary>
		public AttackData? CurrentAttackData => _currentAttackData;

		/// <summary>The AttackInput enum value of the move currently in progress.</summary>
		public AttackInput CurrentInput => _currentInput;

		/// <summary>Active command combo resource when a command move is playing.</summary>
		public ComboMoveData? CurrentCommandMove => _currentCommandMove;

		private CharacterData? _ownerData;
		private string _characterId = "";
		private AttackInput _currentInput;
		private AttackData? _currentAttackData;
		private ComboMoveData? _currentCommandMove;
		private int _facing = 1;
		private bool _swingSfxFired;
		private readonly HashSet<ulong> _hitTargetsThisSwing = new();

		// Per-attack independent cooldown timers (seconds remaining).
		private float _cooldown1;
		private float _cooldown2;
		private float _cooldown3;

		/// <summary>
		/// Current step in the light-attack combo string (1, 2, or 3).
		/// Increments each time Attack1 cancels into Attack1.
		/// Resets to 1 when any other attack input is used, or when the
		/// current attack ends without a cancel.
		/// </summary>
		private int _lightAttackStep = 1;

		public override void _Ready()
		{
			SetHitboxActive(false);
		}

		/// <summary>Called by CharacterController after _Ready to supply the scene Hitbox node.</summary>
		public void SetHitbox(Area2D hitbox)
		{
			_hitbox = hitbox;
			_hitboxShape = _hitbox.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
			if (_hitboxShape is null && _hitbox.GetChildCount() > 0)
			{
				_hitboxShape = _hitbox.GetChild(0) as CollisionShape2D;
			}

			_baseHitboxTransform = new HitboxTransformData
			{
				AreaPosition = _hitbox.Position,
				AreaScale = _hitbox.Scale,
				ShapePosition = _hitboxShape?.Position ?? Vector2.Zero,
				ShapeScale = _hitboxShape?.Scale ?? Vector2.One,
				IsValid = true
			};

			ApplyHitboxTransform(_currentAttackData);
			SetHitboxActive(false);
		}

		/// <summary>
		/// Called by CharacterController to wire the AnimatedSprite2D for frame-change events.
		/// </summary>
		public void SetSprite(AnimatedSprite2D sprite)
		{
			if (_sprite is not null)
			{
				_sprite.FrameChanged -= OnSpriteFrameChanged;
				_sprite.AnimationFinished -= OnAnimationFinished;
			}
			_sprite = sprite;
			if (_sprite is not null)
			{
				_sprite.FrameChanged += OnSpriteFrameChanged;
				_sprite.AnimationFinished += OnAnimationFinished;
			}
		}

		public void Initialize(CharacterData data)
		{
			_ownerData = data;
			_characterId = data.Id ?? "";
			// Load per-character attack data from CharacterData
			Attack1Data = data.Attack1Data ?? Attack1Data;
			Attack2Data = data.Attack2Data ?? Attack2Data;
			Attack3Data = data.Attack3Data ?? Attack3Data;

			if (Attack1Data is null && Attack2Data is null && Attack3Data is null)
			{
				GD.PushWarning($"CharacterCombat: Character '{data.DisplayName}' has no attack data yet");
			}
		}

		public void SetFacing(int facing)
		{
			if (facing == _facing && _hitbox is not null)
			{
				return;
			}

			_facing = facing;
			ApplyHitboxTransform(_currentAttackData);
		}

		// -----------------------------------------------------------------
		// Cooldown queries
		// -----------------------------------------------------------------
		public float GetCooldownRemaining(AttackInput input) => input switch
		{
			AttackInput.Attack1 => _cooldown1,
			AttackInput.Attack2 => _cooldown2,
			AttackInput.Attack3 => _cooldown3,
			_ => 0f
		};

		public bool IsOnCooldown(AttackInput input) => GetCooldownRemaining(input) > 0f;

		// =================================================================
		// Starting an attack
		// =================================================================

		public bool TryStartAttack(AttackInput input, CharacterEnergy energy)
		{
			if (IsAttacking || _ownerData is null)
			{
				return false;
			}

			if (IsOnCooldown(input))
			{
				return false;
			}

			var attackData = ResolveAttackData(input);
			if (attackData is null)
			{
				GD.PushWarning($"CharacterCombat: Cannot perform attack {input} for '{_ownerData?.DisplayName}': no attack data yet");
				return false;
			}

			if (!string.IsNullOrEmpty(_characterId) && !attackData.IsValidForCharacter(_characterId))
			{
				GD.PushWarning($"CharacterCombat: Attack '{attackData.AttackName}' is restricted to character '{attackData.CharacterId}' and cannot be used by '{_characterId}'.");
				return false;
			}

			if (attackData.EnergyCost > 0f && !energy.TrySpend(attackData.EnergyCost))
			{
				return false;
			}

			BeginAttack(input, attackData);
			return true;
		}

		public bool TryStartCommandMove(ComboMoveData move, CharacterEnergy energy)
		{
			if (IsAttacking || _ownerData is null || move.AttackStats is null)
			{
				return false;
			}

			if (!string.IsNullOrEmpty(_characterId) && !move.AttackStats.IsValidForCharacter(_characterId))
			{
				GD.PushWarning($"CharacterCombat: Command move '{move.MoveName}' is restricted to character '{move.AttackStats.CharacterId}' and cannot be used by '{_characterId}'.");
				return false;
			}

			float energyCost = move.EnergyCost > 0f ? move.EnergyCost : move.AttackStats.EnergyCost;
			if (energyCost > 0f && !energy.TrySpend(energyCost))
			{
				return false;
			}

			_currentCommandMove = move;
			BeginAttack(AttackInput.Command, move.AttackStats, move.AnimationKey);
			return true;
		}

		public bool TryCancelInto(AttackInput input, CharacterEnergy energy, CancelManager cancelMgr)
		{
			if (!IsAttacking || _currentAttackData is null || _ownerData is null)
			{
				return false;
			}

			if (!cancelMgr.CanCancel(_currentAttackData, IsHitboxActive, HasConnected, input))
			{
				return false;
			}

			if (IsOnCooldown(input))
			{
				return false;
			}

			var newAttackData = ResolveAttackData(input, isCancel: true);
			if (newAttackData is null)
			{
				GD.PushWarning($"CharacterCombat: Cannot cancel into {input} for '{_ownerData?.DisplayName}': no attack data yet");
				return false;
			}

			if (!string.IsNullOrEmpty(_characterId) && !newAttackData.IsValidForCharacter(_characterId))
			{
				GD.PushWarning($"CharacterCombat: Cancel target attack '{newAttackData.AttackName}' is restricted to character '{newAttackData.CharacterId}' and cannot be used by '{_characterId}'.");
				return false;
			}

			if (newAttackData.EnergyCost > 0f && !energy.TrySpend(newAttackData.EnergyCost))
			{
				return false;
			}

			SetHitboxActive(false);
			BeginAttack(input, newAttackData);
			return true;
		}

		private void BeginAttack(AttackInput input, AttackData attackData, string? animationKey = null)
		{
			if (input != AttackInput.Command)
			{
				_currentCommandMove = null;
			}

			// --- Light-attack combo string step tracking ---
			if (input == AttackInput.Attack1)
			{
				if (IsAttacking && _currentInput == AttackInput.Attack1)
				{
					_lightAttackStep = Mathf.Min(_lightAttackStep + 1, 3);
				}
				else
				{
					_lightAttackStep = 1;
				}
			}
			else
			{
				_lightAttackStep = 1;
			}

			_currentInput = input;
			_currentAttackData = attackData;
			IsAttacking = true;
			IsHitboxActive = false;
			HasConnected = false;
			_swingSfxFired = false;
			_hitTargetsThisSwing.Clear();

			ApplyHitboxTransform(attackData);
			SetHitboxActive(false);

			string? animKey = animationKey;
			if (string.IsNullOrEmpty(animKey))
			{
				if (!string.IsNullOrEmpty(attackData.SpriteAnimationName) && attackData.SpriteAnimationName != "Default (Auto)")
				{
					animKey = attackData.SpriteAnimationName;
				}
				else
				{
					animKey = AnimationKeyFor(input, _lightAttackStep);
				}
			}

			EmitSignal(SignalName.AttackStarted, animKey);
			if (attackData.SfxOnStart is not null)
			{
				EmitSignal(SignalName.AttackStartSfx, attackData.SfxOnStart);
			}
		}

		// =================================================================
		// Animation-frame-driven hitbox activation
		// =================================================================

		/// <summary>
		/// Called every time the AnimatedSprite2D advances to a new frame.
		/// Activates or deactivates the hitbox based on AttackData.HitboxStartFrame
		/// and AttackData.HitboxDuration.
		/// </summary>
		private void OnSpriteFrameChanged()
		{
			if (!IsAttacking || _currentAttackData is null || _sprite is null)
			{
				return;
			}

			int frame = _sprite.Frame;
			bool shouldBeActive = _currentAttackData.IsHitboxActiveOnFrame(frame);

			if (shouldBeActive && !IsHitboxActive)
			{
				// Hitbox just turned on — fire swing SFX once
				if (!_swingSfxFired)
				{
					_swingSfxFired = true;
					if (_currentCommandMove?.ProjectileScene is not null)
					{
						EmitSignal(SignalName.ProjectileSpawnRequested);
					}
					else
					{
						EmitSignal(SignalName.AttackSwing, (AudioStream)(_currentAttackData?.SfxOnSwing!));
					}
				}
			}

			SetHitboxActive(shouldBeActive);
		}

		/// <summary>
		/// Called when the attack animation finishes playing.
		/// Ends the attack, applies cooldown, and resets state.
		/// </summary>
		private void OnAnimationFinished()
		{
			if (!IsAttacking || _currentAttackData is null)
			{
				return;
			}

			SetHitboxActive(false);
			SetCooldown(_currentInput, _currentAttackData.Cooldown);

			// Natural end of attack (no cancel) — reset light-attack string.
			_lightAttackStep = 1;

			IsAttacking = false;
			IsHitboxActive = false;
			_currentAttackData = null;
			_currentCommandMove = null;
			ApplyHitboxTransform(null);
			EmitSignal(SignalName.AttackEnded);
		}

		// =================================================================
		// Cooldown timer tick (runs every physics frame)
		// =================================================================

		public override void _PhysicsProcess(double delta)
		{
			float dt = (float)delta;
			if (_cooldown1 > 0f) _cooldown1 = Mathf.Max(0f, _cooldown1 - dt);
			if (_cooldown2 > 0f) _cooldown2 = Mathf.Max(0f, _cooldown2 - dt);
			if (_cooldown3 > 0f) _cooldown3 = Mathf.Max(0f, _cooldown3 - dt);
		}

		private void SetCooldown(AttackInput input, float duration)
		{
			switch (input)
			{
				case AttackInput.Attack1: _cooldown1 = duration; break;
				case AttackInput.Attack2: _cooldown2 = duration; break;
				case AttackInput.Attack3: _cooldown3 = duration; break;
			}
		}

		// =================================================================
		// Hit detection
		// =================================================================

		public void CheckHit(Area2D opponentHurtbox)
		{
			if (!IsAttacking || !IsHitboxActive || _hitbox is null || _currentAttackData is null || _ownerData is null)
			{
				return;
			}

			if (_hitTargetsThisSwing.Contains(opponentHurtbox.GetInstanceId()))
			{
				return;
			}

			if (!_hitbox.OverlapsArea(opponentHurtbox))
			{
				return;
			}

			_hitTargetsThisSwing.Add(opponentHurtbox.GetInstanceId());
			HasConnected = true;

			EmitSignal(SignalName.AttackHit, opponentHurtbox, _currentAttackData.Damage,
				_currentAttackData.Knockback, _currentAttackData.Hitstun,
				_currentAttackData.EnergyGainedOnHit, _facing, (int)_currentInput);
		}

		// =================================================================
		// Resolution & helpers
		// =================================================================

		private AttackData? ResolveAttackData(AttackInput input, bool isCancel = false)
		{
			var baseData = input switch
			{
				AttackInput.Attack1 => Attack1Data,
				AttackInput.Attack2 => Attack2Data,
				AttackInput.Attack3 => Attack3Data,
				AttackInput.Command => null,
				_ => null
			};

			if (baseData is null)
			{
				if (input != AttackInput.Command)
				{
					GD.PushWarning($"CharacterCombat: {input} is unassigned for '{_ownerData?.DisplayName}': no attack data yet");
				}
				return null;
			}

			// If this move has custom per-step AttackData configured in StringSteps,
			// resolve the step-specific resource for the current or next string step.
			if (input == AttackInput.Attack1 && baseData.StringSteps.Length > 0)
			{
				int targetStep = (isCancel && _currentInput == AttackInput.Attack1)
					? Mathf.Min(_lightAttackStep + 1, 3)
					: (isCancel ? 1 : _lightAttackStep);

				int stepIndex = Mathf.Clamp(targetStep - 1, 0, baseData.StringSteps.Length - 1);
				if (baseData.StringSteps[stepIndex] is AttackData stepData)
				{
					return stepData;
				}
			}

			return baseData;
		}

		private static string AnimationKeyFor(AttackInput input, int lightStep = 1) => input switch
		{
			AttackInput.Attack1 => $"attack1_{lightStep}",
			AttackInput.Attack2 => "attack2",
			AttackInput.Attack3 => "attack3",
			AttackInput.Command => "attack1",
			_ => "idle"
		};

		private void SetHitboxActive(bool active)
		{
			IsHitboxActive = active;
			if (_hitbox is not null) _hitbox.Monitoring = active;
		}

		/// <summary>
		/// Applies the character scene's stored base hitbox transform, combined with
		/// optional attack-specific offsets and mirroring based on facing direction.
		/// </summary>
		public void ApplyHitboxTransform(AttackData? attackData = null)
		{
			if (_hitbox is null || !_baseHitboxTransform.IsValid) return;

			Vector2 offset = attackData?.HitboxOffset ?? Vector2.Zero;
			Vector2 scaleMult = attackData?.HitboxScaleMultiplier ?? Vector2.One;

			float facingMult = _facing;

			Vector2 baseAreaPos = _baseHitboxTransform.AreaPosition;
			_hitbox.Position = new Vector2(
				(baseAreaPos.X + offset.X) * facingMult,
				baseAreaPos.Y + offset.Y
			);
			_hitbox.Scale = _baseHitboxTransform.AreaScale * scaleMult;

			if (_hitboxShape is not null)
			{
				Vector2 baseShapePos = _baseHitboxTransform.ShapePosition;
				_hitboxShape.Position = new Vector2(
					baseShapePos.X * facingMult,
					baseShapePos.Y
				);
				_hitboxShape.Scale = _baseHitboxTransform.ShapeScale;
			}
		}

		public void MarkConnected()
		{
			HasConnected = true;
		}

		public void CancelAttack()
		{
			IsAttacking = false;
			IsHitboxActive = false;
			_currentAttackData = null;
			_currentCommandMove = null;
			HasConnected = false;
			_lightAttackStep = 1;
			_swingSfxFired = false;
			ApplyHitboxTransform(null);
			SetHitboxActive(false);
		}

		public void ResetCooldowns()
		{
			_cooldown1 = 0f;
			_cooldown2 = 0f;
			_cooldown3 = 0f;
		}
	}
}
