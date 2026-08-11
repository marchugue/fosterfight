using Godot;
using System.Collections.Generic;

namespace FosterFight.Utilities
{
	/// <summary>
	/// Autoload singleton that manages gamepad/controller assignments for each player slot.
	///
	/// On startup it scans for already-connected joypads and auto-assigns the first to P1,
	/// the second to P2. When a device is assigned, it injects device-specific
	/// InputEventJoypadButton / InputEventJoypadMotion events into that player's existing
	/// named actions in Godot's InputMap. Because InputHelper.ReadPlayerOne/Two() query
	/// those same action names, controller input is transparent to all gameplay code.
	///
	/// Button layout (XInput / PlayStation):
	///   A / Cross     → Attack 1 (light)
	///   B / Circle    → Attack 2 (medium)
	///   X / Square    → Attack 3 (heavy)
	///   Y / Triangle  → Jump
	///   D-Pad + Left Stick → Movement
	///   Start / Options    → Pause
	/// </summary>
	public partial class ControllerManager : Node
	{
		public static ControllerManager Instance { get; private set; } = null!;

		[Signal] public delegate void DeviceAssignedEventHandler(int playerIndex, int deviceId);
		[Signal] public delegate void DeviceDisconnectedEventHandler(int deviceId);

		/// <summary>Joypad device index for P1. -1 = keyboard only.</summary>
		public int P1Device { get; private set; } = -1;
		/// <summary>Joypad device index for P2. -1 = keyboard only.</summary>
		public int P2Device { get; private set; } = -1;

		// Action name arrays indexed by slot position (must match _ActionIndex* constants).
		private static readonly string[] _p1Actions =
		{
			Constants.Actions.PlayerOne.MoveLeft,   // 0
			Constants.Actions.PlayerOne.MoveRight,  // 1
			Constants.Actions.PlayerOne.Jump,       // 2
			Constants.Actions.PlayerOne.Crouch,     // 3
			Constants.Actions.PlayerOne.Attack1,    // 4
			Constants.Actions.PlayerOne.Attack2,    // 5
			Constants.Actions.PlayerOne.Attack3,    // 6
		};

		private static readonly string[] _p2Actions =
		{
			Constants.Actions.PlayerTwo.MoveLeft,   // 0
			Constants.Actions.PlayerTwo.MoveRight,  // 1
			Constants.Actions.PlayerTwo.Jump,       // 2
			Constants.Actions.PlayerTwo.Crouch,     // 3
			Constants.Actions.PlayerTwo.Attack1,    // 4
			Constants.Actions.PlayerTwo.Attack2,    // 5
			Constants.Actions.PlayerTwo.Attack3,    // 6
		};

		// Slot indices within the action name arrays above.
		private const int SlotMoveLeft  = 0;
		private const int SlotMoveRight = 1;
		private const int SlotJump      = 2;
		private const int SlotCrouch    = 3;
		private const int SlotAttack1   = 4;
		private const int SlotAttack2   = 5;
		private const int SlotAttack3   = 6;

		public override void _Ready()
		{
			Instance = this;
			Input.JoyConnectionChanged += OnJoyConnectionChanged;
			// Device assignment is handled by CharacterSelectUI's input detection,
			// not pre-assigned here, so players choose keyboard or controller naturally.
		}

		// ---------------------------------------------------------------
		// Public API
		// ---------------------------------------------------------------

		/// <summary>
		/// Assigns a joypad device to a player slot. Wires its buttons and axes into
		/// that player's InputMap actions so all existing gameplay code picks it up
		/// transparently. Replaces any previous joypad binding on that slot.
		/// </summary>
		public void AssignDevice(int playerIndex, int deviceId)
		{
			string[] actions = playerIndex == 0 ? _p1Actions : _p2Actions;
			RemoveJoypadEvents(actions);

			if (playerIndex == 0) P1Device = deviceId;
			else P2Device = deviceId;

			AddJoypadEventsToActions(actions, deviceId);
			EnsurePauseButton(deviceId);

			GD.Print($"[ControllerManager] Device {deviceId} " +
					 $"({Input.GetJoyName(deviceId)}) → P{playerIndex + 1}.");
			EmitSignal(SignalName.DeviceAssigned, playerIndex, deviceId);
		}

		/// <summary>Reverts a player slot to keyboard-only, stripping its joypad bindings.</summary>
		public void AssignKeyboard(int playerIndex)
		{
			string[] actions = playerIndex == 0 ? _p1Actions : _p2Actions;
			RemoveJoypadEvents(actions);
			if (playerIndex == 0) P1Device = -1;
			else P2Device = -1;
			EmitSignal(SignalName.DeviceAssigned, playerIndex, -1);
		}

		/// <summary>Returns true if the given device is not yet assigned to any player slot.</summary>
		public bool IsUnassigned(int deviceId) => P1Device != deviceId && P2Device != deviceId;

		/// <summary>Human-readable input source name for a player slot (for UI display).</summary>
		public string GetSourceName(int playerIndex)
		{
			int device = playerIndex == 0 ? P1Device : P2Device;
			if (device < 0)
				return playerIndex == 0 ? "Keyboard (WASD)" : "Keyboard (Arrows)";

			string name = Input.GetJoyName(device);
			return string.IsNullOrEmpty(name) ? $"Controller {device}" : name;
		}

