namespace Application

open System
open Giraffe
open Microsoft.AspNetCore.Http

module RecipeHandlers =
    let private requireAccount: HttpHandler =
        fun next ctx ->
            if ctx.User.Identity.IsAuthenticated then
                next ctx
            else
                redirectTo false "/login" next ctx

    let private missing: HttpHandler =
        fun next ctx -> (setStatusCode 404 >=> htmlView (Views.statusPage ctx 404 "Recipe not found")) next ctx

    let form: HttpHandler =
        requireAccount
        >=> fun next ctx -> htmlView (Views.recipeEditor ctx RecipeForm.empty None "" [] [] Set.empty) next ctx

    let edit id : HttpHandler =
        requireAccount
        >=> fun next ctx ->
            match ctx.GetService<Recipes>().Find id with
            | None -> missing next ctx
            | Some recipe ->
                let photos = ctx.GetService<RecipePhotos>().List id

                htmlView
                    (Views.recipeEditor
                        ctx
                        (RecipeForm.ofContent recipe.Content)
                        (Some(id, recipe.RevisionId))
                        ""
                        []
                        photos
                        Set.empty)
                    next
                    ctx

    let private preparePhotos (ctx: HttpContext) files =
        let rec loop (remaining: IFormFile list) prepared =
            task {
                match remaining with
                | [] -> return Ok(List.rev prepared)
                | file :: rest ->
                    let! result =
                        task {
                            use stream = file.OpenReadStream()
                            return! PhotoImage.prepare stream ctx.RequestAborted
                        }

                    match result with
                    | Error message -> return Error message
                    | Ok photo -> return! loop rest (photo :: prepared)
            }

        loop files []

    let private submit recipeId : HttpHandler =
        requireAccount
        >=> FormHandlers.recipeLimits
        >=> FormHandlers.validateCsrf
        >=> fun next ctx ->
            task {
                let! fields = ctx.Request.ReadFormAsync ctx.RequestAborted
                let value key = string fields[key]
                let recipes = ctx.GetService<Recipes>()
                let wantsJson = ctx.Request.Headers.Accept.ToString() = "application/json"

                let target =
                    match recipeId with
                    | None -> Ok None
                    | Some id ->
                        match recipes.Find id with
                        | None -> Error 404
                        | Some _ ->
                            match Int64.TryParse(value "baseRevision") with
                            | true, revision when revision > 0L -> Ok(Some(id, revision))
                            | _ -> Error 400

                match target with
                | Error 404 -> return! missing next ctx
                | Error _ -> return! (setStatusCode 400 >=> text "Invalid base revision.") next ctx
                | Ok _ when (value "draft").Length > 524288 || (value "removedPhotos").Length > 65536 ->
                    return! (setStatusCode 400 >=> text "Recipe submission is too large.") next ctx
                | Ok editing ->
                    match RecipeForm.deserialize (value "draft") with
                    | Error message -> return! (setStatusCode 400 >=> text message) next ctx
                    | Ok form when RecipeForm.exceedsLimits form ->
                        return!
                            (setStatusCode 400
                             >=> text "Recipe contains too many components, ingredients, or instructions.")
                                next
                                ctx
                    | Ok form ->
                        let summary = value "summary"

                        let photos =
                            match editing with
                            | Some(id, _) -> ctx.GetService<RecipePhotos>().List id
                            | None -> []

                        let requested =
                            (value "removedPhotos").Split(',', StringSplitOptions.RemoveEmptyEntries)
                            |> Seq.choose (fun value ->
                                match Int64.TryParse value with
                                | true, id -> Some id
                                | _ -> None)
                            |> Set.ofSeq

                        let removed = photos |> Seq.map _.Id |> Set.ofSeq |> Set.intersect requested
                        let files = fields.Files |> Seq.toList

                        let errors =
                            if editing.IsSome && (String.IsNullOrWhiteSpace summary || summary.Length > 500) then
                                [ "An edit summary of 1 to 500 characters is required." ]
                            else
                                []

                        let fail status errors =
                            if wantsJson then
                                (setStatusCode status >=> json {| errors = errors |}) next ctx
                            else
                                let errors =
                                    if files.IsEmpty then
                                        errors
                                    else
                                        errors @ [ "Select your new photos again before saving." ]

                                (setStatusCode status
                                 >=> htmlView (Views.recipeEditor ctx form editing summary errors photos removed))
                                    next
                                    ctx

                        match RecipeForm.validate form with
                        | Error validation -> return! fail 400 (errors @ validation)
                        | Ok _ when not errors.IsEmpty -> return! fail 400 errors
                        | Ok _ when files.Length > PhotoImage.maxUploads ->
                            return! fail 400 [ $"Choose up to {PhotoImage.maxUploads} new photos per save." ]
                        | Ok _ when files |> List.exists (fun file -> file.Name <> "photos" || file.Length = 0L) ->
                            return! fail 400 [ "Choose a valid JPEG, PNG, or WebP photo." ]
                        | Ok _ when files |> List.exists (fun file -> file.Length > PhotoImage.maxBytes) ->
                            return! fail 413 [ "Each photo must be 10 MB or less." ]
                        | Ok content ->
                            match! preparePhotos ctx files with
                            | Error message -> return! fail 400 [ message ]
                            | Ok added ->
                                let editor = Int64.Parse(ctx.User.FindFirst("sub").Value)

                                let redirect id =
                                    let url = $"/recipe/{id}"

                                    if wantsJson then
                                        json {| location = url |} next ctx
                                    else
                                        ctx.Response.StatusCode <- StatusCodes.Status303SeeOther
                                        ctx.Response.Headers.Location <- url
                                        System.Threading.Tasks.Task.FromResult(Some ctx)

                                match editing with
                                | None -> return! redirect (recipes.Create(editor, content, added))
                                | Some(id, revision) ->
                                    match
                                        recipes.Save(id, revision, editor, summary.Trim(), content, removed, added)
                                    with
                                    | Saved -> return! redirect id
                                    | RecipeMissing -> return! missing next ctx
                                    | EditConflict ->
                                        return!
                                            fail 409 [
                                                "This recipe changed since you opened it. Your draft is preserved below. Saving this stale draft will not overwrite newer changes."
                                            ]
            }

    let create: HttpHandler = submit None
    let save id : HttpHandler = submit (Some id)

    let detail id : HttpHandler =
        fun next ctx ->
            match ctx.GetService<Recipes>().Find id with
            | Some recipe -> htmlView (Views.recipe ctx recipe (ctx.GetService<RecipePhotos>().List id)) next ctx
            | None -> missing next ctx

    let private pageNumber (ctx: HttpContext) =
        match ctx.Request.Query.TryGetValue "page" with
        | false, _ -> Some 1
        | true, value ->
            match Int32.TryParse(string value) with
            | true, n when n > 0 -> Some n
            | _ -> None

    let photoImage (recipeId, photoId) : HttpHandler =
        fun next ctx ->
            match ctx.GetService<RecipePhotos>().FindImage(recipeId, photoId) with
            | Some bytes ->
                ctx.Response.Headers.CacheControl <- "no-cache"
                ctx.Response.Headers["X-Content-Type-Options"] <- "nosniff"
                ctx.Response.ContentLength <- Nullable(int64 bytes.Length)
                ctx.Response.ContentType <- "image/webp"

                if HttpMethods.IsHead ctx.Request.Method then
                    System.Threading.Tasks.Task.FromResult(Some ctx)
                else
                    setBody bytes next ctx
            | None -> (setStatusCode 404 >=> text "Photo not found.") next ctx

    let browse: HttpHandler =
        fun next ctx ->
            match pageNumber ctx with
            | None -> (setStatusCode 400 >=> htmlView (Views.statusPage ctx 400 "Invalid page number")) next ctx
            | Some page ->
                let recipes, hasNext = ctx.GetService<Recipes>().Browse page
                let photos = ctx.GetService<RecipePhotos>()

                let recipesWithPhotos =
                    recipes
                    |> List.map (fun recipe -> recipe, photos.List recipe.Id |> List.tryHead)

                htmlView (Views.browse ctx page recipesWithPhotos hasNext) next ctx
