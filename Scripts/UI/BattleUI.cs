using Godot;
using FosterFight.CharacterSystem;
using FosterFight.Managers;

namespace FosterFight.UI
{
	/// <summary>
	/// Controller for the in-battle HUD and Pause menu. Subscribes to signals from the two
	/// CharacterControllers, RoundManager, and MatchManager and mirrors
	/// their state into the HUD's component scenes. Handles ESC / shared pause logic.
	/// </summary>
	public partial class BattleUI : Control
	{
		[Export] public NodePath PlayerOnePath { get; set; } = "";
		[Export] public NodePath PlayerTwoPath { get; set; } = "";
		[Export] public NodePath RoundManagerPath { get; set; } = "";
		[Export] public NodePath MatchManagerPath { get; set; } = "";

		[Export] public NodePath PlayerOneHealthBarPath { get; set; } = "%PlayerOneHealthBar";
		[Export] public NodePath PlayerTwoHealthBarPath { get; set; } = "%PlayerTwoHealthBar";
		[Export] public NodePath PlayerOneEnergyBarPath { get; set; } = "%PlayerOneEnergyBar";
		[Export] public NodePath PlayerTwoEnergyBarPath { get; set; } = "%PlayerTwoEnergyBar";
		[Export] public NodePath TimerComponentPath { get; set; } = "%TimerComponent";
		[Export] public NodePath ComboLabelPath { get; set; } = "%ComboLabel";
		[Export] public NodePath RoundIntroOverlayPath { get; set; } = "%RoundIntroOverlay";

		[Export] public NodePath PausePanelPath { get; set; } = "%PausePanel";
		[Export] public NodePath ResumeButtonPath { get; set; } = "%ResumeButton";
		[Export] public NodePath QuitButtonPath { get; set; } = "%QuitButton";

		private HealthBarComponent _p1Health = null!;
		private HealthBarComponent _p2Health = null!;
		private TextureProgressBar _p1Energy = null!;
		private TextureProgressBar _p2Energy = null!;
		private TimerComponent _timer = null!;
		private Label _comboLabel = null!;
		private RoundIntroOverlay _introOverlay = null!;
		private Control _hudRoot = null!;

		private Control? _pausePanel;
		private BaseButton? _resumeButton;
		private BaseButton? _quitButton;

		public override void _Ready()
		{
			ProcessMode = ProcessModeEnum.Always;

			var playerOne = GetNode<CharacterController>(PlayerOnePath);
			var playerTwo = GetNode<CharacterController>(PlayerTwoPath);
			var roundManager = GetNode<RoundManager>(RoundManagerPath);
			var matchManager = GetNode<MatchManager>(MatchManagerPath);

			_p1Health = GetNode<HealthBarComponent>(PlayerOneHealthBarPath);
			_p2Health = GetNode<HealthBarComponent>(PlayerTwoHealthBarPath);
			_p1Energy = GetNode<TextureProgressBar>(PlayerOneEnergyBarPath);
			_p2Energy = GetNode<TextureProgressBar>(PlayerTwoEnergyBarPath);
			_timer = GetNode<TimerComponent>(TimerComponentPath);
			_comboLabel = GetNode<Label>(ComboLabelPath);
			_introOverlay = GetNode<RoundIntroOverlay>(RoundIntroOverlayPath);
			_hudRoot = GetNode<Control>("HudRoot");

			string p1DisplayName = !string.IsNullOrWhiteSpace(GameManager.Instance.PlayerOneName)
				? GameManager.Instance.PlayerOneName
				: (playerOne.Data?.DisplayName ?? "Player 1");
			string p2DisplayName = !string.IsNullOrWhiteSpace(GameManager.Instance.PlayerTwoName)
				? GameManager.Instance.PlayerTwoName
				: (playerTwo.Data?.DisplayName ?? "Player 2");

			_p1Health.SetFighterName(p1DisplayName);
			_p2Health.SetFighterName(p2DisplayName);

			playerOne.Health.HealthChanged += (current, max) => _p1Health.SetHealth(current, max);
			playerTwo.Health.HealthChanged += (current, max) => _p2Health.SetHealth(current, max);
			playerOne.Energy.EnergyChanged += (current, max) => UpdateBar(_p1Energy, current, max);
			playerTwo.Energy.EnergyChanged += (current, max) => UpdateBar(_p2Energy, current, max);

			playerOne.Combo.ComboChanged += count => UpdateCombo(count, isPlayerOne: true);
			playerTwo.Combo.ComboChanged += count => UpdateCombo(count, isPlayerOne: false);

			roundManager.RoundTimerTick += remaining => _timer.SetTime(remaining);
			matchManager.RoundsScoreChanged += (p1Wins, p2Wins) =>
			{
				_p1Health.SetRoundWins(p1Wins);
				_p2Health.SetRoundWins(p2Wins);
			};

			roundManager.RoundIntroStarted += (round, p1Wins, p2Wins) =>
			{
				_p1Health.SetRoundWins(p1Wins);
				_p2Health.SetRoundWins(p2Wins);

				if (round <= 1)
				{
					_hudRoot.Modulate = new Color(1f, 1f, 1f, 0.35f);
					_introOverlay.ShowRoundIntro(round, p1Wins, p2Wins);
				}
				else
				{
					_introOverlay.ShowRoundOverlay(round, p1Wins, p2Wins);
				}
			};
			roundManager.RoundIntroPlayerFocus += (_, displayName, playerNumber) =>
			{
				_introOverlay.FocusPlayer(displayName, playerNumber);
			};
			roundManager.RoundIntroFight += () => _introOverlay.ShowFight();
			roundManager.RoundStarted += () =>
			{
				_introOverlay.HideIntro();
				_hudRoot.Modulate = Colors.White;
			};

			_p1Health.SetHealth(playerOne.Health.CurrentHealth, playerOne.Health.MaxHealth);
			_p2Health.SetHealth(playerTwo.Health.CurrentHealth, playerTwo.Health.MaxHealth);
			_p1Health.SetRoundWins(0);
			_p2Health.SetRoundWins(0);
			UpdateBar(_p1Energy, playerOne.Energy.CurrentEnergy, playerOne.Energy.MaxEnergy);
			UpdateBar(_p2Energy, playerTwo.Energy.CurrentEnergy, playerTwo.Energy.MaxEnergy);
			_comboLabel.Visible = false;

			// Pause UI setup
			_pausePanel = GetNodeOrNull<Control>(PausePanelPath);
			_resumeButton = GetNodeOrNull<BaseButton>(ResumeButtonPath);
			_quitButton = GetNodeOrNull<BaseButton>(QuitButtonPath);

			if (_resumeButton is not null)
			{
				_resumeButton.Pressed += ResumeGame;
			}
			if (_quitButton is not null)
			{
				_quitButton.Pressed += QuitGame;
			}
			if (_pausePanel is not null)
			{
				_pausePanel.Visible = false;
			}
		}

