using System;
using System.Collections.Generic;
using FosterFight.Utilities;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// Parses human-readable combo strings into token steps and matches them
	/// against FrameInput snapshots.
	///
	/// Syntax:
	///   "a1+a2"          — press attack1 and attack2 together (within buffer window)
	///   "attack1>attack3" — attack1, then attack3 in order
	///
	/// Token aliases (case-insensitive):
	///   a1, attack1, j    → Attack1
	///   a2, attack2, k    → Attack2
	///   a3, attack3, l    → Attack3
	/// </summary>
	public static class ComboInputParser
	{
		public static bool TryParseToken(string raw, out ComboInputToken token)
		{
			token = ComboInputToken.Attack1;
			if (string.IsNullOrWhiteSpace(raw))
			{
				return false;
			}

			switch (raw.Trim().ToLowerInvariant())
			{
				case "a1":
				case "4":
				case "j":
				case "attack1":
				case "attack_1":
					token = ComboInputToken.Attack1;
					return true;
				case "a2":
				case "5":
				case "k":
				case "attack2":
				case "attack_2":
					token = ComboInputToken.Attack2;
					return true;
				case "a3":
				case "6":
				case "l":
				case "attack3":
				case "attack_3":
					token = ComboInputToken.Attack3;
					return true;
				default:
					return false;
			}
		}

		/// <summary>
		/// Parses a combo string into ordered steps. Each step is a set of
		/// tokens that must be pressed on the same frame.
		/// </summary>
		public static List<ComboInputToken[]> ParseSequence(string sequence)
		{
			var steps = new List<ComboInputToken[]>();
			if (string.IsNullOrWhiteSpace(sequence))
			{
				return steps;
			}

			string normalized = sequence.Trim().ToLowerInvariant();
			string[] stepParts = normalized.Split('>', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

			foreach (string stepPart in stepParts)
			{
				string[] tokenParts = stepPart.Split(new char[] { '+', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				var tokens = new List<ComboInputToken>();

				foreach (string tokenPart in tokenParts)
				{
					if (TryParseToken(tokenPart, out ComboInputToken token))
					{
						tokens.Add(token);
					}
				}

				if (tokens.Count > 0)
				{
					steps.Add(tokens.ToArray());
				}
			}

			return steps;
		}

		public static bool MatchesStep(FrameInput input, IReadOnlyList<ComboInputToken> stepTokens)
		{
			if (stepTokens.Count == 0)
			{
				return false;
			}

			foreach (ComboInputToken token in stepTokens)
			{
				if (!IsJustPressed(input, token))
				{
					return false;
				}
			}

			return true;
		}

		public static bool HasAnyAttackJustPressed(FrameInput input) =>
			input.Attack1 || input.Attack2 || input.Attack3;

		public static bool IsJustPressed(FrameInput input, ComboInputToken token) => token switch
		{
			ComboInputToken.Attack1 => input.Attack1,
			ComboInputToken.Attack2 => input.Attack2,
			ComboInputToken.Attack3 => input.Attack3,
			_ => false
		};

		public static AttackInput TokenToAttackInput(ComboInputToken token) => token switch
		{
			ComboInputToken.Attack1 => AttackInput.Attack1,
			ComboInputToken.Attack2 => AttackInput.Attack2,
			ComboInputToken.Attack3 => AttackInput.Attack3,
			_ => AttackInput.Attack1
		};
	}
}
