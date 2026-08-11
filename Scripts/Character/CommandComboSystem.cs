using System.Collections.Generic;
using Godot;
using FosterFight.Utilities;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// Detects resource-authored command inputs (e.g. "j+k") and starts the
	/// matching combo move through CharacterCombat.
	///
	/// Plug-and-play loading order:
	///   1. CharacterData.CommandCombos (explicit assignment)
	///   2. Auto-scan res://Resources/Combos/{characterId}/*.tres
	///   3. Auto-scan res://Resources/Combos/Shared/*.tres
	///
	/// Chord inputs (j+k) use a short input buffer so buttons pressed close
	/// together still register even if not on the exact same frame.
	/// </summary>
	public partial class CommandComboSystem : Node
	{
		[Signal] public delegate void CommandComboStartedEventHandler(string moveName);

		private readonly List<ComboMoveData> _moves = new();
		private readonly List<ComboMoveData> _trackedMoves = new();
		private readonly Dictionary<ComboMoveData, int> _progress = new();
		private readonly ComboInputBuffer _buffer = new();
		private float _sequenceTimeRemaining;

		private static float InputBufferSeconds => Constants.Combat.CommandComboInputBufferSeconds;

		public void LoadForCharacter(CharacterData data)
		{
			_moves.Clear();
			_trackedMoves.Clear();
			_progress.Clear();
			_buffer.Clear();
			_sequenceTimeRemaining = 0f;

			if (data.CommandCombos is not null)
			{
				AddMovesFromSet(data.CommandCombos);
			}

			LoadMovesFromFolder($"res://Resources/Combos/{data.Id}");
			LoadMovesFromFolder("res://Resources/Combos/Shared");

			foreach (ComboMoveData move in _moves)
			{
				var steps = ComboInputParser.ParseSequence(move.InputSequence);
				if (steps.Count > 1)
				{
					_trackedMoves.Add(move);
					_progress[move] = 0;
				}
			}
		}

		public void ResetForNewRound()
		{
			foreach (ComboMoveData move in _trackedMoves)
			{
				_progress[move] = 0;
			}

			_buffer.Clear();
			_sequenceTimeRemaining = 0f;
		}

		public void UpdateBuffer(float delta)
		{
			_buffer.Tick(delta, InputBufferSeconds);
			TickSequenceTimer(delta);
		}

		/// <summary>
		/// Returns true when a command move was started, a sequential step was
		/// registered, or a chord input is waiting in the buffer.
		/// </summary>
		public bool TryExecute(FrameInput input, CharacterCombat combat, CharacterEnergy energy)
		{
			if (combat.IsAttacking)
			{
				return false;
			}

			if (ComboInputParser.HasAnyAttackJustPressed(input))
			{
				_buffer.Record(input);
			}
			else
			{
				return false;
			}

			ComboMoveData? simultaneousMove = FindSimultaneousMove(input);
			if (simultaneousMove is not null)
			{
				return StartMove(simultaneousMove, combat, energy);
			}

			ComboMoveData? sequentialMove = AdvanceSequentialMoves(input, out bool madeProgress);
			if (sequentialMove is not null)
			{
				return StartMove(sequentialMove, combat, energy);
			}

			if (madeProgress || HasPendingSimultaneousChord(input))
			{
				return true;
			}

			return false;
		}

		/// <summary>
		/// Fires a normal attack for buffered inputs that expired without
		/// completing a chord combo (e.g. j alone after the buffer window).
		/// </summary>
		public bool TryReleaseExpiredBuffer(CharacterCombat combat, CharacterEnergy energy)
		{
			if (combat.IsAttacking)
			{
				return false;
			}

			if (!_buffer.TryTakeExpired(InputBufferSeconds, out ComboInputToken token))
			{
				return false;
			}

			return combat.TryStartAttack(ComboInputParser.TokenToAttackInput(token), energy);
		}

		private bool StartMove(ComboMoveData move, CharacterCombat combat, CharacterEnergy energy)
		{
			if (!combat.TryStartCommandMove(move, energy))
			{
				return false;
			}

			var steps = ComboInputParser.ParseSequence(move.InputSequence);
			if (steps.Count == 1)
			{
				_buffer.Consume(steps[0]);
			}
			else
			{
				_buffer.Clear();
			}

			ResetSequentialProgress();
			EmitSignal(SignalName.CommandComboStarted, move.MoveName);
			return true;
		}

		private ComboMoveData? FindSimultaneousMove(FrameInput input)
		{
			foreach (ComboMoveData move in _moves)
			{
				var steps = ComboInputParser.ParseSequence(move.InputSequence);
				if (steps.Count != 1 || steps[0].Length <= 1)
				{
					continue;
				}

				if (ComboInputParser.MatchesStep(input, steps[0])
					|| _buffer.ContainsAllWithinWindow(steps[0], InputBufferSeconds))
				{
					return move;
				}
			}

			return null;
		}

		private bool HasPendingSimultaneousChord(FrameInput input)
		{
			foreach (ComboMoveData move in _moves)
			{
				var steps = ComboInputParser.ParseSequence(move.InputSequence);
				if (steps.Count != 1 || steps[0].Length <= 1)
				{
					continue;
				}

				if (_buffer.ContainsAllWithinWindow(steps[0], InputBufferSeconds))
				{
					continue;
				}

				foreach (ComboInputToken token in steps[0])
				{
					if (ComboInputParser.IsJustPressed(input, token))
					{
						return true;
					}
				}
			}

			return false;
		}

		private ComboMoveData? AdvanceSequentialMoves(FrameInput input, out bool madeProgress)
		{
			ComboMoveData? completedMove = null;
			madeProgress = false;

			foreach (ComboMoveData move in _trackedMoves)
			{
				var steps = ComboInputParser.ParseSequence(move.InputSequence);
				int index = _progress[move];

				if (index >= steps.Count)
				{
					_progress[move] = 0;
					index = 0;
				}

				if (!ComboInputParser.MatchesStep(input, steps[index]))
				{
					_progress[move] = 0;
					continue;
				}

				index++;
				_progress[move] = index;
				_sequenceTimeRemaining = Constants.Combat.CommandComboSequenceSeconds;
				madeProgress = true;

				if (index >= steps.Count)
				{
					completedMove = move;
					_progress[move] = 0;
				}
			}

			return completedMove;
		}

		private void TickSequenceTimer(float delta)
		{
			if (_sequenceTimeRemaining <= 0f)
			{
				return;
			}

			_sequenceTimeRemaining -= delta;
			if (_sequenceTimeRemaining <= 0f)
			{
				ResetSequentialProgress();
			}
		}

		private void ResetSequentialProgress()
		{
			foreach (ComboMoveData move in _trackedMoves)
			{
				_progress[move] = 0;
			}

			_sequenceTimeRemaining = 0f;
		}

		private void AddMovesFromSet(ComboMoveSet set)
		{
			foreach (ComboMoveData move in set.Moves)
			{
				if (move is not null && !_moves.Contains(move))
				{
					_moves.Add(move);
				}
			}
		}

		private void LoadMovesFromFolder(string folderPath)
		{
			using var dir = DirAccess.Open(folderPath);
			if (dir is null)
			{
				return;
			}

			dir.ListDirBegin();
			string entry = dir.GetNext();
			while (entry != string.Empty)
			{
				if (!dir.CurrentIsDir() && entry.EndsWith(".tres"))
				{
					var resource = GD.Load<Resource>($"{folderPath}/{entry}");
					switch (resource)
					{
						case ComboMoveData move when !_moves.Contains(move):
							_moves.Add(move);
							break;
						case ComboMoveSet set:
							AddMovesFromSet(set);
							break;
					}
				}

				entry = dir.GetNext();
			}

			dir.ListDirEnd();
		}
	}
}
