using Godot;

namespace FosterFight.Utilities
{
	/// <summary>
	/// Central repository for magic numbers, scene paths, and input action names.
	/// Nothing outside this file should hard-code these values.
	/// </summary>
	public static class Constants
	{
		// ---------------------------------------------------------------
		// Scene paths
		// ---------------------------------------------------------------
		public static class Scenes
		{
			public const string MainMenu = "res://Scenes/MainMenu.tscn";
			public const string ProgramSelect = "res://Scenes/ProgramSelect.tscn";
			public const string NameEntry = "res://Scenes/NameEntry.tscn";
			public const string CharacterSelect = "res://Scenes/CharacterSelect.tscn";
			public const string Battle = "res://Scenes/Battle.tscn";
			public const string Result = "res://Scenes/Result.tscn";
			public const string Leaderboard = "res://Scenes/Leaderboard.tscn";
			public const string CharacterComponent = "res://Scenes/Components/Character.tscn";
			public const string Character1Component = "res://Scenes/Components/Character1.tscn";
			public const string Character2Component = "res://Scenes/Components/Character2.tscn";
			public const string Character3Component = "res://Scenes/Components/Character3.tscn";
			public const string Character4Component = "res://Scenes/Components/Character4.tscn";
			public const string HealthBarComponent = "res://Scenes/Components/HealthBar.tscn";
			public const string TimerComponent = "res://Scenes/Components/Timer.tscn";
		}

		// ---------------------------------------------------------------
		// Input action names (must match project.godot [input] section)
		// ---------------------------------------------------------------
		public static class Actions
		{
			/// <summary>WASD + JKL attack cluster.</summary>
			public static class PlayerOne
			{
				public const string MoveLeft = "move_left";
				public const string MoveRight = "move_right";
				public const string Jump = "jump";
				public const string Crouch = "crouch";
				public const string Attack1 = "attack1";
				public const string Attack2 = "attack2";
				public const string Attack3 = "attack3";
			}

			/// <summary>Arrow keys + 4/5/6 number key attack cluster (laptop-friendly).</summary>
			public static class PlayerTwo
			{
				public const string MoveLeft = "move_left_p2";
				public const string MoveRight = "move_right_p2";
				public const string Jump = "jump_p2";
				public const string Crouch = "crouch_p2";
				public const string Attack1 = "attack1_p2";
				public const string Attack2 = "attack2_p2";
				public const string Attack3 = "attack3_p2";
			}

			// Shared across both players.
			public const string Pause = "pause";
		}

		// ---------------------------------------------------------------
		// Controller / joypad
		// ---------------------------------------------------------------
		public static class Controllers
		{
			/// <summary>
			/// Analog stick dead-zone used by Godot's InputMap action events.
			/// Matches the per-action deadzone defined in project.godot (0.2).
			/// </summary>
			public const float AxisDeadzone = 0.2f;

			/// <summary>
			/// Threshold for treating an analog axis as "fully pressed" when
			/// used for dash double-tap detection (MoveLeftJustPressed / MoveRightJustPressed).
			/// </summary>
			public const float AxisDashThreshold = 0.5f;

			// Button layout (XInput / PlayStation):
			//   Bottom = A / Cross    → Attack 1 (light)
			//   Right  = B / Circle   → Attack 2 (medium)
			//   Left   = X / Square   → Attack 3 (heavy)
			//   Top    = Y / Triangle → Jump
			//   Start                 → Pause
			//   Left Stick + D-Pad    → Movement
		}

		// ---------------------------------------------------------------
		// Physics / movement tuning
		// ---------------------------------------------------------------
		public static class Physics
		{
			public const float DefaultGravity = 980f;
			public const float MaxFallSpeed = 1600f;
			public const float GroundSnapDistance = 4f;
			public const float KnockbackFriction = 900f;

			public const uint GroundLayer = 1;
			public const uint PlayerLayer = 2;
			public const uint GroundCollisionMask = 1;
			public const uint PlayerCollisionMask = 3;

