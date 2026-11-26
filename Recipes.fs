namespace Application

open System
open System.Text.Json

[<CLIMutable>]
type Ingredient =
    { Name: string
      Quantity: string
      Unit: string
      Note: string
      Optional: bool }

[<CLIMutable>]
type RecipeComponent =
    { Name: string
      BeforeInstructions: string array
      Ingredients: Ingredient array
      Steps: string array }

[<CLIMutable>]
type RecipeContent =
    { Title: string
      Yield: string
      PrepMinutes: Nullable<int>
      CookMinutes: Nullable<int>
      TotalMinutes: Nullable<int>
      Components: RecipeComponent array
      AfterInstructions: string array
      Notes: string
      Sources: string
      Tags: string array }

module RecipeContent =
    let deserialize (json: string) =
        let content = JsonSerializer.Deserialize<RecipeContent> json

        { content with
            AfterInstructions =
                if isNull content.AfterInstructions then
                    [||]
                else
                    content.AfterInstructions
            Components =
                content.Components
                |> Array.map (fun part ->
                    { part with
                        BeforeInstructions =
                            if isNull part.BeforeInstructions then
                                [||]
                            else
                                part.BeforeInstructions }) }

[<CLIMutable>]
type RecipeForm =
    { Title: string
      Yield: string
      Prep: string
      Cook: string
      Total: string
      Components: RecipeComponent array
      AfterInstructions: string array
      Notes: string
      Sources: string
      Tags: string }

