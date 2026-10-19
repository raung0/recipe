namespace Application

open System
open System.IO
open System.Reflection
open Microsoft.Data.Sqlite

type Database(config: ServerConfig) =
    member _.Connect() =
        let options = SqliteConnectionStringBuilder()
        options.DataSource <- config.DatabasePath
        options.ForeignKeys <- true

        let connection = new SqliteConnection(options.ConnectionString)
        connection.Open()
        connection

    member _.Command(connection: SqliteConnection, sql, parameters: (string * obj) list) =
        let cmd = connection.CreateCommand()
        cmd.CommandText <- sql

        for name, value in parameters do
            cmd.Parameters.AddWithValue(name, value) |> ignore

        cmd

    member this.Migrate() =
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath config.DatabasePath))
        |> ignore

        use connection = this.Connect()
        use transaction = connection.BeginTransaction()

        use setup =
            this.Command(connection, "CREATE TABLE IF NOT EXISTS schema_migrations (name TEXT PRIMARY KEY);", [])

        setup.Transaction <- transaction
        setup.ExecuteNonQuery() |> ignore
        let assembly = Assembly.GetExecutingAssembly()

        for resource in
            assembly.GetManifestResourceNames()
            |> Array.filter (fun name -> name.Contains ".migrations." && name.EndsWith ".sql")
            |> Array.sort do
            use check =
                this.Command(
                    connection,
                    "SELECT COUNT(*) FROM schema_migrations WHERE name = $name",
                    [ "$name", box resource ]
                )

            check.Transaction <- transaction

            if Convert.ToInt64(check.ExecuteScalar()) = 0L then
                use stream = assembly.GetManifestResourceStream resource
                use reader = new StreamReader(stream)
                use migration = this.Command(connection, reader.ReadToEnd(), [])
                migration.Transaction <- transaction
                migration.ExecuteNonQuery() |> ignore

                use record =
                    this.Command(
                        connection,
                        "INSERT INTO schema_migrations (name) VALUES ($name)",
                        [ "$name", box resource ]
                    )

                record.Transaction <- transaction
                record.ExecuteNonQuery() |> ignore

        transaction.Commit()