			// ---- Guilty Gear-style variable gravity curve ----
			/// <summary>Gravity multiplier while rising (velY &lt; 0 and not near apex).</summary>
			public const float RisingGravityScale = 1.10f;
			/// <summary>Gravity multiplier near the apex of a jump (|velY| &lt; ApexThreshold).</summary>
			public const float ApexGravityScale = 0.90f;
			/// <summary>Absolute vertical speed below which apex gravity applies.</summary>
			public const float ApexThreshold = 100f;
			/// <summary>Gravity multiplier while falling (velY &gt; 0).</summary>
			public const float FallGravityScale = 1.55f;
			/// <summary>Gravity multiplier when falling fast (velY &gt; LateFallThreshold). Feels weighty near landing.</summary>
			public const float LateFallGravityScale = 2.00f;
			/// <summary>Vertical speed above which late-fall gravity kicks in.</summary>
			public const float LateFallThreshold = 800f;

			// ---- Ground acceleration / deceleration ----
			/// <summary>Acceleration (px/s²) when starting or continuing ground movement.</summary>
			public const float GroundAccel = 2400f;
			/// <summary>Deceleration (px/s²) applied when no horizontal input is held (ground).</summary>
			public const float GroundFriction = 3200f;
			/// <summary>Extra acceleration applied during a direction reversal on the ground for a snappy turnaround feel.</summary>
			public const float TurnaroundBoost = 3600f;

			// ---- Air control ----
			/// <summary>Acceleration (px/s²) when steering in the air. Lower than ground for fighting-game feel.</summary>
			public const float AirAccel = 1400f;
			/// <summary>Deceleration (px/s²) when no input is held while airborne.</summary>
			public const float AirFriction = 500f;

			// ---- Landing momentum ----
			/// <summary>Fraction of horizontal velocity retained on landing (0 = dead stop, 1 = full momentum).</summary>
			public const float LandingMomentumKeep = 0.65f;

			// ---- Player-to-player collision separation ----
			/// <summary>Minimum distance (px) between character centers before soft pushback kicks in.</summary>
			public const float PlayerPushSeparation = 28f;
			/// <summary>Speed (px/s) at which overlapping fighters are pushed apart per frame.</summary>
			public const float PlayerPushForce = 1200f;
			/// <summary>Margin (px) from stage edge within which a fighter is considered "cornered".</summary>
			public const float CornerMargin = 8f;
		}

		// ---------------------------------------------------------------
		// Combat tuning
		// ---------------------------------------------------------------
		public static class Combat
		{
			public const float LightAttackKnockback = 120f;
			public const float HeavyAttackKnockback = 220f;
			public const float SpecialAttackKnockback = 320f;

			public const float HitStunLight = 0.20f;
			public const float HitStunHeavy = 0.35f;
			public const float HitStunSpecial = 0.55f;

			public const float ComboWindowSeconds = 1.2f;
			public const int ComboDropThreshold = 1;

			public const float EnergyPerLightHitDealt = 6f;
			public const float EnergyPerHeavyHitDealt = 10f;
			public const float EnergyPerHitTaken = 4f;
			public const float SpecialAttackEnergyCost = 50f;
			public const float MaxEnergy = 100f;
			
			public const float MinHurtKnockback = 60f;      // floor applied to every hit, even 0-knockback attacks
			public const float KnockdownStunSeconds = 1.0f; // grounded time after a flying knockdown lands
			public const float KnockdownKnockback = 260f;
			public const float KnockdownLaunchVelocity = -520f; // upward impulse on knockdown (negative Y)
			public const float KnockdownMeterWindowSeconds = 1.2f; // meter resets if no hit within this window
			public const int KnockdownMeterMax = 6;         // 6 light hits or 3 heavy hits (heavy = +2)
			public const int KnockdownMeterLightGain = 1;
			public const int KnockdownMeterHeavyGain = 2;
			public const float StandupSeconds = 0.5f;