module RecipeForm =
    let maxComponents = 20
    let maxIngredients = 50
    let maxSteps = 30

    let exceedsLimits (form: RecipeForm) =
        form.Components.Length > maxComponents
        || form.Components |> Array.sumBy (fun part -> int64 part.Ingredients.Length) > int64 maxIngredients
        || (form.Components
            |> Array.sumBy (fun part -> int64 part.Steps.Length + int64 part.BeforeInstructions.Length))
           + int64 form.AfterInstructions.Length > int64 maxSteps

    let emptyComponent: RecipeComponent =
        { Name = ""
          BeforeInstructions = [||]
          Ingredients = [||]
          Steps = [||] }

    let empty =
        { Title = ""
          Yield = ""
          Prep = ""
          Cook = ""
          Total = ""
          Components = [| emptyComponent |]
          AfterInstructions = [||]
          Notes = ""
          Sources = ""
          Tags = "" }

    let ofContent (content: RecipeContent) =
        let minutes (value: Nullable<int>) =
            if value.HasValue then string value.Value else ""

        { Title = content.Title
          Yield = content.Yield
          Prep = minutes content.PrepMinutes
          Cook = minutes content.CookMinutes
          Total = minutes content.TotalMinutes
          Components = content.Components
          AfterInstructions = content.AfterInstructions
          Notes = content.Notes
          Sources = content.Sources
          Tags = String.concat ", " content.Tags }

    let deserialize (json: string) =
        let text value = if isNull value then "" else value
        let items value = if isNull value then [||] else value

        let present value =
            if isNull (box value) then
                raise (JsonException "Null recipe item.")

            value

        try
            let form = JsonSerializer.Deserialize<RecipeForm> json |> present

            Ok
                { Title = text form.Title
                  Yield = text form.Yield
                  Prep = text form.Prep
                  Cook = text form.Cook
                  Total = text form.Total
                  Notes = text form.Notes
                  Sources = text form.Sources
                  Tags = text form.Tags
                  AfterInstructions = items form.AfterInstructions |> Array.map text
                  Components =
                    items form.Components
                    |> Array.map (fun part ->
                        let part = present part

                        { Name = text part.Name
                          BeforeInstructions = items part.BeforeInstructions |> Array.map text
                          Steps = items part.Steps |> Array.map text
                          Ingredients =
                            items part.Ingredients
                            |> Array.map (fun ingredient ->
                                let ingredient = present ingredient

                                { Name = text ingredient.Name
                                  Quantity = text ingredient.Quantity
                                  Unit = text ingredient.Unit
                                  Note = text ingredient.Note
                                  Optional = ingredient.Optional }) }) }
        with :? JsonException ->
            Error "Invalid recipe data. Reload the editor and try again."

    let validate (form: RecipeForm) =
        let errors = ResizeArray<string>()

        let bounded label limit (value: string) =
            if value.Length > limit then
                errors.Add $"{label} must be at most {limit} characters."

            value.Trim()

        let minutes label (value: string) =
            if String.IsNullOrWhiteSpace value then
                Nullable()
            else
                match Int32.TryParse value with
                | true, n when n >= 0 && n <= 525600 -> Nullable n
                | _ ->
                    errors.Add $"{label} must be a whole number between 0 and 525600 minutes."
                    Nullable()

        let title = bounded "Title" 200 form.Title

        if title = "" then
            errors.Add "A title is required."

        let yieldText = bounded "Servings/yield" 200 form.Yield
        let notes = bounded "Notes" 10000 form.Notes
        let sources = bounded "Sources" 4000 form.Sources
        let tagsText = bounded "Tags" 2000 form.Tags

        if form.Components.Length = 0 || form.Components.Length > maxComponents then
            errors.Add $"Provide between 1 and {maxComponents} components."

        let mutable textLength = 0L

        let componentText label limit (value: string) =
            textLength <- textLength + int64 value.Length
            bounded label limit value

        let components =
            form.Components
            |> Array.mapi (fun index part ->
                let label = $"Component {index + 1}"
                let name = bounded $"{label} name" 200 part.Name

                if form.Components.Length > 1 && name = "" then
                    errors.Add $"{label} needs a name when the recipe has multiple components."

                let ingredients =
                    part.Ingredients
                    |> Array.map (fun ingredient ->
                        let name = componentText "Ingredient name" 500 ingredient.Name

                        if name = "" then
                            errors.Add $"{label}: Each ingredient needs a name."

                        { Name = name
                          Quantity = componentText "Quantity" 500 ingredient.Quantity
                          Unit = componentText "Unit" 500 ingredient.Unit
                          Note = componentText "Preparation note" 500 ingredient.Note
                          Optional = ingredient.Optional })

                let steps = part.Steps |> Array.map (componentText $"{label} instruction" 20000)

                let before =
                    part.BeforeInstructions |> Array.map (componentText "Instruction" 20000)

                if before |> Array.exists ((=) "") then
                    errors.Add "Instructions cannot be empty."

                if steps |> Array.exists ((=) "") then
                    errors.Add $"{label} instructions cannot be empty."

                { Name = name
                  BeforeInstructions = before
                  Ingredients = ingredients
                  Steps = steps })

        let ingredientCount = components |> Array.sumBy (fun c -> c.Ingredients.Length)

        if ingredientCount = 0 || ingredientCount > maxIngredients then
            errors.Add $"Provide between 1 and {maxIngredients} ingredients across all components."

        let after = form.AfterInstructions |> Array.map (componentText "Instruction" 20000)

        if after |> Array.exists ((=) "") then
            errors.Add "Instructions cannot be empty."

        if
            (components
             |> Array.sumBy (fun c -> c.Steps.Length + c.BeforeInstructions.Length))
            + after.Length = 0
        then
            errors.Add "Provide at least one instruction."

        if
            (components
             |> Array.sumBy (fun c -> c.Steps.Length + c.BeforeInstructions.Length))
            + after.Length > maxSteps
        then
            errors.Add $"Provide at most {maxSteps} instruction steps across all components."

        if textLength > 40000L then
            errors.Add "Ingredients and instructions must total at most 40000 characters across all components."

        let tags =
            tagsText.Split ','
            |> Array.map _.Trim()
            |> Array.map (fun tag ->
                tag.ToLowerInvariant()
                |> Seq.filter (fun character -> (character >= 'a' && character <= 'z') || character = '_')
                |> Seq.toArray
                |> System.String)
            |> Array.filter ((<>) "")
            |> Array.distinctBy _.ToUpperInvariant()

        if tags.Length = 0 then
            errors.Add "Provide at least one tag."

        if tags.Length > 30 || tags |> Array.exists (fun t -> t.Length > 64) then
            errors.Add "Provide at most 30 tags, each up to 64 characters."

        let content =
            { Title = title
              Yield = yieldText
              PrepMinutes = minutes "Prep time" form.Prep
              CookMinutes = minutes "Cook time" form.Cook
              TotalMinutes = minutes "Total time" form.Total
              Components = components
              AfterInstructions = after
              Notes = notes
              Sources = sources
              Tags = tags }

        if errors.Count = 0 then
            Ok content
        else
            Error(List.ofSeq errors)

type Recipe =
    { Id: int64
      RevisionId: int64
      RevisionNumber: int64
      Creator: string
      CreatedAt: string
      Content: RecipeContent }

type RecipeSummary = { Id: int64; Content: RecipeContent }

type RecipeSaveResult =
    | Saved
    | EditConflict
    | RecipeMissing

