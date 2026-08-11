using Godot;
using FosterFight.Managers;
using FosterFight.Database;
using System.Collections.Generic;

namespace FosterFight.UI
{
	/// <summary>
	/// Controller for Leaderboard.tscn. Pulls ranked player records from LeaderboardManager
	/// and renders them into 3 separate column containers (RankContainer, PlayerContainer, WinsContainer)
	/// with customizable scrollbar, scroll buttons, fonts, colors, and shadows.
	/// Filters: Top Player (Wins), Highest Combo, Fastest Win.
	/// </summary>
	public partial class LeaderboardUI : Control
	{
		public enum SortMode { TopPlayer, HighestCombo, FastestWin }

		[Export] public NodePath ScrollContainerPath { get; set; } = "%ScrollContainer";
		[Export] public NodePath EntriesHBoxPath { get; set; } = "%EntriesHBox";
		[Export] public NodePath RankContainerPath { get; set; } = "%RankContainer";
		[Export] public NodePath PlayerContainerPath { get; set; } = "%PlayerContainer";
		[Export] public NodePath WinsContainerPath { get; set; } = "%WinsContainer";

		[Export] public NodePath WinsTabButtonPath { get; set; } = "%WinsTabButton";
		[Export] public NodePath ComboTabButtonPath { get; set; } = "%ComboTabButton";
		[Export] public NodePath FastestTabButtonPath { get; set; } = "%FastestTabButton";
		[Export] public NodePath BackButtonPath { get; set; } = "%BackButton";
		[Export] public NodePath ScrollUpButtonPath { get; set; } = "%ScrollUpButton";
		[Export] public NodePath ScrollDownButtonPath { get; set; } = "%ScrollDownButton";
		[Export] public NodePath CustomVScrollBarPath { get; set; } = "%CustomVScrollBar";
		[Export] public NodePath Col3HeaderPath { get; set; } = "%Col3Header";
		[Export] public int MaxEntries { get; set; } = 50;

		[ExportGroup("Custom Scrollbar Textures")]
		[Export] public Texture2D? ScrollbarGrabberTexture { get; set; }
		[Export] public Texture2D? ScrollbarTrackTexture { get; set; }

		[ExportGroup("Grabber Sizing & Margins")]
		[Export] public int GhostEntryCount { get; set; } = 50;
		[Export] public float MinGrabberHeight { get; set; } = 40f;
		[Export] public float GrabberMarginLeft { get; set; } = 4f;
		[Export] public float GrabberMarginRight { get; set; } = 4f;
		[Export] public float GrabberMarginTop { get; set; } = 4f;
		[Export] public float GrabberMarginBottom { get; set; } = 4f;

		[ExportGroup("Entries Font & Styling")]
		[Export] public FontFile? EntryFont { get; set; }
		[Export] public int EntryFontSize { get; set; } = 14;
		[Export] public float RowHeight { get; set; } = 42f;
		[Export] public float RowSeparation { get; set; } = 6f;

		[ExportGroup("Entry Colors")]
		[Export] public Color GoldRankColor { get; set; } = new Color(1.0f, 0.84f, 0.0f);
		[Export] public Color SilverRankColor { get; set; } = new Color(0.75f, 0.75f, 0.75f);
		[Export] public Color BronzeRankColor { get; set; } = new Color(0.80f, 0.50f, 0.20f);
		[Export] public Color DefaultRankColor { get; set; } = new Color(0.85f, 0.85f, 0.85f);
		[Export] public Color NameColor { get; set; } = new Color(1.0f, 1.0f, 1.0f);
		[Export] public Color StatColor { get; set; } = new Color(0.4f, 0.85f, 1.0f);

		[ExportGroup("Entry Alignments")]
		[Export] public HorizontalAlignment RankAlignment { get; set; } = HorizontalAlignment.Center;
		[Export] public HorizontalAlignment NameAlignment { get; set; } = HorizontalAlignment.Left;
		[Export] public HorizontalAlignment StatAlignment { get; set; } = HorizontalAlignment.Right;

