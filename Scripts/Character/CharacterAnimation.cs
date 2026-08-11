using Godot;
namespace FosterFight.CharacterSystem
{
	public enum CharacterState
	{
		Idle,
		Walk,
		Jump,
		Run,
		Attack1,
		Attack2,
		Attack3,
		Hurt,
		KO,
		Block
	}
	/// <summary>
	/// Wraps an AnimatedSprite2D and translates high-level character state
	/// into concrete animation playback. Reads the hand-authored SpriteFrames
	/// and track-name mapping from CharacterData so no character-specific
	/// strings or slicing logic live in code.
	///
	/// Animation tracks expected in SpriteFrames:
	///   idle, walk, jump, run, attack1, attack2, attack3, hurt, dead
	/// </summary>
	public partial class CharacterAnimation : Node
	{
		[Signal] public delegate void AnimationFinishedEventHandler(string animationKey);
		[Export] public NodePath SpritePath { get; set; } = "";
		private AnimatedSprite2D? _sprite;
		private CharacterData? _data;
		private CharacterState _currentState = CharacterState.Idle;
		private bool _lockedUntilFinished;

		/// <summary>The underlying AnimatedSprite2D — exposed for signal wiring (e.g., FrameChanged).</summary>
		public AnimatedSprite2D? Sprite => _sprite;
		public override void _Ready()
		{
			if (!SpritePath.IsEmpty)
			{
				_sprite = GetNodeOrNull<AnimatedSprite2D>(SpritePath);
			}
			if (_sprite is not null)
			{
				_sprite.AnimationFinished += OnSpriteAnimationFinished;
			}
		}
		public void Initialize(CharacterData data)
		{
			_data = data;
			if (_sprite is not null && data.Frames is not null)
			{
				// Stop any running animation BEFORE swapping SpriteFrames.
				// Godot's AnimatedSprite2D internally calls set_animation("") when
				// SpriteFrames is reassigned, which throws "no animation named ''"
				// if a valid SpriteFrames is already assigned.
				_sprite.Stop();
				_sprite.SpriteFrames = data.Frames;
				_lockedUntilFinished = false;
				PlayState(CharacterState.Idle);
			}
		}
		public void SetFacing(int direction)
		{
			if (_sprite is not null)
			{
				_sprite.FlipH = direction < 0;
			}
		}
		public void SetSpeedScale(float speedScale)
		{
			if (_sprite is not null)
			{
				_sprite.SpeedScale = Mathf.Max(0.1f, speedScale);
			}
		}

		public void FreezeAnimation()
		{
			if (_sprite is not null)
			{
				_sprite.Pause();
			}
		}

		public void UnfreezeAnimation()
		{
			if (_sprite is not null)
			{
				_sprite.Play();
			}
		}

		/// <summary>
		/// Plays a custom animation key from CharacterData.AnimationNames.
		/// Used by command combos (e.g. "combo_jk") and by attacks driven
		/// directly by AttackData.SpriteAnimationName.
		///
		/// If customFrames is supplied (from AttackData.CustomSpriteFrames),
		/// the sprite temporarily swaps onto it to play the track. If the
		/// track isn't found on customFrames, falls back to the character's
		/// shared Frames before giving up.
		/// </summary>
		public bool TryPlayAnimationKey(string key, float speedScale = 1.0f, SpriteFrames? customFrames = null)
		{
			if (_sprite is null || _data is null || _sprite.SpriteFrames is null)
			{
				return false;
			}

			ApplySpriteFrames(customFrames);

			string rawName = _data.GetAnimationName(key);
			string? resolved = ResolveExistingAnimationName(rawName);

			// If a custom sheet was supplied but doesn't contain this track,
			// fall back to the character's shared frames before giving up.
			if (resolved is null && customFrames is not null)
			{
				ApplySpriteFrames(null);
				resolved = ResolveExistingAnimationName(rawName);
			}

			if (resolved is null)
			{
				return false;
			}

			_lockedUntilFinished = true;
			_currentState = CharacterState.Attack1;
			_sprite.SpeedScale = Mathf.Max(0.1f, speedScale);
			_sprite.Play(resolved);
			return true;
		}
		/// <summary>
		/// Requests a state change. Looping states (Idle/Walk/Jump/Run) can
		/// be interrupted freely; one-shot states (attacks/KO/Hurt) play to
		/// completion and ignore further requests until AnimationFinished.
		/// KO and Hurt break the lock — e.g. getting hit interrupts an attack.
		/// </summary>
		public void PlayState(CharacterState state)
		{
			if (_sprite is null || _data is null || _sprite.SpriteFrames is null)
			{
				return;
			}
			bool canBreakLock = state == CharacterState.KO || state == CharacterState.Hurt;
			if (_lockedUntilFinished && !canBreakLock)
			{
				return;
			}
			if (state == _currentState && IsLoopingState(state))
			{
				return;
			}

			// Idle/Walk/Jump/Run/Hurt/KO always play from the character's shared
			// Frames — only an in-progress attack may deviate onto an AttackData's
			// CustomSpriteFrames. This guarantees a swapped-in custom sheet from a
			// previous attack never bleeds into the next non-attack state.
			bool isAttackState = state is CharacterState.Attack1 or CharacterState.Attack2 or CharacterState.Attack3;
			if (!isAttackState)
			{
				ApplySpriteFrames(null);
			}

			_currentState = state;
			_lockedUntilFinished = !IsLoopingState(state);
			if (IsLoopingState(state))
			{
				_sprite.SpeedScale = 1.0f;
			}
			string key = StateToAnimationKey(state);
			string rawName = _data.GetAnimationName(key);
			string? resolved = ResolveExistingAnimationName(rawName);
			if (resolved is not null)
			{
				if (state == CharacterState.Block && _sprite.SpriteFrames is not null)
				{
					_sprite.SpriteFrames.SetAnimationLoopMode(resolved, Godot.SpriteFrames.LoopMode.None);
				}
				_sprite.Play(resolved);
			}
		}

