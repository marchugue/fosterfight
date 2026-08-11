using Godot;
using FosterFight.Managers;

namespace FosterFight.UI
{
	/// <summary>
	/// Controller for MainMenu.tscn. Purely wiring: reads button presses,
	/// delegates to GameManager for navigation. No gameplay logic lives here.
	/// </summary>
	public partial class MainMenuUI : Control
	{	
		[Export] public NodePath StartButtonPath { get; set; } = "%StartButton";
		[Export] public NodePath LeaderboardButtonPath { get; set; } = "%LeaderboardButton";
		[Export] public NodePath ExitButtonPath { get; set; } = "%ExitButton";
		
		public override void _Ready()
		{
			// BaseButton is the common parent of both Button and TextureButton,
			// so this works regardless of which type is used in the scene.
			var start = GetNodeOrNull<BaseButton>(StartButtonPath);
			var leaderboard = GetNodeOrNull<BaseButton>(LeaderboardButtonPath);
			var exit = GetNodeOrNull<BaseButton>(ExitButtonPath);

			if (start is not null) start.Pressed += OnStartPressed;
			if (leaderboard is not null) leaderboard.Pressed += OnLeaderboardPressed;
			if (exit is not null) exit.Pressed += OnExitPressed;

			start?.GrabFocus();

			AudioManager.Instance?.PlayMenuMusic();
		}

		private void OnStartPressed() => GameManager.Instance.GoToProgramSelect();

		private void OnLeaderboardPressed() => GameManager.Instance.GoToLeaderboard();

		private void OnExitPressed() => GameManager.Instance.QuitGame();
	}
}