		[ExportGroup("Entry Font Shadow")]
		[Export] public bool EnableTextShadow { get; set; } = true;
		[Export] public Color ShadowColor { get; set; } = new Color(0, 0, 0, 0.8f);
		[Export] public int ShadowOffsetX { get; set; } = 2;
		[Export] public int ShadowOffsetY { get; set; } = 2;
		[Export] public int ShadowOutlineSize { get; set; } = 4;

		private ScrollContainer _scrollContainer = null!;
		private HBoxContainer _entriesHBox = null!;
		private VBoxContainer _rankContainer = null!;
		private VBoxContainer _playerContainer = null!;
		private VBoxContainer _winsContainer = null!;
		private VScrollBar _customScrollBar = null!;
		private Label? _col3Header;
		private BaseButton? _scrollUpButton;
		private BaseButton? _scrollDownButton;
		private SortMode _mode = SortMode.TopPlayer;

		private AudioStream? _sfxHover;
		private AudioStream? _sfxSelect;

		public override void _Ready()
		{
			_sfxHover = ResourceLoader.Exists("res://Assets/Audio/SFX/hover.mp3")
				? GD.Load<AudioStream>("res://Assets/Audio/SFX/hover.mp3")
				: null;
			_sfxSelect = ResourceLoader.Exists("res://Assets/Audio/SFX/select.mp3")
				? GD.Load<AudioStream>("res://Assets/Audio/SFX/select.mp3")
				: null;

			ScrollbarTrackTexture ??= ResourceLoader.Exists("res://Assets/Sprites/UI/leaderboard/image 244.png")
				? GD.Load<Texture2D>("res://Assets/Sprites/UI/leaderboard/image 244.png") : null;
			ScrollbarGrabberTexture ??= ResourceLoader.Exists("res://Assets/Sprites/UI/leaderboard/image 231.png")
				? GD.Load<Texture2D>("res://Assets/Sprites/UI/leaderboard/image 231.png") : null;

			EntryFont ??= ResourceLoader.Exists("res://Assets/Fonts/Press_Start_2P/PressStart2P-Regular.ttf")
				? GD.Load<FontFile>("res://Assets/Fonts/Press_Start_2P/PressStart2P-Regular.ttf") : null;

			_scrollContainer = GetNode<ScrollContainer>(ScrollContainerPath);
			_entriesHBox = GetNode<HBoxContainer>(EntriesHBoxPath);
			_rankContainer = GetNode<VBoxContainer>(RankContainerPath);
			_playerContainer = GetNode<VBoxContainer>(PlayerContainerPath);
			_winsContainer = GetNode<VBoxContainer>(WinsContainerPath);
			_customScrollBar = GetNode<VScrollBar>(CustomVScrollBarPath);
			_col3Header = GetNodeOrNull<Label>(Col3HeaderPath);

			var internalVBar = _scrollContainer.GetVScrollBar();
			if (internalVBar is not null)
			{
				internalVBar.CustomMinimumSize = Vector2.Zero;
				internalVBar.Modulate = new Color(0, 0, 0, 0);

				internalVBar.Changed += SyncScrollBarProperties;
				internalVBar.ValueChanged += (val) =>
				{
					if (_customScrollBar is not null && !Mathf.IsEqualApprox((float)_customScrollBar.Value, (float)val))
					{
						_customScrollBar.Value = val;
					}
				};
			}

			if (_customScrollBar is not null)
			{
				_customScrollBar.ValueChanged += (val) =>
				{
					if (_scrollContainer is not null)
					{
						_scrollContainer.ScrollVertical = (int)val;
					}
				};
			}

			var winsTab = GetNodeOrNull<BaseButton>(WinsTabButtonPath);
			var comboTab = GetNodeOrNull<BaseButton>(ComboTabButtonPath);
			var fastestTab = GetNodeOrNull<BaseButton>(FastestTabButtonPath);

			if (winsTab is not null) winsTab.Pressed += () => { SetSortMode(SortMode.TopPlayer); };
			if (comboTab is not null) comboTab.Pressed += () => { SetSortMode(SortMode.HighestCombo); };
			if (fastestTab is not null) fastestTab.Pressed += () => { SetSortMode(SortMode.FastestWin); };

			_scrollUpButton = GetNodeOrNull<BaseButton>(ScrollUpButtonPath);
			_scrollDownButton = GetNodeOrNull<BaseButton>(ScrollDownButtonPath);

			if (_scrollUpButton is not null)
			{
				_scrollUpButton.Pressed += () => ScrollBy(-42);
				_scrollUpButton.MouseEntered += PlayHoverSfx;
				_scrollUpButton.ButtonDown += PlaySelectSfx;
			}

			if (_scrollDownButton is not null)
			{
				_scrollDownButton.Pressed += () => ScrollBy(42);
				_scrollDownButton.MouseEntered += PlayHoverSfx;
				_scrollDownButton.ButtonDown += PlaySelectSfx;
			}

			ApplyCustomScrollbarStyle();

			var backButton = GetNodeOrNull<BaseButton>(BackButtonPath);
			if (backButton is not null)
			{
				backButton.Pressed += () => GameManager.Instance.GoToMainMenu();
			}

			Refresh();
		}

