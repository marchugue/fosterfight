using Godot;
using FosterFight.CharacterSystem;
using FosterFight.Utilities;

namespace FosterFight.Managers
{
    /// <summary>
    /// Owns exactly one round: the countdown timer and deciding a winner
    /// either by knockout or by remaining health when time runs out. Does
    /// NOT know about best-of-3 match structure — that is MatchManager's
    /// job. RoundManager is instantiated fresh (or reset) for every round.
    /// </summary>
    public partial class RoundManager : Node
    {
        [Signal] public delegate void RoundTimerTickEventHandler(float remainingSeconds);
        [Signal] public delegate void RoundIntroStartedEventHandler(int roundNumber, int playerOneWins, int playerTwoWins);
        [Signal] public delegate void RoundIntroPlayerFocusEventHandler(CharacterController player, string displayName, int playerNumber);
        [Signal] public delegate void RoundIntroFightEventHandler();
        [Signal] public delegate void RoundStartedEventHandler();
        [Signal] public delegate void KnockoutEventHandler(CharacterController loser, CharacterController winner);
        [Signal] public delegate void RoundEndedEventHandler(CharacterController? winner, bool wasTimeout);

        [Export] public float RoundTimeSeconds { get; set; } = Constants.Match.RoundTimeSeconds;

        private CharacterController? _playerOne;
        private CharacterController? _playerTwo;
        private float _timeRemaining;
        private bool _roundActive;
        private bool _introRunning;

        public void Setup(CharacterController playerOne, CharacterController playerTwo)
        {
            _playerOne = playerOne;
            _playerTwo = playerTwo;

            _playerOne.RoundLoss += OnFighterKnockedOut;
            _playerTwo.RoundLoss += OnFighterKnockedOut;
        }

        /// <summary>Resets fighters, repositions them at spawn points, and locks input before the round intro or overlay.</summary>
        public void PrepareRound()
        {
            _timeRemaining = RoundTimeSeconds;
            _roundActive = false;
            _introRunning = false;
            _playerOne?.ResetForNewRound();
            _playerTwo?.ResetForNewRound();

            // Return fighters to their starting positions for the new round.
            if (_playerOne is not null)
            {
                _playerOne.GlobalPosition = new Godot.Vector2(
                    Constants.Stage.PlayerOneSpawnX, Constants.Stage.SpawnY);
                _playerOne.Velocity = Godot.Vector2.Zero;
            }
            if (_playerTwo is not null)
            {
                _playerTwo.GlobalPosition = new Godot.Vector2(
                    Constants.Stage.PlayerTwoSpawnX, Constants.Stage.SpawnY);
                _playerTwo.Velocity = Godot.Vector2.Zero;
            }

            SetInputLocked(true);
        }

        /// <summary>
        /// Round 1: full match intro with camera + fighter callouts.
        /// Round 2+: simple overlay only, no camera panning.
        /// </summary>
        public void PlayIntroSequence(int roundNumber, int playerOneWins, int playerTwoWins)
        {
            if (_playerOne is null || _playerTwo is null || _introRunning)
            {
                return;
            }

            _introRunning = true;
            EmitSignal(SignalName.RoundIntroStarted, roundNumber, playerOneWins, playerTwoWins);

            if (roundNumber <= 1)
            {
                PlayMatchIntroSequence();
            }
            else
            {
                PlayRoundOverlayOnly();
            }
        }

        private void PlayMatchIntroSequence()
        {
            AudioManager.Instance?.PlayRoundIntroSfx();
            FocusIntroPlayer(_playerOne!, 1);
            var playerOneTimer = GetTree().CreateTimer(Constants.Match.IntroPlayerFocusSeconds);
            playerOneTimer.Timeout += () =>
            {
                AudioManager.Instance?.PlayRoundIntroSfx();
                FocusIntroPlayer(_playerTwo!, 2);
                var playerTwoTimer = GetTree().CreateTimer(Constants.Match.IntroPlayerFocusSeconds);
                playerTwoTimer.Timeout += () =>
                {
                    AudioManager.Instance?.PlayFightSfx();
                    EmitSignal(SignalName.RoundIntroFight);
                    _playerOne!.PlayIntroIdle();
                    _playerTwo!.PlayIntroIdle();

                    var fightTimer = GetTree().CreateTimer(Constants.Match.IntroFightCallSeconds);
                    fightTimer.Timeout += FinishIntro;
                };
            };
        }

