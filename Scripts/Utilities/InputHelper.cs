using Godot;

namespace FosterFight.Utilities
{
	/// <summary>
	/// Snapshot of a single frame's input state for one character.
	/// Keeping this as a plain struct means combat/movement code never touches
	/// Godot's Input singleton directly, which makes it trivial to swap in
	/// controller support, AI-driven input, or network input later.
	/// </summary>
	public readonly struct FrameInput
	{
		public readonly float Horizontal;
		public readonly bool JumpPressed;
		/// <summary>S key (P1) / Down arrow (P2) / D-Pad Down or Stick Down — held to activate shield block.</summary>
		public readonly bool CrouchHeld;
		public readonly bool Attack1;
		public readonly bool Attack2;
		public readonly bool Attack3;
		public readonly bool PausePressed;
		public readonly bool MoveLeftJustPressed;
		public readonly bool MoveRightJustPressed;

		public FrameInput(
			float horizontal,
			bool jumpPressed,
			bool crouchHeld,
			bool attack1,
			bool attack2,
			bool attack3,
			bool pausePressed,
			bool moveLeftJustPressed,
			bool moveRightJustPressed)
		{
			Horizontal = horizontal;
			JumpPressed = jumpPressed;
			CrouchHeld = crouchHeld;
			Attack1 = attack1;
			Attack2 = attack2;
			Attack3 = attack3;
			PausePressed = pausePressed;
			MoveLeftJustPressed = moveLeftJustPressed;
			MoveRightJustPressed = moveRightJustPressed;
		}

		public static readonly FrameInput None = new(0f, false, false, false, false, false, false, false, false);
	}

	/// <summary>
	/// Reads Godot's Input singleton for a given player and produces a
	/// <see cref="FrameInput"/>. Two independent named-action profiles exist in
	/// project.godot (keyboard only). At runtime, <see cref="ControllerManager"/>
	/// injects device-specific <c>InputEventJoypadButton</c> and
	/// <c>InputEventJoypadMotion</c> events into those same action names whenever
	/// a controller is assigned to a player slot. Godot's Input singleton then
	/// filters joypad events by device automatically, so ReadPlayerOne/Two
	/// transparently support both keyboard and gamepad with zero changes here
	/// or in any gameplay code.
	///
	/// Button layout (set by ControllerManager):
	///   Y / Triangle  → Jump
	///   A / Cross     → Attack 1
	///   B / Circle    → Attack 2
	///   X / Square    → Attack 3
	///   Left Stick + D-Pad → Movement / Crouch
	///   Start / Options    → Pause
	/// </summary>
	public static class InputHelper
	{
		public static FrameInput ReadPlayerOne() => Read(
			Constants.Actions.PlayerOne.MoveLeft, Constants.Actions.PlayerOne.MoveRight,
			Constants.Actions.PlayerOne.Jump, Constants.Actions.PlayerOne.Crouch,
			Constants.Actions.PlayerOne.Attack1, Constants.Actions.PlayerOne.Attack2,
			Constants.Actions.PlayerOne.Attack3);

		public static FrameInput ReadPlayerTwo() => Read(
			Constants.Actions.PlayerTwo.MoveLeft, Constants.Actions.PlayerTwo.MoveRight,
			Constants.Actions.PlayerTwo.Jump, Constants.Actions.PlayerTwo.Crouch,
			Constants.Actions.PlayerTwo.Attack1, Constants.Actions.PlayerTwo.Attack2,
			Constants.Actions.PlayerTwo.Attack3);

		/// <summary>
		/// Reads input for the player slot that owns the given joypad device index.
		/// Delegates to <see cref="ReadPlayerOne"/> or <see cref="ReadPlayerTwo"/>
		/// based on the current <see cref="ControllerManager"/> assignment,
		/// or falls back to P1 keyboard actions if the device is unrecognised.
		/// </summary>
		public static FrameInput ReadDevice(int deviceId)
		{
			var cm = ControllerManager.Instance;
			if (cm is not null)
			{
				if (cm.P1Device == deviceId) return ReadPlayerOne();
				if (cm.P2Device == deviceId) return ReadPlayerTwo();
			}
			return ReadPlayerOne();
		}

		private static FrameInput Read(
			string moveLeft, string moveRight, string jump, string crouch,
			string attack1, string attack2, string attack3)
		{
			return new FrameInput(
				horizontal: Input.GetAxis(moveLeft, moveRight),
				jumpPressed: Input.IsActionJustPressed(jump),
				crouchHeld: Input.IsActionPressed(crouch),
				attack1: Input.IsActionJustPressed(attack1),
				attack2: Input.IsActionJustPressed(attack2),
				attack3: Input.IsActionJustPressed(attack3),
				pausePressed: Input.IsActionJustPressed(Constants.Actions.Pause),
				moveLeftJustPressed: Input.IsActionJustPressed(moveLeft),
				moveRightJustPressed: Input.IsActionJustPressed(moveRight)
			);
		}
	}
}
