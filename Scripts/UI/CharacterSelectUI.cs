using System.Collections.Generic;
using Godot;
using FosterFight.CharacterSystem;
using FosterFight.Managers;
using FosterFight.Utilities;

namespace FosterFight.UI
{
	/// <summary>
	/// Keyboard-driven character selection screen with 4 character portrait slots
	/// and live idle preview animations for Player 1 and Player 2.
	///
	/// Uses code-driven slot state styling with 4 distinct visual states:
	/// 1. Not Focused (neither player focusing)
	/// 2. P1 Focus (WASD cursor on slot)
	/// 3. P2 Focus (Arrow cursor on slot)
	/// 4. P1 + P2 Focus (both players focused on the same slot)
	/// </summary>
	public partial class CharacterSelectUI : Control
	{
		private const string CharactersFolder = "res://Resources/Characters";

		[Export] public StyleBox? StyleBoxNotFocused { get; set; }
		[Export] public StyleBox? StyleBoxP1Focus { get; set; }
		[Export] public StyleBox? StyleBoxP2Focus { get; set; }
		[Export] public StyleBox? StyleBoxBothFocus { get; set; }

		[Export] public NodePath PortraitOnePath { get; set; } = "%PortraitOne";
		[Export] public NodePath NameOnePath { get; set; } = "%NameOne";
		[Export] public NodePath IdlePreviewOnePath { get; set; } = "%IdlePreviewOne";

		[Export] public NodePath PortraitTwoPath { get; set; } = "%PortraitTwo";
		[Export] public NodePath NameTwoPath { get; set; } = "%NameTwo";
		[Export] public NodePath IdlePreviewTwoPath { get; set; } = "%IdlePreviewTwo";

		[Export] public NodePath StatusLabelPath { get; set; } = "%StatusLabel";
		[Export] public NodePath BackButtonPath { get; set; } = "%BackButton";

		[Export] public NodePath Slot0Path { get; set; } = "%Slot0";
		[Export] public NodePath Slot1Path { get; set; } = "%Slot1";
		[Export] public NodePath Slot2Path { get; set; } = "%Slot2";
		[Export] public NodePath Slot3Path { get; set; } = "%Slot3";

		[Export] public NodePath SlotContainer0Path { get; set; } = "%SlotContainer0";
		[Export] public NodePath SlotContainer1Path { get; set; } = "%SlotContainer1";
		[Export] public NodePath SlotContainer2Path { get; set; } = "%SlotContainer2";
		[Export] public NodePath SlotContainer3Path { get; set; } = "%SlotContainer3";

		[Export] public NodePath P1IndicatorPath { get; set; } = "%P1SlotIndicator";
		[Export] public NodePath P2IndicatorPath { get; set; } = "%P2SlotIndicator";

		// ---- Audio ----
		/// <summary>Played when a player moves the cursor between roster slots.</summary>
		[Export] public AudioStream? SfxNavigate { get; set; }
		/// <summary>Played when a player confirms their character selection.</summary>
		[Export] public AudioStream? SfxConfirm { get; set; }
		/// <summary>Played when the mouse hovers over a UI button.</summary>
		[Export] public AudioStream? SfxHover { get; set; }

		private readonly List<CharacterData> _roster = new();
		private readonly TextureRect[] _slots = new TextureRect[4];
		private readonly PanelContainer[] _slotContainers = new PanelContainer[4];

		private TextureRect? _p1SlotIndicator;
		private TextureRect? _p2SlotIndicator;

		private int _indexOne;
		private int _indexTwo = 1;
		private bool _confirmedOne;
		private bool _confirmedTwo;

		private const string P1Left  = "move_left";
		private const string P1Right = "move_right";
		private const string P1Up    = "jump";
		private const string P1Down  = "crouch";
		private const string P1Confirm1 = "attack1";
		private const string P1Confirm2 = "attack2";
		private const string P1Confirm3 = "attack3";