			// --- Blocking / Defense ---
			/// <summary>Fraction of damage taken when successfully blocking an attack (80% reduction).</summary>
			public const float BlockDamageMultiplier = 0.20f;
			/// <summary>Knockback multiplier applied when blocking an attack.</summary>
			public const float BlockKnockbackMultiplier = 0.60f;
			/// <summary>Blockstun duration in seconds when blocking an attack.</summary>
			public const float BlockStunSeconds = 0.15f;

			/// <summary>Time window to complete the next step of a sequential command combo.</summary>
			public const float CommandComboSequenceSeconds = 0.45f;

			/// <summary>
			/// Input buffer for chord combos (e.g. j then k within this window).
			/// Single buttons held in the buffer fire as normal attacks after it expires.
			/// </summary>
			public const float CommandComboInputBufferSeconds = 0.18f;

			// --- Frame-Based Combo System ---
			// These constants drive the Guilty-Gear-style cancel/combo mechanics.
			// Hitstun deterioration makes long combos progressively harder by
			// reducing the applied hitstun on each successive hit. Gravity
			// scaling pulls juggled opponents down faster as the combo extends.

			/// <summary>Expected fixed timestep rate. All frame counts assume this.</summary>
			public const int PhysicsFPS = 60;

			/// <summary>
			/// Per-hit multiplier for hitstun deterioration.
			/// Effective hitstun = base * (this ^ (comboCount - 1)).
			/// At 0.85, hit 5 of a combo gets ~52 % of the original hitstun.
			/// </summary>
			public const float HitstunDeteriorationBase = 0.85f;

			/// <summary>
			/// Additional gravity multiplier applied per combo hit while the
			/// defender is airborne (juggle state).  Makes juggle combos
			/// require faster, tighter timing as they extend.
			/// </summary>
			public const float GravityScalePerComboHit = 0.12f;

			/// <summary>Hard cap on gravity scaling so combos don't become instant-fall.</summary>
			public const float MaxComboGravityScale = 2.5f;

			/// <summary>
			/// Minimum hitstun frames that deterioration cannot reduce below.
			/// Prevents hitstun from hitting zero and making combos impossible.
			/// </summary>
			public const int MinHitstunFrames = 3;

			// --- HitEffect Physics ---

			/// <summary>Gravity multiplier applied during Crumple state (slow fall).</summary>
			public const float CrumpleGravityScale = 0.3f;
			/// <summary>Hitstun multiplier for Stun-type hits (extended stagger).</summary>
			public const float StunHitstunMultiplier = 1.5f;
			/// <summary>Horizontal velocity multiplier for wall bounce (inverts and scales).</summary>
			public const float WallBounceVelocityMultiplier = -0.7f;
			/// <summary>Vertical launch on wall bounce (negative = up).</summary>
			public const float WallBounceLaunchY = -400f;
			/// <summary>Distance from stage edge to trigger wall bounce.</summary>
			public const float WallBounceProximity = 60f;
		}
		public static class Movement
		{
			public const float DashSpeed = 720f;
			public const float AirDashSpeed = 800f;
			public const float DashDurationSeconds = 0.22f;
			public const float DashCooldownSeconds = 0.35f;
			public const float DashTapWindowSeconds = 0.25f;
			public const float DashTrailSpawnInterval = 0.014f;
			public const float DashTrailFadeSeconds = 0.42f;
			public const float DashTrailStartAlpha = 0.88f;
			public const float DashTrailPostSeconds = 0.12f;

			// ---- Dash burst + post-dash momentum ----
			/// <summary>Speed boost multiplier applied on the first frame of a dash burst. Makes the start feel snappy.</summary>
			public const float DashBurstMultiplier = 1.15f;
			/// <summary>Deceleration (px/s²) used to bleed off dash speed after a dash ends, instead of snapping to walk speed.</summary>
			public const float PostDashFriction = 1800f;
			/// <summary>Seconds during which PostDashFriction is applied after a dash ends.</summary>
			public const float PostDashDuration = 0.12f;
		}

