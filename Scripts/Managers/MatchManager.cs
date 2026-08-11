using Godot;
using FosterFight.CharacterSystem;
using FosterFight.Utilities;

namespace FosterFight.Managers
{
    /// <summary>
    /// Top-level conductor for a Battle scene: runs rounds via RoundManager
    /// until one fighter wins enough rounds to take the match (best of 3 by
    /// default), tracks per-match stats needed for the leaderboard, then
    /// hands off to GameManager/LeaderboardManager and leaves for Result.
    /// </summary>
    public partial class MatchManager : Node
    {
        [Signal] public delegate void RoundsScoreChangedEventHandler(int playerOneWins, int playerTwoWins);
        [Signal] public delegate void MatchEndedEventHandler(CharacterController winner);

        [Export] public NodePath PlayerOnePath { get; set; } = "";
        [Export] public NodePath PlayerTwoPath { get; set; } = "";
        [Export] public NodePath RoundManagerPath { get; set; } = "";
        [Export] public int RoundsToWinMatch { get; set; } = Constants.Match.RoundsToWinMatch;

        private CharacterController _playerOne = null!;
        private CharacterController _playerTwo = null!;
        private RoundManager _roundManager = null!;

        public int PlayerOneRoundsWon { get; private set; }
        public int PlayerTwoRoundsWon { get; private set; }

        private int _playerOneHighestCombo;
        private int _playerTwoHighestCombo;
        private float _matchElapsedSeconds;
        private bool _matchActive;
        private int _roundsPlayed;

        public override void _Ready()
        {
            ProcessPriority = -100;
            CallDeferred(MethodName.InitializeMatch);
        }

        private void InitializeMatch()
        {
            _playerOne = GetNode<CharacterController>(PlayerOnePath);
            _playerTwo = GetNode<CharacterController>(PlayerTwoPath);
            _roundManager = GetNode<RoundManager>(RoundManagerPath);

            if (GameManager.Instance.SelectedPlayerOneCharacter is { } p1Data)
            {
                _playerOne = ReplaceOrInitCharacter(p1Data, _playerOne, false);
            }
            if (GameManager.Instance.SelectedPlayerTwoCharacter is { } p2Data)
            {
                _playerTwo = ReplaceOrInitCharacter(p2Data, _playerTwo, true);
            }

            _playerOne.SetOpponent(_playerTwo);
            _playerTwo.SetOpponent(_playerOne);

            var camera = GetNodeOrNull<CameraSystem.BattleCamera>("../BattleCamera");
            camera?.UpdateFighterReferences(_playerOne, _playerTwo);

            var ui = GetNodeOrNull<UI.BattleUI>("../UI/BattleUI");
            ui?.UpdateFighterReferences(_playerOne, _playerTwo);

            _playerOne.Combo.ComboEnded += combo => _playerOneHighestCombo = Mathf.Max(_playerOneHighestCombo, combo);
            _playerTwo.Combo.ComboEnded += combo => _playerTwoHighestCombo = Mathf.Max(_playerTwoHighestCombo, combo);

            _roundManager.Setup(_playerOne, _playerTwo);
            _roundManager.RoundEnded += OnRoundEnded;

            StartNextRound();
        }

        private CharacterController ReplaceOrInitCharacter(CharacterData data, CharacterController existingNode, bool isPlayerTwo)
        {
            var charScene = data.GetCharacterScene();
            if (charScene is not null)
            {
                var parent = existingNode.GetParent();
                Vector2 pos = existingNode.GlobalPosition;
                Vector2 scale = existingNode.Scale;
                string name = existingNode.Name;
                int childIdx = existingNode.GetIndex();

                var newChar = charScene.Instantiate<CharacterController>();
                newChar.Name = name;
                newChar.Position = pos;
                newChar.Scale = scale;
                newChar.IsPlayerTwo = isPlayerTwo;

                existingNode.QueueFree();
                parent.AddChild(newChar);
                parent.MoveChild(newChar, childIdx);

                newChar.InitializeFromData(data);
                return newChar;
            }
            else
            {
                existingNode.IsPlayerTwo = isPlayerTwo;
                existingNode.InitializeFromData(data);
                return existingNode;
            }
        }

        public override void _Process(double delta)
        {
            if (_matchActive)
            {
                _matchElapsedSeconds += (float)delta;
            }
        }

        public override void _PhysicsProcess(double delta)
        {
            CharacterController.SeparateFighters(_playerOne, _playerTwo);
        }