		private const string P2Left  = "move_left_p2";
		private const string P2Right = "move_right_p2";
		private const string P2Up    = "jump_p2";
		private const string P2Down  = "crouch_p2";
		private const string P2Confirm1 = "attack1_p2";
		private const string P2Confirm2 = "attack2_p2";
		private const string P2Confirm3 = "attack3_p2";

		private const int GridColumns = 2;

		public override void _Ready()
		{
			LoadRoster();

			_slots[0] = GetNodeOrNull<TextureRect>(Slot0Path)!;
			_slots[1] = GetNodeOrNull<TextureRect>(Slot1Path)!;
			_slots[2] = GetNodeOrNull<TextureRect>(Slot2Path)!;
			_slots[3] = GetNodeOrNull<TextureRect>(Slot3Path)!;

			_slotContainers[0] = GetNodeOrNull<PanelContainer>(SlotContainer0Path)!;
			_slotContainers[1] = GetNodeOrNull<PanelContainer>(SlotContainer1Path)!;
			_slotContainers[2] = GetNodeOrNull<PanelContainer>(SlotContainer2Path)!;
			_slotContainers[3] = GetNodeOrNull<PanelContainer>(SlotContainer3Path)!;

			_p1SlotIndicator = GetNodeOrNull<TextureRect>(P1IndicatorPath) ?? GetNodeOrNull<TextureRect>("%P1SlotIndicator");
			_p2SlotIndicator = GetNodeOrNull<TextureRect>(P2IndicatorPath) ?? GetNodeOrNull<TextureRect>("%P2SlotIndicator");

			if (_p1SlotIndicator is null)
			{
				_p1SlotIndicator = new TextureRect
				{
					Name = "P1SlotIndicator",
					Texture = GD.Load<Texture2D>("res://Assets/Sprites/UI/battleHUD/indicator/Property 1=Variant2.png"),
					ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
					StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
					CustomMinimumSize = new Vector2(48, 48),
					ZIndex = 10,
					MouseFilter = MouseFilterEnum.Ignore
				};
				AddChild(_p1SlotIndicator);
			}

			if (_p2SlotIndicator is null)
			{
				_p2SlotIndicator = new TextureRect
				{
					Name = "P2SlotIndicator",
					Texture = GD.Load<Texture2D>("res://Assets/Sprites/UI/battleHUD/indicator/Property 1=Default.png"),
					ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
					StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
					CustomMinimumSize = new Vector2(48, 48),
					ZIndex = 10,
					MouseFilter = MouseFilterEnum.Ignore
				};
				AddChild(_p2SlotIndicator);
			}

			for (int i = 0; i < 4; i++)
			{
				if (_slots[i] is not null && i < _roster.Count)
				{
					_slots[i].Texture = _roster[i].Portrait;
				}
			}

			if (_roster.Count == 0)
			{
				var statusLabel = GetNodeOrNull<Label>(StatusLabelPath);
				if (statusLabel is not null)
				{
					statusLabel.Text = "No characters found in Resources/Characters/.";
				}
				return;
			}

			if (_roster.Count > 1)
			{
				_indexTwo = 1;
			}

			var backButton = GetNodeOrNull<BaseButton>(BackButtonPath);
			if (backButton is not null)
			{
				backButton.Pressed += () => GameManager.Instance.GoToProgramSelect();
				backButton.MouseEntered += () => Managers.AudioManager.Instance?.PlaySfx(SfxHover!);
			}

			// Listen for controller assignment changes to refresh the hint label.
			if (ControllerManager.Instance is not null)
			{
				ControllerManager.Instance.DeviceAssigned += OnDeviceAssigned;
			}

			// Start or continue menu BGM & play character selection announcer voice line.
			var audio = Managers.AudioManager.Instance;
			if (audio is not null)
			{
				audio.PlayMenuMusic();
				audio.PlaySelectCharacterVoiceSfx();
			}

			RefreshPanels();
			UpdateDeviceHintLabel();
		}