		private void SyncScrollBarProperties()
		{
			var internalVBar = _scrollContainer?.GetVScrollBar();
			if (internalVBar is null || _customScrollBar is null) return;

			_customScrollBar.MinValue = internalVBar.MinValue;
			_customScrollBar.MaxValue = internalVBar.MaxValue;
			_customScrollBar.Page = internalVBar.Page;
			_customScrollBar.Step = internalVBar.Step > 0 ? internalVBar.Step : 42;
		}

		private void PlayHoverSfx()
		{
			if (_sfxHover is not null)
			{
				AudioManager.Instance?.PlaySfx(_sfxHover);
			}
		}

		private void PlaySelectSfx()
		{
			if (_sfxSelect is not null)
			{
				AudioManager.Instance?.PlaySfx(_sfxSelect);
			}
		}

		public override void _Process(double delta)
		{
			if (_scrollUpButton is not null && _scrollUpButton.IsPressed())
			{
				ScrollBy((int)(-300 * delta));
			}
			if (_scrollDownButton is not null && _scrollDownButton.IsPressed())
			{
				ScrollBy((int)(300 * delta));
			}
		}

		private void ScrollBy(int deltaY)
		{
			if (_customScrollBar is not null)
			{
				_customScrollBar.Value = Mathf.Clamp(
					_customScrollBar.Value + deltaY,
					_customScrollBar.MinValue,
					Mathf.Max(0, _customScrollBar.MaxValue - _customScrollBar.Page)
				);
			}
			else if (_scrollContainer is not null)
			{
				var vScrollBar = _scrollContainer.GetVScrollBar();
				double maxVal = vScrollBar != null ? (vScrollBar.MaxValue - vScrollBar.Page) : 0;
				if (maxVal < 0) maxVal = 0;

				_scrollContainer.ScrollVertical = Mathf.Clamp(
					_scrollContainer.ScrollVertical + deltaY,
					0,
					(int)maxVal
				);
			}
		}

		private void SetSortMode(SortMode mode)
		{
			_mode = mode;
			Refresh();
		}

