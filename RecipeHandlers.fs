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
        >=> fun next ctx -> htmlView (Views.recipeEditor ctx RecipeForm.empty None "" []) next ctx

    let edit id : HttpHandler =
        requireAccount
        >=> fun next ctx ->
            match ctx.GetService<Recipes>().Find id with
            | None -> missing next ctx
            | Some recipe ->
                htmlView
                    (Views.recipeEditor ctx (RecipeForm.ofContent recipe.Content) (Some(id, recipe.RevisionId)) "" [])
                    next
                    ctx

    let private submit recipeId : HttpHandler =
        requireAccount
        >=> FormHandlers.recipeLimits
        >=> FormHandlers.validateCsrf
        >=> fun next ctx ->
            task {
                let! fields = ctx.Request.ReadFormAsync ctx.RequestAborted
                let value key = string fields[key]
                let recipes = ctx.GetService<Recipes>()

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

                        let errors =
                            if editing.IsSome && (String.IsNullOrWhiteSpace summary || summary.Length > 500) then
                                [ "An edit summary of 1 to 500 characters is required." ]
                            else
                                []

                        let fail status errors =
                            (setStatusCode status
                             >=> htmlView (Views.recipeEditor ctx form editing summary errors))
                                next
                                ctx

                        match RecipeForm.validate form with
                        | Error validation -> return! fail 400 (errors @ validation)
                        | Ok _ when not errors.IsEmpty -> return! fail 400 errors
                        | Ok content ->
                            let editor = Int64.Parse(ctx.User.FindFirst("sub").Value)

                            let redirect id =
                                ctx.Response.StatusCode <- StatusCodes.Status303SeeOther
                                ctx.Response.Headers.Location <- $"/recipe/{id}"
                                Some ctx

                            match editing with
                            | None -> return redirect (recipes.Create(editor, content))
                            | Some(id, revision) ->
                                match recipes.Save(id, revision, editor, summary.Trim(), content) with
                                | Saved -> return redirect id
                                | RecipeMissing -> return! missing next ctx
                                | EditConflict ->
                                    return!
                                        fail 409 [
                                            "This recipe changed since you opened it. Your draft is preserved belwo. Saving this stale draft will not overwrite newer changes."
                                        ]
            }

    let create: HttpHandler = submit None
    let save id : HttpHandler = submit (Some id)

    let detail id : HttpHandler =
        fun next ctx ->
            match ctx.GetService<Recipes>().Find id with
            | Some recipe -> htmlView (Views.recipe ctx recipe) next ctx
            | None -> missing next ctx

    let browse: HttpHandler =
        fun next ctx ->
            let page =
                match ctx.Request.Query.TryGetValue "page" with
                | false, _ -> Some 1
                | true, value ->
                    match Int32.TryParse(string value) with
                    | true, n when n > 0 -> Some n
                    | _ -> None

            match page with
            | None -> (setStatusCode 400 >=> htmlView (Views.statusPage ctx 400 "Invalid page number")) next ctx
            | Some page ->
                let recipes, hasNext = ctx.GetService<Recipes>().Browse page
                htmlView (Views.browse ctx page recipes hasNext) next ctx
