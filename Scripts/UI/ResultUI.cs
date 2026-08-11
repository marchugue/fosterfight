using Godot;
using FosterFight.CharacterSystem;
using FosterFight.Managers;

namespace FosterFight.UI
{
	/// <summary>
	/// Controller for Result.tscn. Reads the snapshot GameManager captured
	/// right before leaving Battle.tscn (see MatchManager.EndMatch) and
	/// displays it; MatchManager itself no longer exists once we're here.
	/// </summary>
	public partial class ResultUI : Control
	{
		[Export] public NodePath WinnerLabelPath { get; set; } = "%WinnerLabel";
		[Export] public NodePath RoundsWonLabelPath { get; set; } = "%RoundsWonLabel";
		[Export] public NodePath ComboLabelPath { get; set; } = "%ComboLabel";
		[Export] public NodePath WinnerIdlePreviewPath { get; set; } = "%WinnerIdlePreview";
		[Export] public NodePath PlayAgainButtonPath { get; set; } = "%PlayAgainButton";
		[Export] public NodePath MainMenuButtonPath { get; set; } = "%MainMenuButton";
		[Export] public NodePath LeaderboardButtonPath { get; set; } = "%LeaderboardButton";

		public override void _Ready()
		{
			var result = GameManager.Instance.LastMatchResult;

			var winnerLabel = GetNode<Label>(WinnerLabelPath);
			var roundsLabel = GetNode<Label>(RoundsWonLabelPath);
			var comboLabel = GetNode<Label>(ComboLabelPath);
			var winnerAnim = GetNodeOrNull<AnimatedSprite2D>(WinnerIdlePreviewPath);

			if (result is not null)
			{
				winnerLabel.Text = $"{result.WinnerName} Wins!";
				roundsLabel.Text = $"Rounds: {result.WinnerRoundsWon} - {result.LoserRoundsWon}";
				comboLabel.Text = $"Highest Combo: {result.WinnerHighestCombo} ({result.WinnerName})";
			}
			else
			{
				winnerLabel.Text = "No match data";
				roundsLabel.Text = string.Empty;
				comboLabel.Text = string.Empty;
			}

			// Retrieve winning character (or fallback for standalone scene testing)
			CharacterData? winnerData = result?.WinnerCharacter ?? GameManager.Instance.SelectedPlayerOneCharacter;
			if (winnerData is null)
			{
				winnerData = GD.Load<CharacterData>("res://Resources/Characters/character1.tres");
			}

			if (winnerData is not null && winnerAnim is not null && winnerData.Frames is not null)
			{
				winnerAnim.Stop();
				winnerAnim.SpriteFrames = winnerData.Frames;
				string idleAnim = winnerData.GetAnimationName("idle");
				string animToPlay = winnerData.Frames.HasAnimation(idleAnim) ? idleAnim : (winnerData.Frames.HasAnimation("idle") ? "idle" : "");
				if (!string.IsNullOrEmpty(animToPlay))
				{
					winnerAnim.Play(animToPlay);
				}
			}

			var playAgain = GetNode<Button>(PlayAgainButtonPath);
			playAgain.Pressed += () => GameManager.Instance.GoToCharacterSelect();

			GetNode<Button>(MainMenuButtonPath).Pressed += () => GameManager.Instance.GoToMainMenu();
			GetNode<Button>(LeaderboardButtonPath).Pressed += () => GameManager.Instance.GoToLeaderboard();

			AudioManager.Instance?.PlayMenuMusic();
		}
	}
}