		private void Refresh()
		{
			_rankContainer.AddThemeConstantOverride("separation", (int)RowSeparation);
			_playerContainer.AddThemeConstantOverride("separation", (int)RowSeparation);
			_winsContainer.AddThemeConstantOverride("separation", (int)RowSeparation);

			foreach (var child in _rankContainer.GetChildren()) child.QueueFree();
			foreach (var child in _playerContainer.GetChildren()) child.QueueFree();
			foreach (var child in _winsContainer.GetChildren()) child.QueueFree();

			if (_col3Header is not null)
			{
				_col3Header.Text = _mode switch
				{
					SortMode.TopPlayer => "WINS",
					SortMode.HighestCombo => "HIGHEST COMBO",
					SortMode.FastestWin => "FASTEST WIN",
					_ => "STAT"
				};
			}

			var records = _mode switch
			{
				SortMode.TopPlayer => LeaderboardManager.Instance.GetTopPlayersByWins(MaxEntries),
				SortMode.HighestCombo => LeaderboardManager.Instance.GetTopPlayersByCombo(MaxEntries),
				SortMode.FastestWin => LeaderboardManager.Instance.GetTopPlayersByFastestWin(MaxEntries),
				_ => LeaderboardManager.Instance.GetTopPlayersByWins(MaxEntries)
			};

			if (records.Count == 0)
			{
				var emptyLabel = CreateLabel("No matches recorded yet.", DefaultRankColor, HorizontalAlignment.Center);
				_playerContainer.AddChild(emptyLabel);
				EnsureMinimumScrollableHeight(1);
				CallDeferred(nameof(SyncScrollBarProperties));
				return;
			}

			int rank = 1;
			foreach (var record in records)
			{
				// 1. Rank Entry
				Color rankColor = rank switch
				{
					1 => GoldRankColor,
					2 => SilverRankColor,
					3 => BronzeRankColor,
					_ => DefaultRankColor
				};
				var rankLabel = CreateLabel($"#{rank}", rankColor, RankAlignment);
				_rankContainer.AddChild(rankLabel);

				// 2. Player Name Entry
				var nameLabel = CreateLabel(record.PlayerName, NameColor, NameAlignment);
				nameLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
				_playerContainer.AddChild(nameLabel);

				// 3. Stat Entry
				string statText = _mode switch
				{
					SortMode.TopPlayer => $"{record.Wins} W ({record.MatchesPlayed} matches)",
					SortMode.HighestCombo => $"{record.HighestCombo} Hits",
					SortMode.FastestWin => FormatSeconds(record.FastestWinSeconds),
					_ => ""
				};
				var statLabel = CreateLabel(statText, StatColor, StatAlignment);
				_winsContainer.AddChild(statLabel);

				rank++;
			}

			EnsureMinimumScrollableHeight(records.Count);
			CallDeferred(nameof(SyncScrollBarProperties));
		}

		private Label CreateLabel(string text, Color color, HorizontalAlignment alignment)
		{
			var label = new Label
			{
				Text = text,
				CustomMinimumSize = new Vector2(0, RowHeight),
				HorizontalAlignment = alignment,
				VerticalAlignment = VerticalAlignment.Center,
				SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
			};
			label.AddThemeColorOverride("font_color", color);
			label.AddThemeFontSizeOverride("font_size", EntryFontSize);

			if (EntryFont is not null)
			{
				label.AddThemeFontOverride("font", EntryFont);
			}

			if (EnableTextShadow)
			{
				label.AddThemeColorOverride("font_shadow_color", ShadowColor);
				label.AddThemeConstantOverride("shadow_offset_x", ShadowOffsetX);
				label.AddThemeConstantOverride("shadow_offset_y", ShadowOffsetY);
				label.AddThemeConstantOverride("shadow_outline_size", ShadowOutlineSize);
			}

			return label;
		}

		private void EnsureMinimumScrollableHeight(int rowCount)
		{
			int effectiveCount = Mathf.Max(rowCount, GhostEntryCount);
			float contentHeight = effectiveCount * RowHeight + (effectiveCount - 1) * RowSeparation;
			float pageHeight = _scrollContainer.Size.Y > 0 ? _scrollContainer.Size.Y : 400f;
			Vector2 minSize = new Vector2(0, Mathf.Max(contentHeight, pageHeight + 80f));

			_rankContainer.CustomMinimumSize = minSize;
			_playerContainer.CustomMinimumSize = minSize;
			_winsContainer.CustomMinimumSize = minSize;
			_entriesHBox.CustomMinimumSize = minSize;
		}

