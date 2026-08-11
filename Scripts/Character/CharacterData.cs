using Godot;
using Godot.Collections;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// Data-only description of a playable "program" (character). Every
	/// fighter is a .tres file using this schema, so adding a new character
	/// never requires touching code — only authoring a new Resource and a
	/// SpriteFrames animation set. See Resources/Characters/*.tres.
	/// </summary>
	[GlobalClass]
	public partial class CharacterData : Resource
	{
		[Export] public string DisplayName { get; set; } = "Unnamed Program";
		[Export] public string Id { get; set; } = "unnamed";
		[Export] public Texture2D? Portrait { get; set; }
		[Export(PropertyHint.File, "*.tscn")] public string ScenePath { get; set; } = "";
		[Export] public PackedScene? Scene { get; set; }

		/// <summary>
		/// Safely gets or loads the PackedScene for this character.
		/// Prevents resource recursion errors by supporting path-based lazy loading.
		/// </summary>
		public PackedScene? GetCharacterScene()
		{
			if (Scene is not null)
			{
				return Scene;
			}

			if (!string.IsNullOrEmpty(ScenePath) && ResourceLoader.Exists(ScenePath))
			{
				return GD.Load<PackedScene>(ScenePath);
			}

			// Convention fallback based on character Id (e.g. "character1" -> "res://Scenes/Components/characters/Character1.tscn")
			if (!string.IsNullOrEmpty(Id))
			{
				var match = System.Text.RegularExpressions.Regex.Match(Id, @"\d+");
				if (match.Success)
				{
					string num = match.Value;
					string conventionPath = $"res://Scenes/Components/characters/Character{num}.tscn";
					if (ResourceLoader.Exists(conventionPath))
					{
						return GD.Load<PackedScene>(conventionPath);
					}
				}
			}

			return null;
		}

		[ExportGroup("Stats")]
		[Export] public float MaxHealth { get; set; } = 1000f;
		[Export] public float MoveSpeed { get; set; } = 220f;
		[Export] public float JumpForce { get; set; } = 520f;

		[ExportGroup("Attacks")]
		/// <summary>
		/// Per-character attack data. Each character defines their own attack
		/// resources with unique frame data, hitbox shapes, cooldowns, and
		/// attack types. Configure each attack's AnimationKey, hitbox animation,
		/// damage, cooldown, and AttackType directly on the resource.
		/// </summary>
		[Export] public AttackData? Attack1Data { get; set; }
		[Export] public AttackData? Attack2Data { get; set; }
		[Export] public AttackData? Attack3Data { get; set; }

		[ExportGroup("Audio")]
		/// <summary>Sound effect played when this character takes damage.</summary>
		[Export] public AudioStream? SfxHurt { get; set; }

		/// <summary>Sound effect played when this character is knocked out (KO).</summary>
		[Export] public AudioStream? SfxKO { get; set; }

		[ExportGroup("Animation")]
		/// <summary>
		/// A hand-authored SpriteFrames resource (build it in the editor's
		/// SpriteFrames panel: Animation → New SpriteFrames, then either add
		/// individual frame images per animation, or load a sheet texture
		/// and use "Add frames from a Sprite Sheet" to slice it visually).
		/// Expected animation tracks: idle, walk, jump, run, attack1, attack2,
		/// attack3, hurt, dead.
		/// </summary>
		[Export] public SpriteFrames? Frames { get; set; }

		[Export] public Dictionary AnimationNames { get; set; } = new()
		{
			{ "idle", "idle" },
			{ "walk", "walk" },
			{ "jump", "jump" },
			{ "run", "run" },
			{ "attack1", "attack1" },
			{ "attack2", "attack2" },
			{ "attack3", "attack3" },
			// Light-attack combo string steps. Override these in character
			// .tres files with distinct animation names (e.g. "light_jab_1")
			// if the character has bespoke sprite tracks.  The fallback in
			// GetAnimationName() re-uses the standard attack1/2/3 tracks
			// when these are not explicitly set.
			{ "attack1_1", "attack1" },
			{ "attack1_2", "attack2" },
			{ "attack1_3", "attack3" },
			{ "hurt", "hurt" },
			{ "dead", "dead" },
		};


		[ExportGroup("Command Combos")]
		/// <summary>
		/// Optional explicit combo list.
		/// </summary>
		[Export] public ComboMoveSet? CommandCombos { get; set; }

		/// <summary>
		/// Looks up an animation track name by logical key.
		/// For light-attack string keys (attack1_1/2/3), falls back gracefully:
		///   attack1_1 → attack1, attack1_2 → attack2, attack1_3 → attack3.
		/// </summary>
		public string GetAnimationName(string key)
		{
			if (AnimationNames.TryGetValue(key, out var value))
			{
				return value.AsString();
			}

			// Fallback for light-attack string steps not defined in the dictionary.
			return key switch
			{
				"attack1_1" => GetAnimationName("attack1"),
				"attack1_2" => GetAnimationName("attack2"),
				"attack1_3" => GetAnimationName("attack3"),
				_ => key
			};
		}

		/// <summary>
		/// Returns the AttackData resource for the requested attack index (1, 2, or 3).
		/// If the resource is empty/null, handles error and warns "no attack data yet".
		/// </summary>
		public AttackData? GetAttackData(int slot)
		{
			AttackData? data = slot switch
			{
				1 => Attack1Data,
				2 => Attack2Data,
				3 => Attack3Data,
				_ => null
			};

			if (data is null)
			{
				GD.PushWarning($"Character '{DisplayName}' slot {slot}: no attack data yet");
			}
			return data;
		}

		/// <summary>
		/// Returns true if at least one attack data resource is assigned.
		/// Otherwise handles error and warns "no attack data yet".
		/// </summary>
		public bool HasAttackData()
		{
			if (Attack1Data is null && Attack2Data is null && Attack3Data is null)
			{
				GD.PushWarning($"Character '{DisplayName}': no attack data yet");
				return false;
			}
			return true;
		}
	}
}
