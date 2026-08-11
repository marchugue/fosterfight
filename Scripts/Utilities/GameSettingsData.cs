using Godot;

namespace FosterFight.Utilities
{
    /// <summary>
    /// Global, non-persistent game configuration authored as a Resource
    /// (Resources/Config/GameSettings.tres) rather than stored in the
    /// leaderboard database. Loaded once by GameManager at startup.
    /// </summary>
    [GlobalClass]
    public partial class GameSettingsData : Resource
    {
        [ExportGroup("Match Rules")]
        [Export] public int RoundsToWinMatch { get; set; } = 2;
        [Export] public float RoundTimeSeconds { get; set; } = 99f;

        [ExportGroup("Audio")]
        [Export(PropertyHint.Range, "0,1,0.01")] public float MasterVolume { get; set; } = 1.0f;
        [Export(PropertyHint.Range, "0,1,0.01")] public float MusicVolume { get; set; } = 0.8f;
        [Export(PropertyHint.Range, "0,1,0.01")] public float SfxVolume { get; set; } = 1.0f;

        [ExportGroup("Display")]
        [Export] public bool Fullscreen { get; set; } = false;
        [Export] public bool ScreenShakeEnabled { get; set; } = true;
    }
}
