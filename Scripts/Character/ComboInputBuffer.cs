using System;
using System.Collections.Generic;
using FosterFight.Utilities;

namespace FosterFight.CharacterSystem
{
	/// <summary>
	/// Stores recent attack button presses so simultaneous combos like "j+k"
	/// can register when buttons are pressed close together, not only same frame.
	/// </summary>
	public sealed class ComboInputBuffer
	{
		private struct Entry
		{
			public ComboInputToken Token;
			public float Age;
		}

		private readonly List<Entry> _entries = new();

		public void Clear() => _entries.Clear();

		public void Record(FrameInput input)
		{
			if (input.Attack1) Add(ComboInputToken.Attack1);
			if (input.Attack2) Add(ComboInputToken.Attack2);
			if (input.Attack3) Add(ComboInputToken.Attack3);
		}

		public void Tick(float delta, float maxAge)
		{
			for (int i = _entries.Count - 1; i >= 0; i--)
			{
				Entry entry = _entries[i];
				entry.Age += delta;
				if (entry.Age > maxAge)
				{
					_entries.RemoveAt(i);
				}
				else
				{
					_entries[i] = entry;
				}
			}
		}

		/// <summary>
		/// True when every required token was pressed within the buffer window
		/// and the presses are close enough together to count as a chord.
		/// </summary>
		public bool ContainsAllWithinWindow(IReadOnlyList<ComboInputToken> required, float windowSeconds)
		{
			if (required.Count == 0)
			{
				return false;
			}

			float minAge = float.MaxValue;
			float maxAge = float.MinValue;

			foreach (ComboInputToken token in required)
			{
				int index = FindNewestEntryIndex(token);
				if (index < 0)
				{
					return false;
				}

				float age = _entries[index].Age;
				minAge = Math.Min(minAge, age);
				maxAge = Math.Max(maxAge, age);
			}

			return maxAge <= windowSeconds && (maxAge - minAge) <= windowSeconds;
		}

		public void Consume(IReadOnlyList<ComboInputToken> tokens)
		{
			foreach (ComboInputToken token in tokens)
			{
				RemoveNewest(token);
			}
		}

		/// <summary>
		/// Releases the oldest buffered input once it has lived for the full
		/// buffer window without completing a chord combo.
		/// </summary>
		public bool TryTakeExpired(float windowSeconds, out ComboInputToken token)
		{
			token = ComboInputToken.Attack1;
			int oldestIndex = -1;
			float oldestAge = -1f;

			for (int i = 0; i < _entries.Count; i++)
			{
				if (_entries[i].Age >= windowSeconds && _entries[i].Age > oldestAge)
				{
					oldestAge = _entries[i].Age;
					oldestIndex = i;
				}
			}

			if (oldestIndex < 0)
			{
				return false;
			}

			token = _entries[oldestIndex].Token;
			_entries.RemoveAt(oldestIndex);
			return true;
		}

		private void Add(ComboInputToken token) =>
			_entries.Add(new Entry { Token = token, Age = 0f });

		private int FindNewestEntryIndex(ComboInputToken token)
		{
			int newestIndex = -1;
			float newestAge = float.MaxValue;

			for (int i = 0; i < _entries.Count; i++)
			{
				if (_entries[i].Token != token)
				{
					continue;
				}

				if (_entries[i].Age < newestAge)
				{
					newestAge = _entries[i].Age;
					newestIndex = i;
				}
			}

			return newestIndex;
		}

		private void RemoveNewest(ComboInputToken token)
		{
			int index = FindNewestEntryIndex(token);
			if (index >= 0)
			{
				_entries.RemoveAt(index);
			}
		}
	}
}