		private static string FormatSeconds(double? seconds) => seconds.HasValue ? $"{seconds.Value:0.0}s" : "—";

		private void ApplyCustomScrollbarStyle()
		{
			var vScrollBar = _customScrollBar ?? _scrollContainer?.GetVScrollBar();
			if (vScrollBar is null) return;

			vScrollBar.CustomMinimumSize = new Vector2(40, 0);
			vScrollBar.AddThemeConstantOverride("grabber_min_size", (int)MinGrabberHeight);

			if (ScrollbarGrabberTexture is not null)
			{
				var grabberNormal = new StyleBoxTexture
				{
					Texture = ScrollbarGrabberTexture,
					TextureMarginLeft = 2,
					TextureMarginTop = 4,
					TextureMarginRight = 2,
					TextureMarginBottom = 4,
					ExpandMarginLeft = -GrabberMarginLeft,
					ExpandMarginRight = -GrabberMarginRight,
					ExpandMarginTop = -GrabberMarginTop,
					ExpandMarginBottom = -GrabberMarginBottom,
					AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
					AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch
				};

				vScrollBar.AddThemeStyleboxOverride("grabber", grabberNormal);
				vScrollBar.AddThemeStyleboxOverride("grabber_highlight", grabberNormal);
				vScrollBar.AddThemeStyleboxOverride("grabber_pressed", grabberNormal);
			}
			else
			{
				var grabberNormal = new StyleBoxFlat
				{
					BgColor = new Color(0.20f, 0.28f, 0.45f, 0.95f),
					BorderColor = new Color(0.40f, 0.70f, 1.00f, 1.00f),
					BorderWidthLeft = 2,
					BorderWidthTop = 2,
					BorderWidthRight = 2,
					BorderWidthBottom = 2,
					CornerRadiusTopLeft = 6,
					CornerRadiusTopRight = 6,
					CornerRadiusBottomRight = 6,
					CornerRadiusBottomLeft = 6,
					ShadowColor = new Color(0, 0, 0, 0.4f),
					ShadowSize = 3,
					ExpandMarginLeft = -GrabberMarginLeft,
					ExpandMarginRight = -GrabberMarginRight,
					ExpandMarginTop = -GrabberMarginTop,
					ExpandMarginBottom = -GrabberMarginBottom
				};

				vScrollBar.AddThemeStyleboxOverride("grabber", grabberNormal);
				vScrollBar.AddThemeStyleboxOverride("grabber_highlight", grabberNormal);
				vScrollBar.AddThemeStyleboxOverride("grabber_pressed", grabberNormal);
			}

			if (ScrollbarTrackTexture is not null)
			{
				var trackStyle = new StyleBoxTexture
				{
					Texture = ScrollbarTrackTexture,
					AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
					AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch
				};
				vScrollBar.AddThemeStyleboxOverride("scroll", trackStyle);
				vScrollBar.AddThemeStyleboxOverride("scroll_focus", trackStyle);
			}
			else
			{
				var trackStyle = new StyleBoxFlat
				{
					BgColor = new Color(0.06f, 0.08f, 0.13f, 0.85f),
					BorderColor = new Color(0.25f, 0.35f, 0.50f, 0.80f),
					BorderWidthLeft = 1,
					BorderWidthTop = 1,
					BorderWidthRight = 1,
					BorderWidthBottom = 1,
					CornerRadiusTopLeft = 6,
					CornerRadiusTopRight = 6,
					CornerRadiusBottomRight = 6,
					CornerRadiusBottomLeft = 6,
					ContentMarginLeft = 2,
					ContentMarginRight = 2,
					ContentMarginTop = 2,
					ContentMarginBottom = 2
				};

				vScrollBar.AddThemeStyleboxOverride("scroll", trackStyle);
				vScrollBar.AddThemeStyleboxOverride("scroll_focus", trackStyle);
			}
		}
	}
}