        private void PlayRoundOverlayOnly()
        {
            AudioManager.Instance?.PlayRoundIntroSfx();
            var timer = GetTree().CreateTimer(Constants.Match.RoundOverlaySeconds);
            timer.Timeout += FinishIntro;
        }

        private void FinishIntro()
        {
            _introRunning = false;
            BeginRound();
        }

        /// <summary>Unlocks fighters and starts the round timer after the intro.</summary>
        public void BeginRound()
        {
            Engine.TimeScale = 1.0f;
            SetInputLocked(false);
            _roundActive = true;
            EmitSignal(SignalName.RoundStarted);
        }

        public void StopRound()
        {
            Engine.TimeScale = 1.0f;
            _roundActive = false;
            _introRunning = false;
            SetInputLocked(true);
        }

        public override void _Process(double delta)
        {
            if (!_roundActive)
            {
                return;
            }

            _timeRemaining = Mathf.Max(0f, _timeRemaining - (float)delta);
            EmitSignal(SignalName.RoundTimerTick, _timeRemaining);

            if (_timeRemaining <= 0f)
            {
                ResolveTimeout();
            }
        }

        private void FocusIntroPlayer(CharacterController player, int playerNumber)
        {
            if (_playerOne is null || _playerTwo is null)
            {
                return;
            }

            _playerOne.PlayIntroIdle();
            _playerTwo.PlayIntroIdle();
            player.PlayIntroPose();

            string displayName = player.Data?.DisplayName ?? $"Player {playerNumber}";
            EmitSignal(SignalName.RoundIntroPlayerFocus, player, displayName, playerNumber);
        }

        private void OnFighterKnockedOut(CharacterController loser)
        {
            if (!_roundActive)
            {
                return;
            }

            _roundActive = false;
            CharacterController? winner = loser == _playerOne ? _playerTwo : _playerOne;
            SetInputLocked(true);

            // Play KO sound effect and smoothly fade out background music
            AudioManager.Instance?.PlayKoSfx();
            AudioManager.Instance?.FadeOutMusic(1.8f);

            // Apply dramatic KO pause / hitstop freeze
            Engine.TimeScale = 0.08f;
            var freezeTimer = GetTree().CreateTimer(0.20, processAlways: true, processInPhysics: false, ignoreTimeScale: true);
            freezeTimer.Timeout += () => Engine.TimeScale = 1.0f;

            EmitSignal(SignalName.Knockout, loser, winner!);

            var timer = GetTree().CreateTimer(Constants.Match.KoPauseSeconds);
            timer.Timeout += () => EmitSignal(SignalName.RoundEnded, winner!, false);
        }

        private void ResolveTimeout()
        {
            _roundActive = false;
            SetInputLocked(true);

            if (_playerOne is null || _playerTwo is null)
            {
                EmitSignal(SignalName.RoundEnded, default(CharacterController)!, true);
                return;
            }

            CharacterController? winner = _playerOne.Health.CurrentHealth switch
            {
                var p1Health when p1Health > _playerTwo.Health.CurrentHealth => _playerOne,
                var p1Health when p1Health < _playerTwo.Health.CurrentHealth => _playerTwo,
                _ => null // exact tie is a draw round
            };

            EmitSignal(SignalName.RoundEnded, winner!, true);
        }

        private void SetInputLocked(bool locked)
        {
            if (_playerOne is not null)
            {
                _playerOne.InputLocked = locked;
            }
            if (_playerTwo is not null)
            {
                _playerTwo.InputLocked = locked;
            }
        }
    }
}