		// ---------------------------------------------------------------
		// Match / round tuning
		// ---------------------------------------------------------------
		public static class Match
		{
			public const int RoundsToWinMatch = 2; // Best of 3
			public const int MaxRoundsInMatch = 3;
			public const float RoundTimeSeconds = 99f;
			public const float RoundEndDelaySeconds = 3f;
			public const float KoPauseSeconds = 3f;
			public const float IntroPlayerFocusSeconds = 2f;
			public const float IntroFightCallSeconds = 1f;
			public const float RoundOverlaySeconds = 2f;
		}

		// ---------------------------------------------------------------
		// Database
		// ---------------------------------------------------------------
		public static class Database
		{
			// Relative to the OS user data directory (Godot's "user://"), so the
			// database persists across builds without touching read-only game files.
			public const string LeaderboardDbPath = "user://leaderboard.db";
		}

		// ---------------------------------------------------------------
		// Stage / positioning
		// ---------------------------------------------------------------
		public static class Stage
		{
			/// <summary>Left edge of the world (background / camera bounds).</summary>
			public const float WorldMinX = -320f;
			/// <summary>Right edge of the world (background / camera bounds).</summary>
			public const float WorldMaxX = 1600f;
			/// <summary>Default stage center used for spawn positions and camera start.</summary>
			public const float DefaultCenterX = 640f;

			/// <summary>Leftmost X a fighter can be pushed/walked to.</summary>
			public const float MinX = -200f;
			/// <summary>Rightmost X a fighter can be pushed/walked to.</summary>
			public const float MaxX = 1480f;

			/// <summary>Half-width of a fighter's body collision shape.</summary>
			public const float FighterBodyHalfWidth = 24f;

			/// <summary>Player One's starting X position (must match Battle.tscn).</summary>
			public const float PlayerOneSpawnX = 400f;
			/// <summary>Player Two's starting X position (must match Battle.tscn).</summary>
			public const float PlayerTwoSpawnX = 880f;
			/// <summary>Shared Y position for both fighters (must match Battle.tscn).</summary>
			public const float SpawnY = 552f;
		}

		// ---------------------------------------------------------------
		// Camera
		// ---------------------------------------------------------------
		public static class Camera
		{
			public const float ViewportWidth = 1280f;
			public const float ViewportHeight = 720f;
			public const float DefaultY = 360f;
			public const float PanSmoothSpeed = 8f;
			public const float MaxZoom = 1.0f;
			public const float MinZoom = 0.75f;
			public const float KoZoom = 1.55f;
			public const float IntroFullBodyZoom = 1.28f;
			public const float IntroVerticalOffset = 52f;
			public const float WinnerZoom = 1.38f;
			public const float ActionFocusWeight = 0.42f;
			/// <summary>Fighters closer than this can pan toward stage edges.</summary>
			public const float CloseSeparationThreshold = 480f;
			/// <summary>Screen padding kept around each fighter when framing.</summary>
			public const float FighterEdgePadding = 140f;
		}

		// ---------------------------------------------------------------
		// UI / HUD feel
		// ---------------------------------------------------------------
		public static class UI
		{
			/// <summary>How long the health delay-bar holds at the pre-hit value before it starts draining.</summary>
			public const float HealthDelayHoldSeconds = 0.35f;
			/// <summary>How long the delay-bar takes to drain down to the new (post-hit) value once it starts.</summary>
			public const float HealthDelayDrainSeconds = 0.45f;
		}

		// ---------------------------------------------------------------
		// Groups (used for physics layer queries / hitbox-hurtbox lookups)
		// ---------------------------------------------------------------
		public static class Groups
		{
			public const string Players = "players";
			public const string Hurtboxes = "hurtboxes";
		}
	}
}
