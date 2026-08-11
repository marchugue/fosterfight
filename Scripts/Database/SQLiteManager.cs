using System;
using Godot;
using Microsoft.Data.Sqlite;
using FosterFight.Utilities;

namespace FosterFight.Database
{
    /// <summary>
    /// Single responsibility: open connections to the leaderboard SQLite
    /// database and make sure its schema exists. Repositories ask this
    /// class for a connection; they never construct their own connection
    /// string or touch CREATE TABLE statements directly.
    ///
    /// SQLite is used ONLY for leaderboard persistence — never for
    /// gameplay state, configuration, or save files (those live in memory
    /// or as Godot .tres Resources).
    /// </summary>
    public sealed class SQLiteManager
    {
        private readonly string _connectionString;

        public SQLiteManager(string userPath = Constants.Database.LeaderboardDbPath)
        {
            string realPath = ProjectSettings.GlobalizePath(userPath);
            // Ensure the parent directory exists — on Linux the user:// folder may
            // not be created yet on first run. SQLite can create the DB file but
            // cannot create missing intermediate directories.
            string? dir = System.IO.Path.GetDirectoryName(realPath);
            if (!string.IsNullOrEmpty(dir))
            {
                System.IO.Directory.CreateDirectory(dir);
            }
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = realPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Cache = SqliteCacheMode.Shared
            }.ToString();

            EnsureSchema();
        }

        /// <summary>Opens a new connection. Caller is responsible for disposing it (use `using`).</summary>
        public SqliteConnection OpenConnection()
        {
            var connection = new SqliteConnection(_connectionString);
            connection.Open();
            using var pragma = connection.CreateCommand();
            pragma.CommandText = "PRAGMA foreign_keys = ON;";
            pragma.ExecuteNonQuery();
            return connection;
        }

        private void EnsureSchema()
        {
            try
            {
                using var connection = OpenConnection();

                using var players = connection.CreateCommand();
                players.CommandText = @"
                    CREATE TABLE IF NOT EXISTS Players (
                        PlayerName        TEXT PRIMARY KEY NOT NULL,
                        Wins              INTEGER NOT NULL DEFAULT 0,
                        Losses            INTEGER NOT NULL DEFAULT 0,
                        MatchesPlayed     INTEGER NOT NULL DEFAULT 0,
                        HighestCombo      INTEGER NOT NULL DEFAULT 0,
                        FastestWinSeconds REAL,
                        LastPlayedDate    TEXT
                    );";
                players.ExecuteNonQuery();

                using var matches = connection.CreateCommand();
                matches.CommandText = @"
                    CREATE TABLE IF NOT EXISTS Matches (
                        Id             INTEGER PRIMARY KEY AUTOINCREMENT,
                        PlayerName     TEXT NOT NULL,
                        Won            INTEGER NOT NULL,
                        ComboAchieved  INTEGER NOT NULL DEFAULT 0,
                        WinTimeSeconds REAL,
                        PlayedAt       TEXT NOT NULL,
                        FOREIGN KEY (PlayerName) REFERENCES Players(PlayerName)
                    );";
                matches.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                GD.PushError($"SQLiteManager: failed to initialize schema: {ex.Message}");
            }
        }
    }
}
