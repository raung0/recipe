namespace Application

open System.IO
open System.Threading
open System
open ImageMagick
open Microsoft.Data.Sqlite

type PhotoImage =
    { Bytes: byte array
      Width: int
      Height: int }

type RecipePhoto = { Id: int64; Width: int; Height: int }

module PhotoImage =
    let maxBytes = 10L * 1024L * 1024L
    let maxUploads = 5

    let private workers = new SemaphoreSlim 2

    let private format (bytes: byte array) =
        let startsAt offset (signature: byte array) =
            bytes.Length >= offset + signature.Length
            && signature |> Array.mapi (fun i b -> bytes[offset + i] = b) |> Array.forall id

        if startsAt 0 [| 0xFFuy; 0xD8uy; 0xFFuy |] then
            Some MagickFormat.Jpeg
        elif startsAt 0 [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 0x0Duy; 0x0Auy; 0x1Auy; 0x0Auy |] then
            Some MagickFormat.Png
        elif startsAt 0 "RIFF"B && startsAt 8 "WEBP"B then
            Some MagickFormat.WebP
        else
            None

    let prepare (stream: Stream) (cancellation: CancellationToken) =
        task {
            do! workers.WaitAsync cancellation

            try
                use input = new MemoryStream(int stream.Length)
                do! stream.CopyToAsync(input, cancellation)
                let bytes = input.ToArray()
                let invalid = Error "Choose a valid JPEG, PNG, or WebP photo."

                match format bytes with
                | None -> return invalid
                | Some imageFormat ->
                    try
                        let settings =
                            MagickReadSettings(Format = imageFormat, FrameIndex = 0u, FrameCount = 1u)

                        use image = new MagickImage()
                        image.Ping(bytes, settings)

                        if image.Width = 0u || image.Height = 0u then
                            return invalid
                        elif uint64 image.Width * uint64 image.Height > 25000000UL then
                            return Error "Choose a photo of 25 megapixels or less."
                        else
                            cancellation.ThrowIfCancellationRequested()
                            image.Read(bytes, settings)
                            image.AutoOrient()

                            if max image.Width image.Height > 1600u then
                                image.Resize(1600u, 1600u)

                            image.ColorSpace <- ColorSpace.sRGB
                            image.Strip()
                            image.Quality <- 82u

                            return
                                Ok
                                    { Bytes = image.ToByteArray MagickFormat.WebP
                                      Width = int image.Width
                                      Height = int image.Height }
                    with :? MagickException ->
                        return invalid
            finally
                workers.Release() |> ignore
        }

type RecipePhotos(database: Database) =
    member _.Apply
        (
            connection,
            transaction: SqliteTransaction,
            recipeId: int64,
            revisionId: int64,
            uploader: int64,
            removed: Set<int64>,
            added: PhotoImage list
        ) =
        let recordChange visible photoId =
            use cmd =
                database.Command(
                    connection,
                    "INSERT INTO recipe_photo_changes (revision_id, photo_id, visible) VALUES ($revision, $photo, $visible)",
                    [ "$revision", box revisionId; "$photo", box photoId; "$visible", box visible ]
                )

            cmd.Transaction <- transaction
            cmd.ExecuteNonQuery() |> ignore

        for id in removed do
            use cmd =
                database.Command(
                    connection,
                    "UPDATE recipe_photos SET removed = 1 WHERE recipe_id = $recipe AND id = $id AND removed = 0",
                    [ "$recipe", box recipeId; "$id", box id ]
                )

            cmd.Transaction <- transaction

            if cmd.ExecuteNonQuery() = 1 then
                recordChange 0 id

        for photo in added do
            use cmd =
                database.Command(
                    connection,
                    "INSERT INTO recipe_photos (recipe_id, uploader_id, width, height, image) VALUES ($recipe, $uploader, $width, $height, $image) RETURNING id",
                    [ "$recipe", box recipeId
                      "$uploader", box uploader
                      "$width", box photo.Width
                      "$height", box photo.Height
                      "$image", box photo.Bytes ]
                )

            cmd.Transaction <- transaction
            recordChange 1 (Convert.ToInt64(cmd.ExecuteScalar()))

    member _.List(recipeId: int64) =
        use connection = database.Connect()

        use cmd =
            database.Command(
                connection,
                "SELECT id, width, height FROM recipe_photos WHERE recipe_id = $recipe AND removed = 0 ORDER BY id",
                [ "$recipe", box recipeId ]
            )

        use reader = cmd.ExecuteReader()

        [ while reader.Read() do
              { Id = reader.GetInt64 0
                Width = reader.GetInt32 1
                Height = reader.GetInt32 2 } ]

    member _.FindImage(recipeId: int64, photoId: int64) =
        use connection = database.Connect()

        use cmd =
            database.Command(
                connection,
                "SELECT image FROM recipe_photos WHERE recipe_id = $recipe AND id = $photo AND removed = 0",
                [ "$recipe", box recipeId; "$photo", box photoId ]
            )

        match cmd.ExecuteScalar() with
        | :? (byte array) as bytes -> Some bytes
        | _ -> None
