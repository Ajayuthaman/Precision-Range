using System;
using MySqlConnector;

namespace PrecisionRange.Persistence
{
    /// <summary>
    /// Writes session results to MySQL in one transaction. The session id is the primary key, so saving a
    /// session again (a retry after a lost connection, for example) replaces it instead of duplicating it.
    /// Tables are created by <c>Database/schema.sql</c>.
    /// </summary>
    public sealed class MySqlResultRepository : IResultRepository
    {
        private const string UpsertShooter =
            "INSERT INTO shooters (shooter_id, display_name) VALUES (@shooter_id, @display_name) " +
            "ON DUPLICATE KEY UPDATE display_name = @display_name";

        private const string UpsertSession =
            "INSERT INTO sessions (session_id, shooter_id, scenario_name, target_distance_m, started_at_utc, ended_at_utc, " +
            "active_duration_s, end_reason, time_limit_s, max_shots, shot_count, hit_count, total_score) " +
            "VALUES (@session_id, @shooter_id, @scenario_name, @target_distance_m, @started_at_utc, @ended_at_utc, " +
            "@active_duration_s, @end_reason, @time_limit_s, @max_shots, @shot_count, @hit_count, @total_score) " +
            "ON DUPLICATE KEY UPDATE shooter_id = @shooter_id, scenario_name = @scenario_name, " +
            "target_distance_m = @target_distance_m, started_at_utc = @started_at_utc, ended_at_utc = @ended_at_utc, " +
            "active_duration_s = @active_duration_s, end_reason = @end_reason, time_limit_s = @time_limit_s, " +
            "max_shots = @max_shots, shot_count = @shot_count, hit_count = @hit_count, total_score = @total_score";

        private const string DeleteShots = "DELETE FROM session_shots WHERE session_id = @session_id";

        private const string InsertShot =
            "INSERT INTO session_shots (session_id, shot_number, shot_id, elapsed_s, fired_at_utc, is_hit, zone_number, points) " +
            "VALUES (@session_id, @shot_number, @shot_id, @elapsed_s, @fired_at_utc, @is_hit, @zone_number, @points)";

        // MySQL server error numbers (see the MySQL error reference).
        private const int AccessDenied = 1045;
        private const int UnknownDatabase = 1049;
        private const int NoSuchTable = 1146;
        private const int UnableToConnect = 1042;

        private readonly string _connectionString;

        public MySqlResultRepository(DatabaseSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (!Enum.TryParse(settings.SslMode, true, out MySqlSslMode sslMode))
            {
                throw new ArgumentException($"SslMode '{settings.SslMode}' is not valid. Use None, Preferred or Required.", nameof(settings));
            }

            var builder = new MySqlConnectionStringBuilder
            {
                Server = settings.Host,
                Port = (uint)settings.Port,
                Database = settings.Database,
                UserID = settings.User,
                Password = settings.Password ?? string.Empty,
                SslMode = sslMode,
                AllowPublicKeyRetrieval = settings.AllowPublicKeyRetrieval,
                ConnectionTimeout = (uint)settings.ConnectTimeoutSeconds,
                DefaultCommandTimeout = 15,
            };

            _connectionString = builder.ConnectionString;
        }

        public void Save(SessionResult result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            try
            {
                using (var connection = new MySqlConnection(_connectionString))
                {
                    connection.Open();
                    using (MySqlTransaction transaction = connection.BeginTransaction())
                    {
                        SessionResultRow session = result.Session;
                        string sessionId = session.SessionId.ToString("D");

                        using (MySqlCommand command = Command(connection, transaction, UpsertShooter))
                        {
                            command.Parameters.AddWithValue("@shooter_id", session.ShooterId);
                            command.Parameters.AddWithValue("@display_name", session.ShooterName);
                            command.ExecuteNonQuery();
                        }

                        using (MySqlCommand command = Command(connection, transaction, UpsertSession))
                        {
                            command.Parameters.AddWithValue("@session_id", sessionId);
                            command.Parameters.AddWithValue("@shooter_id", session.ShooterId);
                            command.Parameters.AddWithValue("@scenario_name", session.ScenarioName);
                            command.Parameters.AddWithValue("@target_distance_m", Math.Round(session.TargetDistanceMetres, 3));
                            command.Parameters.AddWithValue("@started_at_utc", session.StartedAtUtc);
                            command.Parameters.AddWithValue("@ended_at_utc", session.EndedAtUtc);
                            command.Parameters.AddWithValue("@active_duration_s", Math.Round(session.ActiveDurationSeconds, 3));
                            command.Parameters.AddWithValue("@end_reason", session.EndReason);
                            command.Parameters.AddWithValue("@time_limit_s", Math.Round(session.TimeLimitSeconds, 3));
                            command.Parameters.AddWithValue("@max_shots", session.MaxShots);
                            command.Parameters.AddWithValue("@shot_count", session.ShotCount);
                            command.Parameters.AddWithValue("@hit_count", session.HitCount);
                            command.Parameters.AddWithValue("@total_score", session.TotalScore);
                            command.ExecuteNonQuery();
                        }

                        using (MySqlCommand command = Command(connection, transaction, DeleteShots))
                        {
                            command.Parameters.AddWithValue("@session_id", sessionId);
                            command.ExecuteNonQuery();
                        }

                        // One command, with its parameter values replaced for each shot.
                        using (MySqlCommand command = Command(connection, transaction, InsertShot))
                        {
                            foreach (ShotResultRow shot in result.Shots)
                            {
                                command.Parameters.Clear();
                                command.Parameters.AddWithValue("@session_id", sessionId);
                                command.Parameters.AddWithValue("@shot_number", shot.ShotNumber);
                                command.Parameters.AddWithValue("@shot_id", shot.ShotId.ToString("D"));
                                command.Parameters.AddWithValue("@elapsed_s", Math.Round(shot.ElapsedSeconds, 3));
                                command.Parameters.AddWithValue("@fired_at_utc", shot.FiredAtUtc);
                                command.Parameters.AddWithValue("@is_hit", shot.IsHit);
                                command.Parameters.AddWithValue("@zone_number", shot.ZoneNumber);
                                command.Parameters.AddWithValue("@points", shot.Points);
                                command.ExecuteNonQuery();
                            }
                        }

                        transaction.Commit();
                    }
                }
            }
            catch (MySqlException exception)
            {
                throw new ResultSaveException(Describe(exception), exception);
            }
            catch (TimeoutException exception)
            {
                throw new ResultSaveException("the database did not answer in time", exception);
            }
        }

        private static MySqlCommand Command(MySqlConnection connection, MySqlTransaction transaction, string sql) =>
            new MySqlCommand(sql, connection, transaction);

        private static string Describe(MySqlException exception)
        {
            switch (exception.Number)
            {
                case AccessDenied:
                    return "login refused, check User and Password";
                case UnknownDatabase:
                    return "database not found, run Database/schema.sql";
                case NoSuchTable:
                    return "tables missing, run Database/schema.sql";
                case UnableToConnect:
                    return "MySQL server not reachable";
                default:
                    return exception.Message;
            }
        }
    }
}
