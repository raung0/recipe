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
                link [ _rel "stylesheet"; _href "/css/index.css?v=17" ]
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

    let private photoTile photo =
        li [
            _class "photo-tile"
            match photo with
            | Some(_, item: RecipePhoto) -> attr "data-photo-id" (string item.Id)
            | None -> ()
        ] [
            img [
                _alt ""
                match photo with
                | Some(id, item) -> _src $"/recipe/{id}/images/{item.Id}"
                | None -> ()
            ]
            button [
                _type "button"
                _class "photo-remove"
                attr "aria-label" "Remove photo"
                _title "Remove photo"
            ] [ RecipeView.icon "x" ]
        ]

    let private photoEditor editing (photos: RecipePhoto list) (removed: Set<int64>) =
        section [ _class "photo-editor"; attr "aria-labelledby" "photo-heading" ] [
            h3 [ _id "photo-heading" ] [ str "Dish photos" ]
            input [
                _type "hidden"
                _name "removedPhotos"
                _value (removed |> Seq.map string |> String.concat ",")
            ]
            input [
                _id "dish-photo"
                _type "file"
                _hidden
                attr "multiple" ""
                _accept "image/jpeg,image/png,image/webp"
            ]
            ul [ _class "photo-strip" ] [
                match editing with
                | Some(id, _) ->
                    for photo in photos do
                        if not (removed.Contains photo.Id) then
                            photoTile (Some(id, photo))
                | None -> ()
                li [ _class "photo-tile" ] [
                    button [
                        _id "add-photo"
                        _type "button"
                        _class "photo-add"
                        attr "aria-label" "Add photos"
                        attr "aria-describedby" "photo-help photo-rejections"
                    ] [ RecipeView.icon "plus" ]
                ]
            ]
            p [ _id "photo-help" ] [
                str $"JPEG, PNG, or WebP. Up to 10 MB per photo. Max uploads: {PhotoImage.maxUploads}."
            ]
            ul [ _id "photo-rejections"; attr "aria-live" "polite" ] []
        ]

    let recipeEditor
        ctx
        (formData: RecipeForm)
        (editing: (int64 * int64) option)
        summary
        (errors: string list)
        photos
        removed
        =
        let action, caption =
            match editing with
            | Some(id, _) -> $"/recipe/{id}/edit", "save changes"
            | None -> "/recipe/new", "publish recipe"

        page ctx caption [
            div [
                _id "recipe-save-errors"
                _tabindex "-1"
                attr "role" "alert"
                if errors.IsEmpty then
                    _hidden
            ] [
                h3 [] [ str "Recipe not saved" ]
                ul [] [
                    for error in errors do
                        li [] [ str error ]
                ]
            ]
            form [
                _method "post"
                _action action
                _enctype "multipart/form-data"
                _class "recipe-editor"
                _id "recipe-editor"
                attr "data-has-errors" (if errors.IsEmpty then "false" else "true")
                attr "data-max-components" (string RecipeForm.maxComponents)
                attr "data-max-ingredients" (string RecipeForm.maxIngredients)
                attr "data-max-steps" (string RecipeForm.maxSteps)
                attr "data-max-photo-uploads" (string PhotoImage.maxUploads)
                attr "data-max-photo-bytes" (string PhotoImage.maxBytes)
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
                RecipeView.render true formData (Some(photoEditor editing photos removed))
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
                template [ _id "photo-template" ] [ photoTile None ]
            ]
            noscript [] [ p [] [ str "Enable JavaScript to use the inline recipe editor." ] ]
            script [ _src "/js/Sortable-1.15.6.min.js"; attr "defer" "" ] []
            script [ _src "/js/recipe-form.js?v=11"; attr "defer" "" ] []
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

    let private photoLink (recipe: Recipe) preview number (photo: RecipePhoto) =
        let url = $"/recipe/{recipe.Id}/images/{photo.Id}"

        a [ _href url; _id $"photo-{photo.Id}"; attr "aria-label" $"Open photo {number}" ] [
            img [
                _src url
                _alt ""
                _width (string photo.Width)
                _height (string photo.Height)
                if not preview then
                    attr "loading" "lazy"
            ]
        ]

    let recipe (ctx: HttpContext) (recipe: Recipe) photos =
        let content = recipe.Content

        let preview, morePhotos =
            match photos with
            | first :: rest -> Some(figure [ _class "recipe-photo" ] [ photoLink recipe true 1 first ]), rest
            | [] -> None, []

        page ctx content.Title [
            RecipeView.render false (RecipeForm.ofContent content) preview
            if ctx.User.Identity.IsAuthenticated then
                p [] [
                    a [ _href $"/recipe/{recipe.Id}/edit" ] [ RecipeView.icon "pencil"; str "edit recipe" ]
                ]
            if not morePhotos.IsEmpty then
                div [ _class "recipe-photo-grid" ] [
                    for index, photo in List.indexed morePhotos do
                        photoLink recipe false (index + 2) photo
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
