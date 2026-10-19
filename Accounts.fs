namespace Application

open System
open Microsoft.Data.Sqlite

type Account =
    { Id: int64
      Username: string
      PasswordHash: string
      Role: string }

type Accounts(database: Database) =
    member _.Find(username: string) =
        use connection = database.Connect()

        use cmd =
            database.Command(
                connection,
                "SELECT id, username, password_hash, role FROM accounts WHERE normalized_username = $name",
                [ "$name", box (username.ToUpperInvariant()) ]
            )

        use reader = cmd.ExecuteReader()

        if reader.Read() then
            Some
                { Id = reader.GetInt64(reader.GetOrdinal "id")
                  Username = reader.GetString(reader.GetOrdinal "username")
                  PasswordHash = reader.GetString(reader.GetOrdinal "password_hash")
                  Role = reader.GetString(reader.GetOrdinal "role") }
        else
            None

    member this.Create(username: string, passwordHash: string) =
        use connection = database.Connect()

        use cmd =
            database.Command(
                connection,
                "INSERT INTO accounts (username, normalized_username, password_hash) VALUES ($name, $normalized, $hash)",
                [ "$name", box username
                  "$normalized", box (username.ToUpperInvariant())
                  "$hash", box passwordHash ]
            )

        try
            cmd.ExecuteNonQuery() |> ignore
            this.Find username
        with :? SqliteException as ex when ex.SqliteExtendedErrorCode = 2067 ->
            None

    member _.CreateSession(accountId: int64, expiresAt: DateTimeOffset) =
        let id = Guid.NewGuid().ToString "N"
        use connection = database.Connect()

        use cmd =
            database.Command(
                connection,
                "DELETE FROM sessions WHERE expires_at <= $now; INSERT INTO sessions (id, account_id, expires_at) VALUES ($id, $account, $expires)",
                [ "$now", box (DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                  "$id", box id
                  "$account", box accountId
                  "$expires", box (expiresAt.ToUnixTimeSeconds()) ]
            )

        cmd.ExecuteNonQuery() |> ignore
        id

    member _.HasSession(id: string, accountId: string) =
        use connection = database.Connect()

        use cmd =
            database.Command(
                connection,
                "SELECT COUNT(*) FROM sessions WHERE id = $id AND account_id = $account AND expires_at > $now",
                [ "$id", box id
                  "$account", box accountId
                  "$now", box (DateTimeOffset.UtcNow.ToUnixTimeSeconds()) ]
            )

        Convert.ToInt64(cmd.ExecuteScalar()) = 1L

    member _.DeleteSession(id: string) =
        use connection = database.Connect()

        use cmd =
            database.Command(connection, "DELETE FROM sessions WHERE id = $id", [ "$id", box id ])

        cmd.ExecuteNonQuery() |> ignore
