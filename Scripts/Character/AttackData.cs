using Godot;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// What happens to the defender when this attack connects.
	/// </summary>
	public enum HitEffect
	{
		/// <summary>Normal hitstun — defender stumbles back.</summary>
		Normal,
		/// <summary>Launches the defender into the air (e.g. uppercut).</summary>
		Airborne,
		/// <summary>Defender is frozen in place (stagger).</summary>
		Stun,
		/// <summary>Defender crumples slowly to the ground.</summary>
		Crumple,
		/// <summary>Defender bounces off the stage wall.</summary>
		WallBounce
	}

	/// <summary>
	/// Functional category of the attack — used internally for combo logic.
	/// </summary>
	public enum AttackType
	{
		/// <summary>Standard melee hit (punch, kick, slash).</summary>
		Melee,
		/// <summary>Projectile or ranged attack.</summary>
		Ranged,
		/// <summary>Launches the opponent into the air.</summary>
		AirborneLaunch,
		/// <summary>Stuns the opponent in place briefly.</summary>
		StunStagger,
		/// <summary>Slow, heavy hit that ends combos.</summary>
		HeavyFinisher
	}

	/// <summary>
	/// Data resource describing a single attack move.
	///
	/// Configure timing via HitboxStartFrame + HitboxDuration (animation frame indices).
	/// The attack's total duration is determined by the animation length — no frame
	/// counters needed.  All frame indices match what you see in the SpriteFrames editor
	/// (0-indexed), so AttackSpeed only affects visual speed — not when the hitbox fires.
	/// </summary>
	[GlobalClass]
	public partial class AttackData : Resource
	{
		// -----------------------------------------------------------------
		// Identity
		// -----------------------------------------------------------------
		[ExportGroup("Identity")]

		/// <summary>Display name for this attack (used in debug and editor).</summary>
		[Export] public string AttackName { get; set; } = "Attack";

		/// <summary>
		/// Optional character ownership lock.
		/// Leave empty ("") to allow any character to use this attack.
		/// Set to a character Id (e.g. "character1") to restrict it.
		/// </summary>
		[Export] public string CharacterId { get; set; } = "";

		/// <summary>Functional category of this attack.</summary>
		[Export] public AttackType Type { get; set; } = AttackType.Melee;

		/// <summary>
		/// Returns true if this attack can be used by the given character.
		/// Universal (empty CharacterId) attacks always return true.
		/// </summary>
		public bool IsValidForCharacter(string characterId)
		{
			if (string.IsNullOrEmpty(CharacterId)) return true;
			return string.Equals(CharacterId, characterId, System.StringComparison.OrdinalIgnoreCase);
		}

		// -----------------------------------------------------------------
		// Animation
		// -----------------------------------------------------------------
		[ExportGroup("Animation")]

		/// <summary>
		/// The animation track name in SpriteFrames to play when this attack starts.
		/// Leave empty to auto-pick the attack slot animation (attack1, attack2, attack3).
		/// </summary>
		[Export] public string SpriteAnimationName { get; set; } = "";

		/// <summary>
		/// Optional custom SpriteFrames sheet for this specific attack.
		/// Leave null to use the character's shared animation sheet.
		/// </summary>
		[Export] public SpriteFrames? CustomSpriteFrames { get; set; }

		/// <summary>
		/// Animation playback speed multiplier.
		/// 1.0 = normal speed, 1.5 = 50% faster, 0.5 = half speed.
		/// The hitbox still activates on the correct visual frame regardless of speed.
		/// </summary>
		[Export] public float AttackSpeed { get; set; } = 1.0f;

		// -----------------------------------------------------------------
		// Hitbox Activation  (animation frame indices — 0-indexed)
		// -----------------------------------------------------------------
		[ExportGroup("Hitbox Activation")]

		/// <summary>
		/// The animation frame index (0-indexed) when the hitbox turns ON.
		/// Example: 2 means the hitbox activates on the 3rd frame of the animation.
		/// </summary>
		[Export] public int HitboxStartFrame { get; set; } = 2;

		/// <summary>
		/// How many animation frames the hitbox stays active after HitboxStartFrame.
		/// Example: 2 means hitbox is ON for frames HitboxStartFrame and HitboxStartFrame+1.
		/// </summary>
		[Export] public int HitboxDuration { get; set; } = 2;

		/// <summary>
		/// Optional position offset added to the character's base hitbox position during this attack.
		/// </summary>
		[Export] public Vector2 HitboxOffset { get; set; } = Vector2.Zero;

		/// <summary>
		/// Optional scale multiplier applied to the character's base hitbox size during this attack.
		/// </summary>
		[Export] public Vector2 HitboxScaleMultiplier { get; set; } = Vector2.One;

		/// <summary>
		/// Returns true if the given animation frame index should have the hitbox active.
		/// </summary>
		public bool IsHitboxActiveOnFrame(int frame)
		{
			return frame >= HitboxStartFrame && frame < HitboxStartFrame + HitboxDuration;
		}

		// -----------------------------------------------------------------
		// Audio — sound effects for attack execution
		// -----------------------------------------------------------------
		[ExportGroup("Audio")]

		/// <summary>Optional sound effect played the moment this attack starts (frame 0 / wind-up sound, e.g. grunt or charge audio).</summary>
		[Export] public AudioStream? SfxOnStart { get; set; }

		/// <summary>Sound effect played when the hitbox activates.</summary>
		[Export] public AudioStream? SfxOnSwing { get; set; }

		// -----------------------------------------------------------------
		// Damage — what happens to the opponent on hit
		// -----------------------------------------------------------------
		[ExportGroup("Damage")]

		/// <summary>How much HP the opponent loses on hit.</summary>
		[Export] public float Damage { get; set; } = 40f;

		/// <summary>How far the opponent gets pushed back horizontally on hit.</summary>
		[Export] public float Knockback { get; set; } = 120f;

		/// <summary>
		/// How long (in seconds) the opponent cannot move or act after being hit.
		/// Example: 0.5 = half a second of hitstun.
		/// </summary>
		[Export] public float Hitstun { get; set; } = 0.3f;

		/// <summary>
		/// Optional launch force applied on hit (for uppercuts / launchers).
		/// X = horizontal push (multiplied by attacker facing), Y = vertical push (negative = up).
		/// Leave at (0, 0) for a grounded hit with no launch.
		/// </summary>
		[Export] public Vector2 LaunchForce { get; set; } = Vector2.Zero;

		/// <summary>What type of reaction the defender shows on hit.</summary>
		[Export] public HitEffect Effect { get; set; } = HitEffect.Normal;

		// -----------------------------------------------------------------
		// Combat
		// -----------------------------------------------------------------
		[ExportGroup("Combat")]

		/// <summary>
		/// Seconds before this attack can be used again after it ends.
		/// </summary>
		[Export] public float Cooldown { get; set; } = 0.5f;

		/// <summary>Energy bar cost to perform this attack (0 = free).</summary>
		[Export] public float EnergyCost { get; set; } = 0f;

		/// <summary>Energy gained by the attacker when this attack connects.</summary>
		[Export] public float EnergyGainedOnHit { get; set; } = 6f;

		/// <summary>
		/// If true, the attacker can immediately chain into another attack
		/// after this one connects (hits the opponent).
		/// </summary>
		[Export] public bool CanCancelAfterHit { get; set; } = false;

		/// <summary>
		/// Which other attacks this move can chain into (by attack slot number: 0=Attack1, 1=Attack2, 2=Attack3).
		/// Only applies when CanCancelAfterHit is true.
		/// </summary>
		[Export] public int[] AllowedCancelTargets { get; set; } = System.Array.Empty<int>();

		/// <summary>
		/// Returns true if this move can chain into the given attack input.
		/// </summary>
		public bool IsCancelTargetAllowed(AttackInput input)
		{
			int value = (int)input;
			foreach (int allowed in AllowedCancelTargets)
			{
				if (allowed == value) return true;
			}
			return false;
		}

		/// <summary>
		/// Enables Attack1 → Attack1 → Attack1 chaining (combo strings).
		/// When true, pressing Attack1 after it connects continues the combo string.
		/// </summary>
		[Export] public bool LightAttackStringCancel { get; set; } = false;

		/// <summary>
		/// Optional per-step data for multi-hit combo strings.
		/// Element 0 = first hit, Element 1 = second hit, Element 2 = third hit.
		/// Leave empty to reuse this AttackData for all steps.
		/// </summary>
		[Export] public AttackData[] StringSteps { get; set; } = System.Array.Empty<AttackData>();

		// -----------------------------------------------------------------
		// Backward-compat alias
		// -----------------------------------------------------------------
		public string AnimationName
		{
			get => SpriteAnimationName;
			set => SpriteAnimationName = value;
		}

		/// <summary>True if this move has any cancel route configured.</summary>
		public bool HasCancelWindow => CanCancelAfterHit &&
			(AllowedCancelTargets.Length > 0 || LightAttackStringCancel);
	}
}