		public override void _Process(double delta)
		{
			UpdateSlotIndicatorPositions();
		}

		private void OnDeviceAssigned(int playerIndex, int deviceId)
		{
			UpdateDeviceHintLabel();
		}

		/// <summary>
		/// Shows which input source each player is currently using.
		/// If an unassigned controller is detected, prompts players to press any button to claim a slot.
		/// </summary>
		private void UpdateDeviceHintLabel()
		{
			var statusLabel = GetNodeOrNull<Label>(StatusLabelPath);
			if (statusLabel is null) return;
			if (_confirmedOne || _confirmedTwo) return; // don't overwrite confirm messages

			var cm = ControllerManager.Instance;
			string p1Source = cm?.GetSourceName(0) ?? "Keyboard (WASD)";
			string p2Source = cm?.GetSourceName(1) ?? "Keyboard (Arrows)";

			// Check if any connected joypad is still unassigned.
			bool anyUnassigned = false;
			if (cm is not null)
			{
				foreach (int id in Input.GetConnectedJoypads())
				{
					if (cm.IsUnassigned(id)) { anyUnassigned = true; break; }
				}
			}

			if (anyUnassigned)
				statusLabel.Text = $"P1: {p1Source} | P2: {p2Source}\nUnassigned controller detected — press any button to claim a slot.";
			else
				statusLabel.Text = $"P1: {p1Source} | P2: {p2Source}";
		}

		public override void _Input(InputEvent @event)
		{
			if (_roster.Count == 0) return;

			var cm = ControllerManager.Instance;

			// ---- 1. Dynamic Device Switching & Slot Claim ----
			if (@event is InputEventKey keyEv && keyEv.Pressed && !keyEv.Echo)
			{
				Key key = keyEv.PhysicalKeycode != Key.None ? keyEv.PhysicalKeycode : keyEv.Keycode;
				if (cm is not null)
				{
					if (IsP1Key(key) && cm.P1Device >= 0)
					{
						cm.AssignKeyboard(0);
					}
					else if (IsP2Key(key) && cm.P2Device >= 0)
					{
						cm.AssignKeyboard(1);
					}
				}
			}
			else if (@event is InputEventJoypadButton joyBtn && joyBtn.Pressed)
			{
				if (cm is not null && cm.IsUnassigned(joyBtn.Device))
				{
					if (!_confirmedOne && cm.P1Device < 0)
					{
						cm.AssignDevice(0, joyBtn.Device);
					}
					else if (!_confirmedTwo && cm.P2Device < 0)
					{
						cm.AssignDevice(1, joyBtn.Device);
					}
				}
			}
			else if (@event is InputEventJoypadMotion joyMotion && Mathf.Abs(joyMotion.AxisValue) > 0.5f)
			{
				if (cm is not null && cm.IsUnassigned(joyMotion.Device))
				{
					if (!_confirmedOne && cm.P1Device < 0)
					{
						cm.AssignDevice(0, joyMotion.Device);
					}
					else if (!_confirmedTwo && cm.P2Device < 0)
					{
						cm.AssignDevice(1, joyMotion.Device);
					}
				}
			}

			// ---- 2. Player 1 Navigation ----
			if (!_confirmedOne)
			{
				if (Input.IsActionJustPressed(P1Left))
				{
					_indexOne = Wrap(_indexOne - 1);
					RefreshPanels();
					PlayNavigateSfx();
				}
				else if (Input.IsActionJustPressed(P1Right))
				{
					_indexOne = Wrap(_indexOne + 1);
					RefreshPanels();
					PlayNavigateSfx();
				}
				else if (Input.IsActionJustPressed(P1Up))
				{
					_indexOne = Wrap(_indexOne - GridColumns);
					RefreshPanels();
					PlayNavigateSfx();
				}
				else if (Input.IsActionJustPressed(P1Down))
				{
					_indexOne = Wrap(_indexOne + GridColumns);
					RefreshPanels();
					PlayNavigateSfx();
				}
				else if (Input.IsActionJustPressed(P1Confirm1) ||
						 Input.IsActionJustPressed(P1Confirm2) ||
						 Input.IsActionJustPressed(P1Confirm3) ||
						 IsP1AcceptPressed(@event))
				{
					Confirm(playerOne: true);
				}
			}

			// ---- 3. Player 2 Navigation ----
			if (!_confirmedTwo)
			{
				if (Input.IsActionJustPressed(P2Left))
				{
					_indexTwo = Wrap(_indexTwo - 1);
					RefreshPanels();
					PlayNavigateSfx();
				}
				else if (Input.IsActionJustPressed(P2Right))
				{
					_indexTwo = Wrap(_indexTwo + 1);
					RefreshPanels();
					PlayNavigateSfx();
				}
				else if (Input.IsActionJustPressed(P2Up))
				{
					_indexTwo = Wrap(_indexTwo - GridColumns);
					RefreshPanels();
					PlayNavigateSfx();
				}
				else if (Input.IsActionJustPressed(P2Down))
				{
					_indexTwo = Wrap(_indexTwo + GridColumns);
					RefreshPanels();
					PlayNavigateSfx();
				}
				else if (Input.IsActionJustPressed(P2Confirm1) ||
						 Input.IsActionJustPressed(P2Confirm2) ||
						 Input.IsActionJustPressed(P2Confirm3) ||
						 IsP2AcceptPressed(@event))
				{
					Confirm(playerOne: false);
				}
			}
		}

