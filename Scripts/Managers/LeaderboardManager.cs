using System;
using System.Collections.Generic;
using Godot;
using FosterFight.Database;

namespace FosterFight.Managers
{
	/// <summary>
	/// Autoload singleton and the ONLY entry point gameplay/UI code should
	/// use to touch persistence. Internally delegates to SQLiteManager and
	/// the two repositories; callers never see SqliteConnection or SQL.
	/// </summary>
	public partial class LeaderboardManager : Node
	{
		public static LeaderboardManager Instance { get; private set; } = null!;

		private SQLiteManager _db = null!;
		private PlayerRepository _players = null!;
		private MatchRepository _matches = null!;

		public override void _Ready()
		{
			Instance = this;
			_db = new SQLiteManager();
			_players = new PlayerRepository(_db);
			_matches = new MatchRepository(_db);
		}

		/// <summary>
		/// Records the outcome of a full match (best-of-3) for both
		/// participants: updates aggregate stats and appends a history row
		/// for each. Call this once, right after a match concludes.
		/// </summary>
		public void RecordMatchResult(string winnerName, int winnerCombo, double winTimeSeconds, string loserName, int loserCombo)
		{
			try
			{
				string playedAt = DateTime.UtcNow.ToString("o");

				_players.UpsertAfterMatch(winnerName, won: true, comboAchieved: winnerCombo, winTimeSeconds: winTimeSeconds, playedAtIso: playedAt);
				_matches.InsertMatch(new MatchRecord
				{
					PlayerName = winnerName,
					Won = true,
					ComboAchieved = winnerCombo,
					WinTimeSeconds = winTimeSeconds,
					PlayedAt = playedAt
				});

				_players.UpsertAfterMatch(loserName, won: false, comboAchieved: loserCombo, winTimeSeconds: null, playedAtIso: playedAt);
				_matches.InsertMatch(new MatchRecord
				{
					PlayerName = loserName,
					Won = false,
					ComboAchieved = loserCombo,
					WinTimeSeconds = null,
					PlayedAt = playedAt
				});
			}
			catch (Exception ex)
			{
				GD.PushError($"LeaderboardManager: failed to record match result: {ex.Message}");
			}
		}

		public List<PlayerRecord> GetTopPlayersByWins(int limit = 10) => _players.GetTopPlayers(limit, "Wins");
		public List<PlayerRecord> GetTopPlayersByCombo(int limit = 10) => _players.GetTopPlayers(limit, "HighestCombo");
		public List<PlayerRecord> GetTopPlayersByFastestWin(int limit = 10) => _players.GetTopPlayers(limit, "FastestWinSeconds");
	}
}
