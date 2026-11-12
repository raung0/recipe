namespace Application

open Giraffe.ViewEngine
open Microsoft.AspNetCore.Antiforgery
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection

module Views =
    let layout pageTitle content =
        html [ _lang "en" ] [
            head [] [
                meta [ _charset "utf-8" ]
                meta [ _name "viewport"; _content "width=device-width, initial-scale=1.0" ]
                title [] [ str pageTitle ]
                link [ _rel "stylesheet"; _href "/css/index.css" ]
            ]
            body [] content
        ]

    let logo (config: ServerConfig) =
        match config.LogoAsset with
        | Some asset -> img [ _src ("/img/" + asset) ]
        | None -> h1 [ _class "logo logo-big" ] [ str config.Name ]

    let csrfInput (ctx: HttpContext) =
        let tokens =
            ctx.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens ctx

        input [ _type "hidden"; _name tokens.FormFieldName; _value tokens.RequestToken ]

    let private navigation (ctx: HttpContext) =
        nav [] [
            a [ _href "/" ] [ str "home" ]
            str " | "
            a [ _href "/browse" ] [ str "browse" ]
            str " | "
            if ctx.User.Identity.IsAuthenticated then
                a [ _href "/recipe/new" ] [ str "submit recipe" ]
                str " | "
                span [] [ str ctx.User.Identity.Name ]
                str " | "

                form [ _method "post"; _action "/logout"; _class "logout" ] [
                    csrfInput ctx
                    button [ _type "submit"; _class "link" ] [ str "logout" ]
                ]
            else
                a [ _href "/login" ] [ str "login" ]
                str " | "
                a [ _href "/register" ] [ str "register" ]
        ]

    let private page (ctx: HttpContext) title content =
        ctx.Response.Headers.CacheControl <- "no-store"
        let config = ctx.RequestServices.GetRequiredService<ServerConfig>()
        layout title [ header [] [ logo config; navigation ctx ]; main [] content ]

    let index (ctx: HttpContext) =
        let config = ctx.RequestServices.GetRequiredService<ServerConfig>()

        page ctx config.Name [
            p [] [ str "A public recipe wiki. Browse recipes, or sign in to contribute." ]
            p [] [ a [ _href "/browse" ] [ str "browse recipes" ] ]
        ]

    let accountForm ctx registering username error =
        let action = if registering then "/register" else "/login"
        let title = if registering then "register" else "login"

        page ctx title [
            h2 [] [ str title ]
            if error <> "" then
                p [ attr "role" "alert" ] [ str error ]
            form [ _method "post"; _action action ] [
                csrfInput ctx
                p [] [
                    label [ _for "username" ] [ str "username" ]
                    input [
                        _id "username"
                        _name "username"
                        _type "text"
                        _value username
                        _required
                        _minlength "3"
                        _maxlength "32"
                        _autocomplete "username"
                    ]
                ]
                p [] [
                    label [ _for "password" ] [ str "password" ]
                    input [
                        _id "password"
                        _name "password"
                        _type "password"
                        _required
                        _maxlength "128"
                        _autocomplete (if registering then "new-password" else "current-password")
                    ]
                ]
                if registering then
                    p [] [
                        str "username: 3-32 letters, numbers or underscores. password: 12-128 characters."
                    ]
                button [ _type "submit" ] [ str title ]
            ]
        ]

    let statusPage ctx code message =
        page ctx (string code) [ h2 [] [ str $"{code} {message}" ] ]

    let recipeEditor ctx (formData: RecipeForm) (editing: (int64 * int64) option) summary errors =
        let action, caption =
            match editing with
            | Some(id, _) -> $"/recipe/{id}/edit", "save changes"
            | None -> "/recipe/new", "publish recipe"

        page ctx caption [
            if not (List.isEmpty errors) then
                div [ attr "role" "alert" ] [
                    h3 [] [ str "Please fix the following:" ]
                    ul [] [
                        for error in errors do
                            li [] [ str error ]
                    ]
                ]
            form [
                _method "post"
                _action action
                _class "recipe-editor"
                _id "recipe-editor"
                attr "data-has-errors" (if errors.IsEmpty then "false" else "true")
                attr "data-max-components" (string RecipeForm.maxComponents)
                attr "data-max-ingredients" (string RecipeForm.maxIngredients)
                attr "data-max-steps" (string RecipeForm.maxSteps)
            ] [
                csrfInput ctx
                textarea [ _name "draft"; _id "recipe-draft"; _hidden ] [
                    str (System.Text.Json.JsonSerializer.Serialize formData)
                ]
                match editing with
                | Some(_, revision) -> input [ _type "hidden"; _name "baseRevision"; _value (string revision) ]
                | None -> ()
                match editing with
                | Some(id, _) ->
                    p [] [
                        a [ _href $"/recipe/{id}"; _target "_blank"; _rel "noopener noreferrer" ] [
                            str "compare current recipe in another tab"
                        ]
                    ]
                | None -> ()
                RecipeView.render true formData
                div [ _class "editor-actions" ] [
                    if editing.IsSome then
                        label [] [
                            str "Edit summary"
                            input [ _name "summary"; _value summary; _maxlength "500"; _required ]
                        ]
                    button [ _type "submit" ] [ str caption ]
                    match editing with
                    | Some(id, _) -> a [ _href $"/recipe/{id}" ] [ str "cancel" ]
                    | None -> a [ _href "/browse" ] [ str "cancel" ]
                ]
                div [ _class "editor-undo" ] [
                    span [ _id "editor-status"; attr "role" "status" ] []
                    button [ _type "button"; attr "data-action" "undo"; _id "editor-undo"; _disabled ] [
                        RecipeView.icon "undo-2"
                        str "undo deletion"
                    ]
                ]
                template [ _id "component-template" ] [ RecipeView.part true RecipeForm.emptyComponent ]
                template [ _id "ingredient-template" ] [
                    RecipeView.ingredient
                        true
                        { Name = ""
                          Quantity = ""
                          Unit = ""
                          Note = ""
                          Optional = false }
                ]
                template [ _id "step-template" ] [ RecipeView.step true "" ]
            ]
            noscript [] [ p [] [ str "Enable JavaScript to use the inline recipe editor." ] ]
            script [ _src "/js/recipe-form.js"; attr "defer" "" ] []
        ]

    let private recipeTimes (content: RecipeContent) =
        dl [ _class "recipe-times" ] [
            if content.Yield <> "" then
                dt [] [ str "Servings / yield" ]
                dd [] [ str content.Yield ]
            for caption, value in
                [ "Prep", content.PrepMinutes
                  "Cook", content.CookMinutes
                  "Total", content.TotalMinutes ] do
                if value.HasValue then
                    dt [] [ str caption ]
                    dd [] [ str $"{value.Value} min" ]
        ]

    let private tags (content: RecipeContent) =
        ul [ _class "tags"; attr "aria-label" "Tags" ] [
            for tag in content.Tags do
                li [] [ str tag ]
        ]

    let recipe ctx (recipe: Recipe) =
        let content = recipe.Content

        page ctx content.Title [
            RecipeView.render false (RecipeForm.ofContent content)
            if ctx.User.Identity.IsAuthenticated then
                p [] [
                    a [ _href $"/recipe/{recipe.Id}/edit" ] [ RecipeView.icon "pencil"; str "edit recipe" ]
                ]
            footer [] [
                p [] [ str $"Submitted by {recipe.Creator}. Revision {recipe.RevisionId}." ]
                p [] [
                    str "Created "
                    time [ attr "datetime" recipe.CreatedAt ] [ str recipe.CreatedAt ]
                ]
            ]
        ]

    let browse ctx pageNumber (recipes: RecipeSummary list) hasNext =
        page ctx "browse recipes" [
            h2 [] [ str "browse recipes" ]
            if List.isEmpty recipes then
                p [] [ str "No recipes on this page." ]
            div [ _class "recipe-grid" ] [
                for recipe in recipes do
                    article [ _class "recipe-card" ] [
                        h3 [] [ a [ _href $"/recipe/{recipe.Id}" ] [ str recipe.Content.Title ] ]
                        recipeTimes recipe.Content
                        tags recipe.Content
                    ]
            ]
            nav [ attr "aria-label" "Pagination"; _class "pagination" ] [
                if pageNumber > 1 then
                    a [ _href $"/browse?page={pageNumber - 1}" ] [ str "previous" ]
                span [] [ str $"page {pageNumber}" ]
                if hasNext then
                    a [ _href $"/browse?page={pageNumber + 1}" ] [ str "next" ]
            ]
        ]