		private static bool IsP1Key(Key key) => key is
			Key.W or Key.A or Key.S or Key.D or
			Key.F or Key.G or Key.H or Key.Space;

		private static bool IsP2Key(Key key) => key is
			Key.Up or Key.Down or Key.Left or Key.Right or
			Key.L or Key.Semicolon or Key.Apostrophe or Key.Enter or Key.KpEnter;

		private static bool IsP1AcceptPressed(InputEvent @event)
		{
			if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
			{
				return keyEvent.Keycode == Key.Space || keyEvent.PhysicalKeycode == Key.Space;
			}
			if (@event is InputEventJoypadButton joyBtn && joyBtn.Pressed)
			{
				var cm = ControllerManager.Instance;
				if (cm is not null && cm.P1Device == joyBtn.Device)
				{
					return joyBtn.ButtonIndex is JoyButton.Start or JoyButton.A;
				}
			}
			return false;
		}

		private static bool IsP2AcceptPressed(InputEvent @event)
		{
			if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
			{
				return keyEvent.Keycode is Key.Enter or Key.KpEnter || keyEvent.PhysicalKeycode is Key.Enter or Key.KpEnter;
			}
			if (@event is InputEventJoypadButton joyBtn && joyBtn.Pressed)
			{
				var cm = ControllerManager.Instance;
				if (cm is not null && cm.P2Device == joyBtn.Device)
				{
					return joyBtn.ButtonIndex is JoyButton.Start or JoyButton.A;
				}
			}
			return false;
		}

		private int Wrap(int index) => (index % _roster.Count + _roster.Count) % _roster.Count;

		private void LoadRoster()
		{
			_roster.Clear();
			using var dir = DirAccess.Open(CharactersFolder);
			if (dir is null)
			{
				GD.PushWarning($"CharacterSelectUI: could not open {CharactersFolder}");
				return;
			}

			var fileList = new List<string>();
			dir.ListDirBegin();
			string fileName = dir.GetNext();
			while (fileName != string.Empty)
			{
				if (fileName.EndsWith(".tres"))
				{
					fileList.Add(fileName);
				}
				fileName = dir.GetNext();
			}
			dir.ListDirEnd();

			fileList.Sort();

			foreach (var name in fileList)
			{
				var data = GD.Load<CharacterData>($"{CharactersFolder}/{name}");
				if (data is not null)
				{
					_roster.Add(data);
				}
			}
		}

