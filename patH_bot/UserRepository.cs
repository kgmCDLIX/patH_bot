using Microsoft.Data.Sqlite;

namespace patH_bot;

public enum UserState
{
    None = 0,
    WaitingForBirthDate = 1
}

public sealed class UserRecord
{
    public long ChatId { get; set; }
    public DateOnly? BirthDate { get; set; }
    public DateTime? NextSendUtc { get; set; }
    public UserState State { get; set; }
}

public sealed class UserRepository
{
    private readonly string _connectionString;

    public UserRepository(string dbPath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath
        }.ToString();

        Initialize();
    }

    private void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
        """
        CREATE TABLE IF NOT EXISTS users (
            chat_id       INTEGER PRIMARY KEY,
            birth_date    TEXT NULL,
            next_send_utc TEXT NULL,
            state         INTEGER NOT NULL DEFAULT 0
        );
        """;
        command.ExecuteNonQuery();
    }

    public UserRecord GetOrCreate(long chatId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using (var select = connection.CreateCommand())
        {
            select.CommandText =
                "SELECT chat_id, birth_date, next_send_utc, state FROM users WHERE chat_id = $id";
            select.Parameters.AddWithValue("$id", chatId);

            using var reader = select.ExecuteReader();
            if (reader.Read())
            {
                return new UserRecord
                {
                    ChatId = reader.GetInt64(0),
                    BirthDate = reader.IsDBNull(1)
                        ? null
                        : DateOnly.Parse(reader.GetString(1)),
                    NextSendUtc = reader.IsDBNull(2)
                        ? null
                        : DateTime.Parse(
                            reader.GetString(2),
                            null,
                            System.Globalization.DateTimeStyles.RoundtripKind),
                    State = (UserState)reader.GetInt32(3)
                };
            }
        }

        using (var insert = connection.CreateCommand())
        {
            insert.CommandText =
                "INSERT INTO users(chat_id, state) VALUES($id, 0)";
            insert.Parameters.AddWithValue("$id", chatId);
            insert.ExecuteNonQuery();
        }

        return new UserRecord
        {
            ChatId = chatId,
            State = UserState.None
        };
    }

    public void SetState(long chatId, UserState state)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
            "UPDATE users SET state = $state WHERE chat_id = $id";
        command.Parameters.AddWithValue("$id", chatId);
        command.Parameters.AddWithValue("$state", (int)state);
        command.ExecuteNonQuery();
    }

    public void SaveBirthDateAndSchedule(long chatId, DateOnly birthDate, DateTime nextSendUtc)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
        """
        UPDATE users
        SET birth_date = $birth,
            next_send_utc = $next,
            state = 0
        WHERE chat_id = $id;
        """;

        command.Parameters.AddWithValue("$id", chatId);
        command.Parameters.AddWithValue("$birth", birthDate.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$next", nextSendUtc.ToString("O"));
        command.ExecuteNonQuery();
    }

    public List<UserRecord> GetDueUsers(DateTime nowUtc, int limit = 100)
    {
        var result = new List<UserRecord>();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
        """
        SELECT chat_id, birth_date, next_send_utc, state
        FROM users
        WHERE birth_date IS NOT NULL
          AND next_send_utc IS NOT NULL
          AND next_send_utc <= $now
        ORDER BY next_send_utc
        LIMIT $limit;
        """;

        command.Parameters.AddWithValue("$now", nowUtc.ToString("O"));
        command.Parameters.AddWithValue("$limit", limit);

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new UserRecord
            {
                ChatId = reader.GetInt64(0),
                BirthDate = DateOnly.Parse(reader.GetString(1)),
                NextSendUtc = DateTime.Parse(
                    reader.GetString(2),
                    null,
                    System.Globalization.DateTimeStyles.RoundtripKind),
                State = (UserState)reader.GetInt32(3)
            });
        }

        return result;
    }

    public void BumpNextSend(long chatId, DateTime nextSendUtc)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
            "UPDATE users SET next_send_utc = $next WHERE chat_id = $id";
        command.Parameters.AddWithValue("$id", chatId);
        command.Parameters.AddWithValue("$next", nextSendUtc.ToString("O"));
        command.ExecuteNonQuery();
    }
}
