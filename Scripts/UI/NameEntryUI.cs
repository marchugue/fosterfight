using Godot;
using FosterFight.Managers;

namespace FosterFight.UI
{
    /// <summary>
    /// Screen presented before character selection where Player 1 and Player 2 enter their names
    /// to be recorded in the leaderboard upon match completion.
    /// </summary>
    public partial class NameEntryUI : Control
    {
        [Export] public NodePath P1NameInputPath { get; set; } = "%P1NameInput";
        [Export] public NodePath P2NameInputPath { get; set; } = "%P2NameInput";
        [Export] public NodePath ConfirmButtonPath { get; set; } = "%ConfirmButton";
        [Export] public NodePath BackButtonPath { get; set; } = "%BackButton";

        private LineEdit _p1NameInput = null!;
        private LineEdit _p2NameInput = null!;

        public override void _Ready()
        {
            _p1NameInput = GetNode<LineEdit>(P1NameInputPath);
            _p2NameInput = GetNode<LineEdit>(P2NameInputPath);

            _p1NameInput.Text = GameManager.Instance.PlayerOneName;
            _p2NameInput.Text = GameManager.Instance.PlayerTwoName;

            var confirmBtn = GetNodeOrNull<BaseButton>(ConfirmButtonPath);
            if (confirmBtn is not null)
            {
                confirmBtn.Pressed += OnConfirm;
            }

            var backBtn = GetNodeOrNull<BaseButton>(BackButtonPath);
            if (backBtn is not null)
            {
                backBtn.Pressed += OnBack;
            }

            _p1NameInput.TextSubmitted += _ => OnConfirm();
            _p2NameInput.TextSubmitted += _ => OnConfirm();

            _p1NameInput.GrabFocus();

            AudioManager.Instance?.PlayMenuMusic();
        }

        private void OnConfirm()
        {
            string p1 = string.IsNullOrWhiteSpace(_p1NameInput.Text) ? "Player 1" : _p1NameInput.Text.Trim();
            string p2 = string.IsNullOrWhiteSpace(_p2NameInput.Text) ? "Player 2" : _p2NameInput.Text.Trim();

            GameManager.Instance.SetPlayerNames(p1, p2);
            GameManager.Instance.GoToCharacterSelect();
        }

        private void OnBack()
        {
            GameManager.Instance.GoToProgramSelect();
        }
    }
}