		// ---------------------------------------------------------------
		// Internal — auto-assignment + disconnect handling
		// ---------------------------------------------------------------

		private void TryAutoAssign(int deviceId)
		{
			if (P1Device == deviceId || P2Device == deviceId) return;

			if (P1Device < 0)
				AssignDevice(0, deviceId);
			else if (P2Device < 0)
				AssignDevice(1, deviceId);
		}

		private void HandleDisconnect(int deviceId)
		{
			if (P1Device == deviceId)
			{
				RemoveJoypadEvents(_p1Actions);
				P1Device = -1;
				GD.Print($"[ControllerManager] Device {deviceId} (P1) disconnected — reverts to keyboard.");
				EmitSignal(SignalName.DeviceAssigned, 0, -1);
			}
			else if (P2Device == deviceId)
			{
				RemoveJoypadEvents(_p2Actions);
				P2Device = -1;
				GD.Print($"[ControllerManager] Device {deviceId} (P2) disconnected — reverts to keyboard.");
				EmitSignal(SignalName.DeviceAssigned, 1, -1);
			}
			EmitSignal(SignalName.DeviceDisconnected, deviceId);
		}

		private void OnJoyConnectionChanged(long deviceId, bool connected)
		{
			int id = (int)deviceId;
			// Only handle disconnects here; connections are handled by CharacterSelectUI input detection.
			if (!connected) HandleDisconnect(id);
		}

		// ---------------------------------------------------------------
		// Internal — InputMap wiring
		// ---------------------------------------------------------------

		private static void RemoveJoypadEvents(string[] actions)
		{
			foreach (string action in actions)
			{
				var toRemove = new List<InputEvent>();
				foreach (var evt in InputMap.ActionGetEvents(action))
				{
					if (evt is InputEventJoypadButton || evt is InputEventJoypadMotion)
						toRemove.Add(evt);
				}
				foreach (var evt in toRemove)
					InputMap.ActionEraseEvent(action, evt);
			}
		}

		/// <summary>
		/// Registers all joypad button and axis events for the given device ID
		/// into the supplied action name array.
		///
		/// Layout: Y=Jump, A=Attack1, B=Attack2, X=Attack3
		/// Both D-Pad and Left Stick are active simultaneously.
		/// Deadzone is inherited from each action's existing project.godot setting (0.2).
		/// </summary>
		private static void AddJoypadEventsToActions(string[] actions, int device)
		{
			// Axis helper: binds a joypad axis direction to an action.
			// AxisValue of +1 = positive axis direction, -1 = negative.
			static InputEventJoypadMotion MakeAxis(int dev, JoyAxis axis, float value) =>
				new() { Device = dev, Axis = axis, AxisValue = value };

			// Button helper.
			static InputEventJoypadButton MakeBtn(int dev, JoyButton btn) =>
				new() { Device = dev, ButtonIndex = btn, Pressed = true };

			// Move Left — Left Stick left + D-Pad Left
			InputMap.ActionAddEvent(actions[SlotMoveLeft],  MakeAxis(device, JoyAxis.LeftX, -1f));
			InputMap.ActionAddEvent(actions[SlotMoveLeft],  MakeBtn(device,  JoyButton.DpadLeft));

			// Move Right — Left Stick right + D-Pad Right
			InputMap.ActionAddEvent(actions[SlotMoveRight], MakeAxis(device, JoyAxis.LeftX, 1f));
			InputMap.ActionAddEvent(actions[SlotMoveRight], MakeBtn(device,  JoyButton.DpadRight));

			// Jump — Y/Triangle, D-Pad Up, Left Stick up
			InputMap.ActionAddEvent(actions[SlotJump], MakeBtn(device,  JoyButton.Y));
			InputMap.ActionAddEvent(actions[SlotJump], MakeBtn(device,  JoyButton.DpadUp));
			InputMap.ActionAddEvent(actions[SlotJump], MakeAxis(device, JoyAxis.LeftY, -1f));

			// Crouch/Block — D-Pad Down, Left Stick down
			InputMap.ActionAddEvent(actions[SlotCrouch], MakeBtn(device,  JoyButton.DpadDown));
			InputMap.ActionAddEvent(actions[SlotCrouch], MakeAxis(device, JoyAxis.LeftY, 1f));

			// Attack 1 — A / Cross
			InputMap.ActionAddEvent(actions[SlotAttack1], MakeBtn(device, JoyButton.A));

			// Attack 2 — B / Circle
			InputMap.ActionAddEvent(actions[SlotAttack2], MakeBtn(device, JoyButton.B));

			// Attack 3 — X / Square
			InputMap.ActionAddEvent(actions[SlotAttack3], MakeBtn(device, JoyButton.X));
		}

		/// <summary>Adds the Start/Options button for a device to the shared "pause" action if not already present.</summary>
		private static void EnsurePauseButton(int device)
		{
			foreach (var evt in InputMap.ActionGetEvents(Constants.Actions.Pause))
			{
				if (evt is InputEventJoypadButton jb &&
					jb.ButtonIndex == JoyButton.Start &&
					jb.Device == device)
					return; // already wired
			}
			InputMap.ActionAddEvent(Constants.Actions.Pause,
				new InputEventJoypadButton { Device = device, ButtonIndex = JoyButton.Start, Pressed = true });
		}
	}
}
