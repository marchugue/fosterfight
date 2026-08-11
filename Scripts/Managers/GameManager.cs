using Godot;
using FosterFight.CharacterSystem;
using FosterFight.Utilities;

namespace FosterFight.Managers
{
	/// <summary>
	/// Autoload singleton (see project.godot [autoload]) responsible for:
	///  - Scene transitions between the menu flow and battle
	///  - Carrying character-select choices from CharacterSelect -> Battle
	///  - Loading and exposing the single GameSettings resource
	/// Nothing here touches gameplay rules; this is pure app-flow plumbing.
	/// </summary>
	public partial class GameManager : Node
	{
		public static GameManager Instance { get; private set; } = null!;

		[Signal] public delegate void SettingsChangedEventHandler();

		public GameSettingsData Settings { get; private set; } = new();

		public string PlayerOneName { get; set; } = "Player 1";
		public string PlayerTwoName { get; set; } = "Player 2";

		public CharacterData? SelectedPlayerOneCharacter { get; private set; }
		public CharacterData? SelectedPlayerTwoCharacter { get; private set; }

		/// <summary>
		/// Snapshot of the most recently finished match, set by MatchManager
		/// right before transitioning to the Result scene. Autoloads survive
		/// scene changes, so this is how Result.tscn learns who won without
		/// MatchManager (which lives inside Battle.tscn) still existing.
		/// </summary>
		public MatchResultSnapshot? LastMatchResult { get; private set; }

		public void SetLastMatchResult(MatchResultSnapshot result)
		{
			LastMatchResult = result;
		}

		public void SetPlayerNames(string p1, string p2)
		{
			PlayerOneName = string.IsNullOrWhiteSpace(p1) ? "Player 1" : p1.Trim();
			PlayerTwoName = string.IsNullOrWhiteSpace(p2) ? "Player 2" : p2.Trim();
		}

		public override void _Ready()
		{
			Instance = this;
			LoadSettings();
		}

		public override void _UnhandledInput(InputEvent @event)
		{
			if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
			{
				if (keyEvent.Keycode == Key.F11 || (keyEvent.AltPressed && keyEvent.Keycode == Key.Enter))
				{
					ToggleFullscreen();
					GetViewport().SetInputAsHandled();
				}
			}
		}

		public void ToggleFullscreen()
		{
			var window = GetWindow();
			if (window is not null)
			{
				if (window.Mode == Window.ModeEnum.Fullscreen || window.Mode == Window.ModeEnum.ExclusiveFullscreen)
				{
					window.Mode = Window.ModeEnum.Windowed;
				}
				else
				{
					window.Mode = Window.ModeEnum.Fullscreen;
				}
			}
		}

		private void LoadSettings()
		{
			const string path = "res://Resources/Config/GameSettings.tres";
			if (ResourceLoader.Exists(path))
			{
				var loaded = GD.Load<GameSettingsData>(path);
				if (loaded is not null)
				{
					Settings = loaded;
				}
			}
			EmitSignal(SignalName.SettingsChanged);
		}

		public void SetSelectedCharacters(CharacterData playerOne, CharacterData playerTwo)
		{
			SelectedPlayerOneCharacter = playerOne;
			SelectedPlayerTwoCharacter = playerTwo;
		}

		public void GoToMainMenu() => ChangeScene(Constants.Scenes.MainMenu);
		public void GoToProgramSelect() => ChangeScene(Constants.Scenes.ProgramSelect);
		public void GoToNameEntry() => ChangeScene(Constants.Scenes.NameEntry);
		public void GoToCharacterSelect() => ChangeScene(Constants.Scenes.CharacterSelect);
		public void GoToBattle() => ChangeScene(Constants.Scenes.Battle);
		public void GoToResult() => ChangeScene(Constants.Scenes.Result);
		public void GoToLeaderboard() => ChangeScene(Constants.Scenes.Leaderboard);

		private void ChangeScene(string path)
		{
			var error = GetTree().ChangeSceneToFile(path);
			if (error != Error.Ok)
			{
				GD.PushError($"GameManager: failed to change scene to '{path}' ({error}).");
			}
		}

		public void QuitGame() => GetTree().Quit();
	}

	/// <summary>Plain data snapshot of a finished match, carried from Battle -> Result via GameManager.</summary>
	public sealed class MatchResultSnapshot
	{
		public string WinnerName { get; init; } = string.Empty;
		public string LoserName { get; init; } = string.Empty;
		public CharacterData? WinnerCharacter { get; init; }
		public int WinnerRoundsWon { get; init; }
		public int LoserRoundsWon { get; init; }
		public int WinnerHighestCombo { get; init; }
		public int LoserHighestCombo { get; init; }
		public double MatchDurationSeconds { get; init; }
	}
}