        private void StartNextRound()
        {
            _matchActive = true;
            _roundsPlayed++;

            // Start / Fade in battle BGM for this round
            var audio = AudioManager.Instance;
            if (audio is not null && audio.BattleBgm is not null)
            {
                audio.FadeInMusic(audio.BattleBgm, 1.5f);
            }

            _roundManager.PrepareRound();
            _roundManager.PlayIntroSequence(_roundsPlayed, PlayerOneRoundsWon, PlayerTwoRoundsWon);
        }

        private void OnRoundEnded(CharacterController? winner, bool wasTimeout)
        {
            _matchActive = false;

            if (winner == _playerOne)
            {
                PlayerOneRoundsWon++;
            }
            else if (winner == _playerTwo)
            {
                PlayerTwoRoundsWon++;
            }
            // A null winner is a drawn round (exact health tie on timeout); no score change.

            EmitSignal(SignalName.RoundsScoreChanged, PlayerOneRoundsWon, PlayerTwoRoundsWon);

            // Fade out music on ANY round end (Round 1, Round 2, or Match End)
            AudioManager.Instance?.FadeOutMusic(1.2f);

            if (PlayerOneRoundsWon >= RoundsToWinMatch)
            {
                EndMatch(_playerOne, _playerTwo);
            }
            else if (PlayerTwoRoundsWon >= RoundsToWinMatch)
            {
                EndMatch(_playerTwo, _playerOne);
            }
            else if (_roundsPlayed >= Constants.Match.MaxRoundsInMatch)
            {
                // Safety valve: if max rounds are exhausted without a clean
                // winner (repeated draws), whoever has more round wins takes it.
                var tiebreakWinner = PlayerOneRoundsWon >= PlayerTwoRoundsWon ? _playerOne : _playerTwo;
                var tiebreakLoser = tiebreakWinner == _playerOne ? _playerTwo : _playerOne;
                EndMatch(tiebreakWinner, tiebreakLoser);
            }
            else
            {
                var timer = GetTree().CreateTimer(Constants.Match.RoundEndDelaySeconds);
                timer.Timeout += StartNextRound;
            }
        }

        private void EndMatch(CharacterController winner, CharacterController loser)
        {
            int winnerCombo = winner == _playerOne ? _playerOneHighestCombo : _playerTwoHighestCombo;
            int loserCombo = loser == _playerOne ? _playerOneHighestCombo : _playerTwoHighestCombo;

            string p1CustomName = !string.IsNullOrWhiteSpace(GameManager.Instance.PlayerOneName)
                ? GameManager.Instance.PlayerOneName
                : (winner.Data?.DisplayName ?? "Player 1");
            string p2CustomName = !string.IsNullOrWhiteSpace(GameManager.Instance.PlayerTwoName)
                ? GameManager.Instance.PlayerTwoName
                : (loser.Data?.DisplayName ?? "Player 2");

            string winnerName = winner == _playerOne ? p1CustomName : p2CustomName;
            string loserName = loser == _playerOne ? p1CustomName : p2CustomName;

            // Disambiguate identical names to avoid a
            // SQLite primary-key collision in the Players table.
            bool isMirrorMatch = winnerName == loserName;
            if (isMirrorMatch)
            {
                string p1Suffix = winner == _playerOne ? " (P1)" : " (P2)";
                string p2Suffix = loser == _playerOne ? " (P1)" : " (P2)";
                winnerName += p1Suffix;
                loserName += p2Suffix;
            }

            var snapshot = new MatchResultSnapshot
            {
                WinnerName = winnerName,
                LoserName = loserName,
                WinnerCharacter = winner.Data,
                WinnerRoundsWon = winner == _playerOne ? PlayerOneRoundsWon : PlayerTwoRoundsWon,
                LoserRoundsWon = loser == _playerOne ? PlayerOneRoundsWon : PlayerTwoRoundsWon,
                WinnerHighestCombo = winnerCombo,
                LoserHighestCombo = loserCombo,
                MatchDurationSeconds = _matchElapsedSeconds
            };

            GameManager.Instance.SetLastMatchResult(snapshot);
            LeaderboardManager.Instance.RecordMatchResult(winnerName, winnerCombo, _matchElapsedSeconds, loserName, loserCombo);

            AudioManager.Instance?.PlayMatchWinSfx();
            EmitSignal(SignalName.MatchEnded, winner);

            var timer = GetTree().CreateTimer(Constants.Match.RoundEndDelaySeconds);
            timer.Timeout += GameManager.Instance.GoToResult;
        }
    }
}
