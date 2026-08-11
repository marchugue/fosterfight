using Godot;
using FosterFight.Utilities;

namespace FosterFight.UI
{
    /// <summary>
    /// Controller for the reusable Scenes/Components/Timer.tscn — displays
    /// the round countdown. See the note in HealthBarComponent.cs about why
    /// this small script exists outside the original Scripts/UI list.
    /// </summary>
    public partial class TimerComponent : Control
    {
        [Export] public NodePath LabelPath { get; set; } = "%TimeLabel";

        private Label _label = null!;

        public override void _Ready()
        {
            _label = GetNode<Label>(LabelPath);
        }

        public void SetTime(float remainingSeconds)
        {
            _label.Text = remainingSeconds.ToTimerLabel();
        }
    }
}
