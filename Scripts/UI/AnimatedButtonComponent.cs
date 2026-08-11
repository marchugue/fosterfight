using Godot;
using FosterFight.Managers;

namespace FosterFight.UI
{
	/// <summary>
	/// A drop-in replacement for Godot's Button that adds animation hooks
	/// without requiring any code. This class IS a Button (nothing else in
	/// the codebase needs to change) — it just also looks for a sibling
	/// AnimationPlayer and plays a matching animation, by name, whenever the
	/// button changes state:
	///
	///   "hover"     - played on mouse enter
	///   "unhover"   - played on mouse exit (falls back to "RESET" if you
	///                 have one, otherwise does nothing)
	///   "pressed"   - played on button_down (the moment it's pressed in)
	///   "activate"  - played on the Pressed signal (a full click completed)
	///
	/// Any animation you don't create is simply skipped — add only the ones
	/// you want. To use: instance Scenes/Components/AnimatedButton.tscn,
	/// add an AnimationPlayer child named "AnimationPlayer" (already present
	/// in that scene), and author animations with those names directly in
	/// the editor's Animation panel. No script edits needed.
	///
	/// SfxHover and SfxPress can optionally be assigned in the Inspector to
	/// play a sound through AudioManager on hover / button-down.
	/// </summary>
	public partial class AnimatedButtonComponent : Button
	{
		[Export] public NodePath AnimationPlayerPath { get; set; } = "AnimationPlayer";

		/// <summary>Sound played when the mouse enters the button area.</summary>
		[Export] public AudioStream? SfxHover { get; set; }
		/// <summary>Sound played when the button is pressed down.</summary>
		[Export] public AudioStream? SfxPress { get; set; }

		private AnimationPlayer? _player;

		public override void _Ready()
		{
			FocusMode = FocusModeEnum.All;
			_player = GetNodeOrNull<AnimationPlayer>(AnimationPlayerPath);

			MouseEntered += OnMouseEntered;
			MouseExited += () => PlayIfExists("unhover", fallback: "RESET");
			ButtonDown += OnButtonDown;
			Pressed += () => PlayIfExists("activate");
		}

		private void OnMouseEntered()
		{
			PlayIfExists("hover");
			if (SfxHover is not null)
			{
				AudioManager.Instance?.PlaySfx(SfxHover);
			}
		}

		private void OnButtonDown()
		{
			PlayIfExists("pressed");
			if (SfxPress is not null)
			{
				AudioManager.Instance?.PlaySfx(SfxPress);
			}
		}

		private void PlayIfExists(string animationName, string? fallback = null)
		{
			if (_player is null)
			{
				return;
			}

			if (_player.HasAnimation(animationName))
			{
				_player.Play(animationName);
			}
			else if (fallback is not null && _player.HasAnimation(fallback))
			{
				_player.Play(fallback);
			}
		}
	}
}