		/// <summary>
		/// Swaps the sprite onto customFrames, or back onto the character's
		/// shared Frames when null. No-op if already on the target sheet.
		/// Stops playback first — AnimatedSprite2D calls set_animation("")
		/// internally when SpriteFrames is reassigned, which throws if a
		/// valid SpriteFrames is already set.
		/// </summary>
		private void ApplySpriteFrames(SpriteFrames? customFrames)
		{
			if (_sprite is null || _data?.Frames is null)
			{
				return;
			}

			SpriteFrames target = customFrames ?? _data.Frames;
			if (_sprite.SpriteFrames != target)
			{
				_sprite.Stop();
				_sprite.SpriteFrames = target;
			}
		}

		private string? ResolveExistingAnimationName(string name)
		{
			if (string.IsNullOrWhiteSpace(name) || _sprite?.SpriteFrames is null) return null;

			if (_sprite.SpriteFrames.HasAnimation(name))
			{
				return name;
			}

			// Try matching attack3 <-> attack_3, attack2 <-> attack_2, attack1 <-> attack_1
			string altName = name.Contains('_')
				? name.Replace("_", "")
				: (name.StartsWith("attack") && name.Length > 6 ? name.Insert(6, "_") : name);

			if (_sprite.SpriteFrames.HasAnimation(altName))
			{
				return altName;
			}

			return null;
		}
		private void OnSpriteAnimationFinished()
		{
			_lockedUntilFinished = false;
			if (_sprite is not null)
			{
				_sprite.SpeedScale = 1.0f;
			}

			if (_currentState == CharacterState.Block)
			{
				if (_sprite is not null && _sprite.SpriteFrames is not null && !string.IsNullOrEmpty(_sprite.Animation))
				{
					int frameCount = _sprite.SpriteFrames.GetFrameCount(_sprite.Animation);
					if (frameCount > 0)
					{
						_sprite.Frame = frameCount - 1;
					}
					_sprite.Pause();
				}
				return;
			}

			EmitSignal(SignalName.AnimationFinished, StateToAnimationKey(_currentState));
			if (_currentState != CharacterState.KO)
			{
				PlayState(CharacterState.Idle);
			}
		}
		private static bool IsLoopingState(CharacterState state) =>
			state is CharacterState.Idle or CharacterState.Walk or CharacterState.Jump or CharacterState.Run or CharacterState.Block;

		private static string StateToAnimationKey(CharacterState state) => state switch
		{
			CharacterState.Idle    => "idle",
			CharacterState.Walk    => "walk",
			CharacterState.Jump    => "jump",
			CharacterState.Run     => "run",
			CharacterState.Attack1 => "attack1",
			CharacterState.Attack2 => "attack2",
			CharacterState.Attack3 => "attack3",
			CharacterState.Hurt    => "hurt",
			CharacterState.KO      => "dead",
			CharacterState.Block   => "shield",
			_                      => "idle"
		};
	}
}
