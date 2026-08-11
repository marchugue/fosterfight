using Godot;
using FosterFight.Managers;

namespace FosterFight.UI
{
    /// <summary>
    /// Controller for ProgramSelect.tscn — the match-mode screen that sits
    /// between the main menu and character select (choose Versus locally,
    /// with CPU as a clearly-marked future extension point per the
    /// project's "Future improvements" roadmap in README.md).
    /// This script was added beyond the original file list because
    /// ProgramSelect.tscn needs *some* controller; it follows the same
    /// thin-wiring pattern as the other UI scripts.
    /// </summary>
    public partial class ProgramSelectUI : Control
    {
        [Export] public NodePath VersusButtonPath { get; set; } = "%VersusButton";
        [Export] public NodePath CpuButtonPath { get; set; } = "%CpuButton";
        [Export] public NodePath BackButtonPath { get; set; } = "%BackButton";

        public override void _Ready()
        {
            var versusButton = GetNode<Button>(VersusButtonPath);
            versusButton.Pressed += OnVersusPressed;
            versusButton.GrabFocus();

            GetNode<Button>(BackButtonPath).Pressed += OnBackPressed;

            var cpuButton = GetNode<Button>(CpuButtonPath);
            cpuButton.Disabled = true;
            cpuButton.TooltipText = "CPU opponents are planned — see README's Future Improvements.";
        }

        private void OnVersusPressed() => GameManager.Instance.GoToNameEntry();

        private void OnBackPressed() => GameManager.Instance.GoToMainMenu();
    }
}
