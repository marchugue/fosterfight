using Godot;

namespace FosterFight.UI
{
	/// <summary>
	/// Full-screen round intro overlay: round title, fighter name callouts,
	/// and an animated FIGHT! splash synced to the cinematic camera sequence.
	/// </summary>
	public partial class RoundIntroOverlay : Control
	{
		[Export] public NodePath RoundTitleLabelPath { get; set; } = "%RoundTitleLabel";
		[Export] public NodePath FocusNameLabelPath { get; set; } = "%FocusNameLabel";
		[Export] public NodePath FocusPlayerLabelPath { get; set; } = "%FocusPlayerLabel";
		[Export] public NodePath FightLabelPath { get; set; } = "%FightLabel";
		[Export] public NodePath DimPanelPath { get; set; } = "%DimPanel";

		private Label _roundTitleLabel = null!;
		private Label _focusNameLabel = null!;
		private Label _focusPlayerLabel = null!;
		private Label _fightLabel = null!;
		private ColorRect _dimPanel = null!;
		private Tween? _tween;

		public override void _Ready()
		{
			_roundTitleLabel = GetNode<Label>(RoundTitleLabelPath);
			_focusNameLabel = GetNode<Label>(FocusNameLabelPath);
			_focusPlayerLabel = GetNode<Label>(FocusPlayerLabelPath);
			_fightLabel = GetNode<Label>(FightLabelPath);
			_dimPanel = GetNode<ColorRect>(DimPanelPath);
			Visible = false;
		}

		public void ShowRoundIntro(int roundNumber, int playerOneWins, int playerTwoWins)
		{
			Visible = true;
			_fightLabel.Visible = false;
			_focusNameLabel.Visible = false;
			_focusPlayerLabel.Visible = false;
			_dimPanel.Visible = true;

			_roundTitleLabel.Text = $"ROUND {roundNumber}";
			_roundTitleLabel.Modulate = new Color(1f, 1f, 1f, 0f);
			_roundTitleLabel.Scale = new Vector2(1.4f, 1.4f);
			_dimPanel.Modulate = new Color(1f, 1f, 1f, 0f);

			RestartTween();
			_tween!.TweenProperty(_dimPanel, "modulate:a", 0.45f, 0.35);
			_tween.Parallel().TweenProperty(_roundTitleLabel, "modulate:a", 1f, 0.45);
			_tween.Parallel().TweenProperty(_roundTitleLabel, "scale", Vector2.One, 0.45)
				.SetTrans(Tween.TransitionType.Back)
				.SetEase(Tween.EaseType.Out);
		}

		/// <summary>Round 2+ — title card only, no fighter callouts or camera intro.</summary>
		public void ShowRoundOverlay(int roundNumber, int playerOneWins, int playerTwoWins)
		{
			Visible = true;
			_fightLabel.Visible = false;
			_focusNameLabel.Visible = false;
			_focusPlayerLabel.Visible = false;
			_dimPanel.Visible = false;

			_roundTitleLabel.Text = $"ROUND {roundNumber}";
			_roundTitleLabel.Modulate = new Color(1f, 0.92f, 0.35f, 0f);
			_roundTitleLabel.Scale = new Vector2(1.6f, 1.6f);

			RestartTween();
			_tween!.TweenProperty(_roundTitleLabel, "modulate:a", 1f, 0.2);
			_tween.Parallel().TweenProperty(_roundTitleLabel, "scale", Vector2.One, 0.35)
				.SetTrans(Tween.TransitionType.Back)
				.SetEase(Tween.EaseType.Out);
		}

		public void FocusPlayer(string displayName, int playerNumber)
		{
			_fightLabel.Visible = false;
			_focusNameLabel.Visible = true;
			_focusPlayerLabel.Visible = true;

			_focusPlayerLabel.Text = $"PLAYER {playerNumber}";
			_focusNameLabel.Text = displayName.ToUpperInvariant();

			_focusPlayerLabel.Modulate = new Color(1f, 0.92f, 0.35f, 0f);
			_focusNameLabel.Modulate = new Color(1f, 1f, 1f, 0f);
			_focusPlayerLabel.Position = new Vector2(_focusPlayerLabel.Position.X, 560f);
			_focusNameLabel.Scale = new Vector2(0.85f, 0.85f);

			RestartTween();
			_tween!.TweenProperty(_focusPlayerLabel, "modulate:a", 1f, 0.25);
			_tween.Parallel().TweenProperty(_focusPlayerLabel, "position:y", 520f, 0.35)
				.SetTrans(Tween.TransitionType.Back)
				.SetEase(Tween.EaseType.Out);
			_tween.Parallel().TweenProperty(_focusNameLabel, "modulate:a", 1f, 0.3);
			_tween.Parallel().TweenProperty(_focusNameLabel, "scale", Vector2.One, 0.35)
				.SetTrans(Tween.TransitionType.Back)
				.SetEase(Tween.EaseType.Out);
		}

		public void ShowFight()
		{
			_focusNameLabel.Visible = false;
			_focusPlayerLabel.Visible = false;
			_fightLabel.Visible = true;
			_fightLabel.Text = "";

			_fightLabel.Modulate = new Color(1f, 1f, 1f, 0f);
			_fightLabel.Scale = new Vector2(2.2f, 2.2f);

			RestartTween();
			_tween!.TweenProperty(_fightLabel, "modulate:a", 1f, 0.12);
			_tween.Parallel().TweenProperty(_fightLabel, "scale", Vector2.One, 0.35)
				.SetTrans(Tween.TransitionType.Back)
				.SetEase(Tween.EaseType.Out);
			_tween.TweenProperty(_fightLabel, "modulate:a", 0f, 0.35).SetDelay(0.45);
		}

		public void HideIntro()
		{
			RestartTween();
			if (_dimPanel.Visible)
			{
				_tween!.TweenProperty(_dimPanel, "modulate:a", 0f, 0.25);
				_tween.Parallel().TweenProperty(_roundTitleLabel, "modulate:a", 0f, 0.25);
			}
			else
			{
				_tween!.TweenProperty(_roundTitleLabel, "modulate:a", 0f, 0.25);
			}

			_tween!.TweenCallback(Callable.From(() => Visible = false));
		}

		private void RestartTween()
		{
			_tween?.Kill();
			_tween = CreateTween();
		}
	}
}
