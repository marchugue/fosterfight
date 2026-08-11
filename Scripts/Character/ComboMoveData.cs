using Godot;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// Plug-and-play command combo definition. Drop a .tres in
	/// Resources/Combos/ (or assign on a ComboMoveSet) with an input
	/// sequence, animation key, and attack stats.
	///
	/// Example InputSequence values:
	///   "j+k"        — light kick + heavy kick together
	///   "lp>lp>hk"   — three-step chain
	/// </summary>
	[GlobalClass]
	public partial class ComboMoveData : Resource
	{
		[Export] public string MoveName { get; set; } = "Command Move";

		/// <summary>
		/// Input pattern using token aliases (see ComboInputParser).
		/// Use "+" or "," for same-frame inputs and "&gt;" for sequential steps.
		/// </summary>
		[Export] public string InputSequence { get; set; } = "j+k";

		/// <summary>
		/// Logical animation key resolved through CharacterData.AnimationNames.
		/// Add a track like "combo_jk" in the character SpriteFrames and map it here.
		/// </summary>
		[Export] public string AnimationKey { get; set; } = "special";

		/// <summary>Frame data, damage, knockback, hitstun, etc.</summary>
		[Export] public AttackData? AttackStats { get; set; }

		[Export] public float EnergyCost { get; set; } = 0f;

		/// <summary>How many steps this move adds toward knockdown when it hits.</summary>
		[Export] public int KnockdownMeterGain { get; set; } = 2;

		/// <summary>
		/// If set, this move spawns a projectile during the Active phase
		/// instead of using the character's body-attached hitbox.
		/// The projectile carries the AttackStats for damage/hitstun/etc.
		/// </summary>
		[Export] public PackedScene? ProjectileScene { get; set; }

		/// <summary>
		/// Speed override for the spawned projectile (pixels/sec).
		/// 0 = use the projectile scene's default speed.
		/// </summary>
		[Export] public float ProjectileSpeed { get; set; } = 0f;
	}
}