		public void UpdateFighterReferences(CharacterController playerOne, CharacterController playerTwo)
		{
			if (_p1Health is null || _p2Health is null) return;

			string p1DisplayName = !string.IsNullOrWhiteSpace(GameManager.Instance.PlayerOneName)
				? GameManager.Instance.PlayerOneName
				: (playerOne.Data?.DisplayName ?? "Player 1");
			string p2DisplayName = !string.IsNullOrWhiteSpace(GameManager.Instance.PlayerTwoName)
				? GameManager.Instance.PlayerTwoName
				: (playerTwo.Data?.DisplayName ?? "Player 2");

			_p1Health.SetFighterName(p1DisplayName);
			_p2Health.SetFighterName(p2DisplayName);

			playerOne.Health.HealthChanged += (current, max) => _p1Health.SetHealth(current, max);
			playerTwo.Health.HealthChanged += (current, max) => _p2Health.SetHealth(current, max);
			playerOne.Energy.EnergyChanged += (current, max) => UpdateBar(_p1Energy, current, max);
			playerTwo.Energy.EnergyChanged += (current, max) => UpdateBar(_p2Energy, current, max);

			playerOne.Combo.ComboChanged += count => UpdateCombo(count, isPlayerOne: true);
			playerTwo.Combo.ComboChanged += count => UpdateCombo(count, isPlayerOne: false);

			_p1Health.SetHealth(playerOne.Health.CurrentHealth, playerOne.Health.MaxHealth);
			_p2Health.SetHealth(playerTwo.Health.CurrentHealth, playerTwo.Health.MaxHealth);
			UpdateBar(_p1Energy, playerOne.Energy.CurrentEnergy, playerOne.Energy.MaxEnergy);
			UpdateBar(_p2Energy, playerTwo.Energy.CurrentEnergy, playerTwo.Energy.MaxEnergy);
		}

		public override void _UnhandledInput(InputEvent @event)
		{
			if (@event.IsActionPressed("pause") && !@event.IsEcho())
			{
				TogglePause();
				GetViewport().SetInputAsHandled();
			}
		}

		public void TogglePause()
		{
			if (GetTree().Paused)
			{
				ResumeGame();
			}
			else
			{
				PauseGame();
			}
		}

		public void PauseGame()
		{
			GetTree().Paused = true;
			if (_pausePanel is not null)
			{
				_pausePanel.Visible = true;
			}
			_resumeButton?.GrabFocus();
		}

		public void ResumeGame()
		{
			GetTree().Paused = false;
			if (_pausePanel is not null)
			{
				_pausePanel.Visible = false;
			}
		}

		public void QuitGame()
		{
			GetTree().Paused = false;
			GameManager.Instance.GoToMainMenu();
		}

		private void UpdateCombo(int count, bool isPlayerOne)
		{
			if (count <= 1)
			{
				_comboLabel.Visible = false;
				return;
			}

			_comboLabel.Visible = true;
			_comboLabel.Text = $"{count} HIT COMBO — {(isPlayerOne ? "P1" : "P2")}";
		}

		private static void UpdateBar(TextureProgressBar bar, float current, float max)
		{
			bar.MaxValue = max;
			bar.Value = current;
		}
	}
}