type Recipes(database: Database, photos: RecipePhotos) =
    member _.Create(editorId: int64, content: RecipeContent, added: PhotoImage list) =
        use connection = database.Connect()
        use transaction = connection.BeginTransaction()

        use recipe =
            database.Command(
                connection,
                "INSERT INTO recipes (creator_id, current_revision_id) VALUES ($editor, -1) RETURNING id",
                [ "$editor", box editorId ]
            )

        recipe.Transaction <- transaction
        let id = Convert.ToInt64(recipe.ExecuteScalar())

        use revision =
            database.Command(
                connection,
                "INSERT INTO recipe_revisions (recipe_id, editor_id, edit_summary, title, content, revision_number) VALUES ($recipe, $editor, 'Initial revision', $title, $content, 1) RETURNING id",
                [ "$recipe", box id
                  "$editor", box editorId
                  "$title", box content.Title
                  "$content", box (JsonSerializer.Serialize content) ]
            )

        revision.Transaction <- transaction
        let revisionId = Convert.ToInt64(revision.ExecuteScalar())

        use update =
            database.Command(
                connection,
                "UPDATE recipes SET current_revision_id = $revision WHERE id = $id",
                [ "$revision", box revisionId; "$id", box id ]
            )

        update.Transaction <- transaction
        update.ExecuteNonQuery() |> ignore
        photos.Apply(connection, transaction, id, revisionId, editorId, Set.empty, added)
        transaction.Commit()
        id

    member _.Save
        (
            id: int64,
            baseRevision: int64,
            editorId: int64,
            summary: string,
            content: RecipeContent,
            removed: Set<int64>,
            added: PhotoImage list
        ) =
        use connection = database.Connect()
        use transaction = connection.BeginTransaction()

        use current =
            database.Command(connection, "SELECT current_revision_id FROM recipes WHERE id = $id", [ "$id", box id ])

        current.Transaction <- transaction
        let value = current.ExecuteScalar()

        if isNull value then
            RecipeMissing
        elif Convert.ToInt64 value <> baseRevision then
            EditConflict
        else
            use revision =
                database.Command(
                    connection,
                    "INSERT INTO recipe_revisions (recipe_id, editor_id, base_revision_id, edit_summary, title, content, revision_number) SELECT $recipe, $editor, $base, $summary, $title, $content, COALESCE(MAX(revision_number), 0) + 1 FROM recipe_revisions WHERE recipe_id = $recipe RETURNING id",
                    [ "$recipe", box id
                      "$editor", box editorId
                      "$base", box baseRevision
                      "$summary", box summary
                      "$title", box content.Title
                      "$content", box (JsonSerializer.Serialize content) ]
                )

            revision.Transaction <- transaction
            let revisionId = Convert.ToInt64(revision.ExecuteScalar())

            use update =
                database.Command(
                    connection,
                    "UPDATE recipes SET current_revision_id = $revision WHERE id = $id AND current_revision_id = $base",
                    [ "$revision", box revisionId; "$id", box id; "$base", box baseRevision ]
                )

            update.Transaction <- transaction

            if update.ExecuteNonQuery() <> 1 then
                EditConflict
            else
                photos.Apply(connection, transaction, id, revisionId, editorId, removed, added)
                transaction.Commit()
                Saved

    member _.Find(id: int64) =
        use connection = database.Connect()

        use cmd =
            database.Command(
                connection,
                "SELECT r.id, v.id, v.revision_number, a.username, r.created_at, v.content FROM recipes r JOIN recipe_revisions v ON v.id = r.current_revision_id AND v.recipe_id = r.id JOIN accounts a ON a.id = r.creator_id WHERE r.id = $id",
                [ "$id", box id ]
            )

        use reader = cmd.ExecuteReader()

        if reader.Read() then
            Some
                { Id = reader.GetInt64 0
                  RevisionId = reader.GetInt64 1
                  RevisionNumber = reader.GetInt64 2
                  Creator = reader.GetString 3
                  CreatedAt = reader.GetString 4
                  Content = RecipeContent.deserialize (reader.GetString 5) }
        else
            None

    member _.Browse(page: int) =
        use connection = database.Connect()

        use cmd =
            database.Command(
                connection,
                "SELECT r.id, v.content FROM recipes r JOIN recipe_revisions v ON v.id = r.current_revision_id AND v.recipe_id = r.id ORDER BY r.id DESC LIMIT 25 OFFSET $offset",
                [ "$offset", box ((int64 page - 1L) * 24L) ]
            )

        use reader = cmd.ExecuteReader()
        let results = ResizeArray<RecipeSummary>()

        while reader.Read() do
            results.Add
                { Id = reader.GetInt64 0
                  Content = RecipeContent.deserialize (reader.GetString 1) }

        results |> Seq.truncate 24 |> Seq.toList, results.Count > 24
