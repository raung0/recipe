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
            body [] ([] @ content)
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
            if ctx.User.Identity.IsAuthenticated then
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
        page ctx config.Name []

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
