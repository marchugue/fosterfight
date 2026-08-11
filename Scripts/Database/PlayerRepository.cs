using System;
using System.Collections.Generic;
using Godot;
using Microsoft.Data.Sqlite;

namespace FosterFight.Database
{
    /// <summary>Aggregate leaderboard stats for a single player, read from the Players table.</summary>
    public sealed class PlayerRecord
    {
        public string PlayerName { get; init; } = string.Empty;
        public int Wins { get; init; }
        public int Losses { get; init; }
        public int MatchesPlayed { get; init; }
        public int HighestCombo { get; init; }
        public double? FastestWinSeconds { get; init; }
        public string? LastPlayedDate { get; init; }
    }

    /// <summary>
    /// Owns all reads/writes to the Players table. Every query is
    /// parameterized to prevent SQL injection; nothing here builds SQL by
    /// string concatenation.
    /// </summary>
    public sealed class PlayerRepository
    {
        private readonly SQLiteManager _db;

        public PlayerRepository(SQLiteManager db)
        {
            _db = db;
        }

        /// <summary>Inserts a new player row if needed, then updates aggregate stats after a completed match.</summary>
        public void UpsertAfterMatch(string playerName, bool won, int comboAchieved, double? winTimeSeconds, string playedAtIso)
        {
            using var connection = _db.OpenConnection();
            using var transaction = connection.BeginTransaction();

            using (var ensure = connection.CreateCommand())
            {
                ensure.Transaction = transaction;
                ensure.CommandText = @"
                    INSERT OR IGNORE INTO Players (PlayerName, Wins, Losses, MatchesPlayed, HighestCombo, FastestWinSeconds, LastPlayedDate)
                    VALUES ($name, 0, 0, 0, 0, NULL, NULL);";
                ensure.Parameters.AddWithValue("$name", playerName);
                ensure.ExecuteNonQuery();
            }

            using (var update = connection.CreateCommand())
            {
                update.Transaction = transaction;
                update.CommandText = @"
                    UPDATE Players SET
                        Wins = Wins + $winInc,
                        Losses = Losses + $lossInc,
                        MatchesPlayed = MatchesPlayed + 1,
                        HighestCombo = MAX(HighestCombo, $combo),
                        FastestWinSeconds = CASE
                            WHEN $winTime IS NULL THEN FastestWinSeconds
                            WHEN FastestWinSeconds IS NULL THEN $winTime
                            ELSE MIN(FastestWinSeconds, $winTime)
                        END,
                        LastPlayedDate = $playedAt
                    WHERE PlayerName = $name;";
                update.Parameters.AddWithValue("$winInc", won ? 1 : 0);
                update.Parameters.AddWithValue("$lossInc", won ? 0 : 1);
                update.Parameters.AddWithValue("$combo", comboAchieved);
                update.Parameters.AddWithValue("$winTime", (object?)winTimeSeconds ?? DBNull.Value);
                update.Parameters.AddWithValue("$playedAt", playedAtIso);
                update.Parameters.AddWithValue("$name", playerName);
                update.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        public List<PlayerRecord> GetTopPlayers(int limit, string orderByColumn = "Wins")
        {
            string orderByClause = orderByColumn switch
            {
                "Wins" => "Wins DESC",
                "HighestCombo" => "HighestCombo DESC",
                "FastestWinSeconds" => "CASE WHEN FastestWinSeconds IS NULL THEN 1 ELSE 0 END, FastestWinSeconds ASC",
                _ => "Wins DESC"
            };

            var results = new List<PlayerRecord>();
            using var connection = _db.OpenConnection();
            using var command = connection.CreateCommand();
            // column name is validated against a fixed whitelist above, never user input.
            command.CommandText = $@"
                SELECT PlayerName, Wins, Losses, MatchesPlayed, HighestCombo, FastestWinSeconds, LastPlayedDate
                FROM Players
                ORDER BY {orderByClause}
                LIMIT $limit;";
            command.Parameters.AddWithValue("$limit", limit);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                results.Add(new PlayerRecord
                {
                    PlayerName = reader.GetString(0),
                    Wins = reader.GetInt32(1),
                    Losses = reader.GetInt32(2),
                    MatchesPlayed = reader.GetInt32(3),
                    HighestCombo = reader.GetInt32(4),
                    FastestWinSeconds = reader.IsDBNull(5) ? null : reader.GetDouble(5),
                    LastPlayedDate = reader.IsDBNull(6) ? null : reader.GetString(6)
                });
            }
            return results;
        }
    }
}
