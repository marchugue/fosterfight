using Godot;
using FosterFight.CharacterSystem;
using FosterFight.Managers;
using FosterFight.Utilities;

namespace FosterFight.CameraSystem
{
	/// <summary>
	/// Situational battle camera: intro cinematics, action-weighted panning,
	/// K.O. focus on the downed fighter, and winner focus after a round.
	/// </summary>
	public partial class BattleCamera : Camera2D
	{
		[Export] public NodePath PlayerOnePath { get; set; } = "";
		[Export] public NodePath PlayerTwoPath { get; set; } = "";
		[Export] public NodePath RoundManagerPath { get; set; } = "";
		[Export] public NodePath MatchManagerPath { get; set; } = "";

		private CharacterController? _playerOne;
		private CharacterController? _playerTwo;
		private CharacterController? _koFocus;
		private CharacterController? _roundWinFocus;
		private CharacterController? _introFocus;
		private bool _koActive;
		private bool _roundWinActive;
		private bool _introActive;
		private bool _introFightPulse;
		private bool _introIsMatchOpening;
		private Vector2 _currentZoom = Vector2.One;

		public override void _Ready()
		{
			_playerOne = GetNode<CharacterController>(PlayerOnePath);
			_playerTwo = GetNode<CharacterController>(PlayerTwoPath);

			PositionSmoothingEnabled = false;
			GlobalPosition = new Vector2(Constants.Stage.DefaultCenterX, Constants.Camera.DefaultY);
			_currentZoom = Vector2.One;
			Zoom = _currentZoom;

			if (!RoundManagerPath.IsEmpty)
			{
				var roundManager = GetNode<RoundManager>(RoundManagerPath);
				roundManager.Knockout += OnKnockout;
				roundManager.RoundIntroStarted += OnRoundIntroStarted;
				roundManager.RoundIntroPlayerFocus += OnRoundIntroPlayerFocus;
				roundManager.RoundIntroFight += OnRoundIntroFight;
				roundManager.RoundStarted += OnRoundStarted;
				roundManager.RoundEnded += OnRoundEnded;
			}

			if (!MatchManagerPath.IsEmpty)
			{
				var matchManager = GetNode<MatchManager>(MatchManagerPath);
				matchManager.MatchEnded += OnMatchEnded;
			}
		}

		public void UpdateFighterReferences(CharacterController playerOne, CharacterController playerTwo)
		{
			_playerOne = playerOne;
			_playerTwo = playerTwo;
		}

		public override void _Process(double delta)
		{
			if (_playerOne is null || _playerTwo is null)
			{
				return;
			}

			float dt = (float)delta;
			if (_koActive && _koFocus is not null)
			{
				UpdateFocusCamera(_koFocus, Constants.Camera.KoZoom, dt * 1.6f);
			}
			else if (_roundWinActive && _roundWinFocus is not null)
			{
				UpdateFocusCamera(_roundWinFocus, Constants.Camera.WinnerZoom, dt * 1.2f);
			}
			else if (_introActive)
			{
				UpdateIntroCamera(dt);
			}
			else
			{
				UpdateNormalCamera(dt);
			}
		}

		private void OnKnockout(CharacterController loser, CharacterController winner)
		{
			_koFocus = loser;
			_koActive = true;
			_roundWinActive = false;
			_roundWinFocus = winner;
			_introActive = false;
			_introFocus = null;
		}

		private void OnRoundEnded(CharacterController? winner, bool wasTimeout)
		{
			_koActive = false;
			_koFocus = null;

			if (winner is not null)
			{
				_roundWinActive = true;
				_roundWinFocus = winner;
			}
		}

		private void OnMatchEnded(CharacterController winner)
		{
			_roundWinActive = true;
			_roundWinFocus = winner;
		}

		private void OnRoundIntroStarted(int roundNumber, int playerOneWins, int playerTwoWins)
		{
			_koActive = false;
			_koFocus = null;
			_roundWinActive = false;
			_roundWinFocus = null;
			_introIsMatchOpening = roundNumber <= 1;
			_introActive = _introIsMatchOpening;
			_introFightPulse = false;
		}

		private void OnRoundIntroPlayerFocus(CharacterController player, string displayName, int playerNumber)
		{
			_introFocus = player;
			_introFightPulse = false;
		}

		private void OnRoundIntroFight()
		{
			_introFightPulse = true;
			_introFocus = null;
		}