		private void RefreshPanels()
		{
			if (_roster.Count == 0) return;

			var one = _roster[_indexOne];
			var two = _roster[_indexTwo];

			var portOne = GetNodeOrNull<TextureRect>(PortraitOnePath);
			var nameOne = GetNodeOrNull<Label>(NameOnePath);
			var animOne = GetNodeOrNull<AnimatedSprite2D>(IdlePreviewOnePath);

			var portTwo = GetNodeOrNull<TextureRect>(PortraitTwoPath);
			var nameTwo = GetNodeOrNull<Label>(NameTwoPath);
			var animTwo = GetNodeOrNull<AnimatedSprite2D>(IdlePreviewTwoPath);

			if (portOne is not null) portOne.Texture = one.Portrait;
			if (nameOne is not null) nameOne.Text = one.DisplayName;
			if (animOne is not null && one.Frames is not null)
			{
				animOne.Stop();
				animOne.SpriteFrames = one.Frames;
				string idleAnim = one.GetAnimationName("idle");
				string animToPlay = one.Frames.HasAnimation(idleAnim) ? idleAnim : (one.Frames.HasAnimation("idle") ? "idle" : "");
				if (!string.IsNullOrEmpty(animToPlay))
				{
					animOne.Play(animToPlay);
				}
			}

			if (portTwo is not null) portTwo.Texture = two.Portrait;
			if (nameTwo is not null) nameTwo.Text = two.DisplayName;
			if (animTwo is not null && two.Frames is not null)
			{
				animTwo.Stop();
				animTwo.SpriteFrames = two.Frames;
				string idleAnim = two.GetAnimationName("idle");
				string animToPlay = two.Frames.HasAnimation(idleAnim) ? idleAnim : (two.Frames.HasAnimation("idle") ? "idle" : "");
				if (!string.IsNullOrEmpty(animToPlay))
				{
					animTwo.Play(animToPlay);
				}
			}

			UpdateIndicators();
		}

		private void UpdateIndicators()
		{
			// Manipulate 4 visual slot focus states in code:
			// 1. Not Focused (neither player focusing)
			// 2. P1 Focus (P1 WASD targeting)
			// 3. P2 Focus (P2 Arrow targeting)
			// 4. P1 + P2 Focus (both players on same slot)
			for (int i = 0; i < 4; i++)
			{
				if (_slotContainers[i] is null) continue;

				bool isP1 = (i == _indexOne);
				bool isP2 = (i == _indexTwo);

				if (isP1 && isP2 && StyleBoxBothFocus is not null)
				{
					_slotContainers[i].AddThemeStyleboxOverride("panel", StyleBoxBothFocus);
				}
				else if (isP1 && StyleBoxP1Focus is not null)
				{
					_slotContainers[i].AddThemeStyleboxOverride("panel", StyleBoxP1Focus);
				}
				else if (isP2 && StyleBoxP2Focus is not null)
				{
					_slotContainers[i].AddThemeStyleboxOverride("panel", StyleBoxP2Focus);
				}
				else if (StyleBoxNotFocused is not null)
				{
					_slotContainers[i].AddThemeStyleboxOverride("panel", StyleBoxNotFocused);
				}
			}

			UpdateSlotIndicatorPositions();
		}

