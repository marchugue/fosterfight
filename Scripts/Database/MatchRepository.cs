using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace FosterFight.Database
{
    /// <summary>A single completed match's outcome for one player.</summary>
    public sealed class MatchRecord
    {
        public string PlayerName { get; init; } = string.Empty;
        public bool Won { get; init; }
        public int ComboAchieved { get; init; }
        public double? WinTimeSeconds { get; init; }
        public string PlayedAt { get; init; } = string.Empty;
    }

    /// <summary>
    /// Owns all reads/writes to the Matches table (the append-only match
    /// history log). PlayerRepository derives aggregate stats separately;
    /// this repository is only concerned with individual match rows.
    /// </summary>
    public sealed class MatchRepository
    {
        private readonly SQLiteManager _db;

        public MatchRepository(SQLiteManager db)
        {
            _db = db;
        }

        public void InsertMatch(MatchRecord record)
        {
            using var connection = _db.OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = @"
                INSERT INTO Matches (PlayerName, Won, ComboAchieved, WinTimeSeconds, PlayedAt)
                VALUES ($name, $won, $combo, $winTime, $playedAt);";
            command.Parameters.AddWithValue("$name", record.PlayerName);
            command.Parameters.AddWithValue("$won", record.Won ? 1 : 0);
            command.Parameters.AddWithValue("$combo", record.ComboAchieved);
            command.Parameters.AddWithValue("$winTime", (object?)record.WinTimeSeconds ?? System.DBNull.Value);
            command.Parameters.AddWithValue("$playedAt", record.PlayedAt);
            command.ExecuteNonQuery();
        }

        public List<MatchRecord> GetRecentMatches(string playerName, int limit = 10)
        {
            var results = new List<MatchRecord>();
            using var connection = _db.OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = @"
                SELECT PlayerName, Won, ComboAchieved, WinTimeSeconds, PlayedAt
                FROM Matches
                WHERE PlayerName = $name
                ORDER BY PlayedAt DESC
                LIMIT $limit;";
            command.Parameters.AddWithValue("$name", playerName);
            command.Parameters.AddWithValue("$limit", limit);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                results.Add(new MatchRecord
                {
                    PlayerName = reader.GetString(0),
                    Won = reader.GetInt32(1) == 1,
                    ComboAchieved = reader.GetInt32(2),
                    WinTimeSeconds = reader.IsDBNull(3) ? null : reader.GetDouble(3),
                    PlayedAt = reader.GetString(4)
                });
            }
            return results;
        }
    }
}