		private void OnRoundStarted()
		{
			_koActive = false;
			_koFocus = null;
			_roundWinActive = false;
			_roundWinFocus = null;
			_introActive = false;
			_introFocus = null;
			_introFightPulse = false;
		}

		private void UpdateIntroCamera(float dt)
		{
			if (_introFightPulse)
			{
				float midpoint = (_playerOne!.GlobalPosition.X + _playerTwo!.GlobalPosition.X) * 0.5f;
				ApplySmoothedCamera(midpoint, Constants.Camera.DefaultY, Constants.Camera.MaxZoom, dt * 2f);
				return;
			}

			if (_introFocus is null)
			{
				return;
			}

			UpdateIntroCharacterCamera(_introFocus, dt);
		}

		/// <summary>Centers and zooms to show the fighter's full body during match intro.</summary>
		private void UpdateIntroCharacterCamera(CharacterController focus, float dt)
		{
			float targetZoom = Constants.Camera.IntroFullBodyZoom;
			float halfViewX = (Constants.Camera.ViewportWidth * 0.5f) / targetZoom;
			float targetX = Mathf.Clamp(
				focus.GlobalPosition.X,
				Constants.Stage.WorldMinX + halfViewX,
				Constants.Stage.WorldMaxX - halfViewX);
			float targetY = focus.GlobalPosition.Y - Constants.Camera.IntroVerticalOffset;

			ApplySmoothedCamera(targetX, targetY, targetZoom, dt * 1.4f);
		}

		private void UpdateNormalCamera(float dt)
		{
			float p1x = _playerOne!.GlobalPosition.X;
			float p2x = _playerTwo!.GlobalPosition.X;
			float left = Mathf.Min(p1x, p2x);
			float right = Mathf.Max(p1x, p2x);
			float midpoint = (left + right) * 0.5f;

			// Static 1.0× zoom during normal combat. Dynamic zoom and action-focus
			// caused unwanted zoom-in when a player used attacks or dashes.
			float targetZoom = Constants.Camera.MaxZoom;
			float halfView = (Constants.Camera.ViewportWidth * 0.5f) / targetZoom;

			float worldMinCam = Constants.Stage.WorldMinX + halfView;
			float worldMaxCam = Constants.Stage.WorldMaxX - halfView;
			float targetX = Mathf.Clamp(midpoint, worldMinCam, worldMaxCam);

			ApplySmoothedCamera(targetX, targetZoom, dt);
		}

		private void ApplySmoothedCamera(float targetX, float targetZoom, float dt)
		{
			ApplySmoothedCamera(targetX, Constants.Camera.DefaultY, targetZoom, dt);
		}

		private CharacterController? GetActionFocus()
		{
			bool p1Attack = _playerOne!.Combat.IsAttacking;
			bool p2Attack = _playerTwo!.Combat.IsAttacking;

			if (p1Attack && !p2Attack)
			{
				return _playerOne;
			}
			if (p2Attack && !p1Attack)
			{
				return _playerTwo;
			}

			float p1Ratio = _playerOne.Health.CurrentHealth / _playerOne.Health.MaxHealth;
			float p2Ratio = _playerTwo.Health.CurrentHealth / _playerTwo.Health.MaxHealth;
			if (p1Ratio < p2Ratio - 0.12f)
			{
				return _playerOne;
			}
			if (p2Ratio < p1Ratio - 0.12f)
			{
				return _playerTwo;
			}

			return null;
		}

		private void UpdateFocusCamera(CharacterController focus, float targetZoom, float dt)
		{
			float halfView = (Constants.Camera.ViewportWidth * 0.5f) / targetZoom;
			float targetX = Mathf.Clamp(
				focus.GlobalPosition.X,
				Constants.Stage.WorldMinX + halfView,
				Constants.Stage.WorldMaxX - halfView);

			ApplySmoothedCamera(targetX, Constants.Camera.DefaultY, targetZoom, dt);
		}

		private void ApplySmoothedCamera(float targetX, float targetY, float targetZoom, float dt)
		{
			float t = 1f - Mathf.Exp(-Constants.Camera.PanSmoothSpeed * dt);
			GlobalPosition = new Vector2(
				Mathf.Lerp(GlobalPosition.X, targetX, t),
				Mathf.Lerp(GlobalPosition.Y, targetY, t));
			_currentZoom = _currentZoom.Lerp(new Vector2(targetZoom, targetZoom), t);
			Zoom = _currentZoom;
		}
	}
}