		private void UpdateSlotIndicatorPositions()
		{
			if (_roster.Count == 0) return;
			if (_p1SlotIndicator is null || _p2SlotIndicator is null) return;

			if (_indexOne < 0 || _indexOne >= _slotContainers.Length) return;
			if (_indexTwo < 0 || _indexTwo >= _slotContainers.Length) return;

			var container1 = _slotContainers[_indexOne];
			var container2 = _slotContainers[_indexTwo];

			if (container1 is null || container2 is null) return;

			Rect2 rect1 = container1.GetGlobalRect();
			Rect2 rect2 = container2.GetGlobalRect();

			if (rect1.Size.X <= 0 || rect1.Size.Y <= 0) return;
			if (rect2.Size.X <= 0 || rect2.Size.Y <= 0) return;

			Vector2 indicatorSize1 = _p1SlotIndicator.Size;
			if (indicatorSize1.X <= 0 || indicatorSize1.Y <= 0) indicatorSize1 = new Vector2(48, 48);

			Vector2 indicatorSize2 = _p2SlotIndicator.Size;
			if (indicatorSize2.X <= 0 || indicatorSize2.Y <= 0) indicatorSize2 = new Vector2(48, 48);

			if (_indexOne == _indexTwo)
			{
				// Both players targeting the same character slot: place indicators side-by-side at top of slot
				float p1CenterX = rect1.Position.X + rect1.Size.X * 0.28f;
				float p1TopY = rect1.Position.Y - indicatorSize1.Y * 0.45f;
				_p1SlotIndicator.GlobalPosition = new Vector2(p1CenterX - indicatorSize1.X * 0.5f, p1TopY);

				float p2CenterX = rect1.Position.X + rect1.Size.X * 0.72f;
				float p2TopY = rect1.Position.Y - indicatorSize2.Y * 0.45f;
				_p2SlotIndicator.GlobalPosition = new Vector2(p2CenterX - indicatorSize2.X * 0.5f, p2TopY);
			}
			else
			{
				// Player 1 centered at top of P1's slot character
				float p1CenterX = rect1.Position.X + rect1.Size.X * 0.5f;
				float p1TopY = rect1.Position.Y - indicatorSize1.Y * 0.45f;
				_p1SlotIndicator.GlobalPosition = new Vector2(p1CenterX - indicatorSize1.X * 0.5f, p1TopY);

				// Player 2 centered at top of P2's slot character
				float p2CenterX = rect2.Position.X + rect2.Size.X * 0.5f;
				float p2TopY = rect2.Position.Y - indicatorSize2.Y * 0.45f;
				_p2SlotIndicator.GlobalPosition = new Vector2(p2CenterX - indicatorSize2.X * 0.5f, p2TopY);
			}

			_p1SlotIndicator.Visible = true;
			_p2SlotIndicator.Visible = true;
		}

		private void Confirm(bool playerOne)
		{
			if (playerOne) _confirmedOne = true;
			else           _confirmedTwo = true;

			// Play confirm SFX.
			if (SfxConfirm is not null)
			{
				Managers.AudioManager.Instance?.PlaySfx(SfxConfirm);
			}

			var cm = ControllerManager.Instance;
			string p1Src = cm?.GetSourceName(0) ?? "Keyboard (WASD)";
			string p2Src = cm?.GetSourceName(1) ?? "Keyboard (Arrows)";

			var statusLabel = GetNodeOrNull<Label>(StatusLabelPath);
			if (statusLabel is not null)
			{
				statusLabel.Text = _confirmedOne && _confirmedTwo
					? "Both players ready! Starting..."
					: (_confirmedOne
						? $"P1 ready [{p1Src}] — waiting on P2 [{p2Src}]"
						: $"P2 ready [{p2Src}] — waiting on P1 [{p1Src}]");
			}

			if (_confirmedOne && _confirmedTwo)
			{
				GameManager.Instance.SetSelectedCharacters(_roster[_indexOne], _roster[_indexTwo]);

				// Smoothly fade out menu music over 0.8 seconds before entering battle
				Managers.AudioManager.Instance?.FadeOutMusic(0.8f);

				var transitionTimer = GetTree().CreateTimer(0.8);
				transitionTimer.Timeout += () => GameManager.Instance.GoToBattle();
			}
		}

		private void PlayNavigateSfx()
		{
			if (SfxNavigate is not null)
			{
				Managers.AudioManager.Instance?.PlaySfx(SfxNavigate);
			}
		}
	}
}
