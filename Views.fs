namespace Application

open Giraffe.ViewEngine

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

    let index ctx message =
        layout "" [ h2 [] [ str "Giraffe view" ]; p [] [ str message ] ]

    let logo (config: ServerConfig) =
        match config.LogoAsset with
        | Some asset -> img [ _src ("/img/" + asset) ]
        | None -> h1 [ _class "logo logo-big" ] [ str config.Name ]

    let statusPage ctx code message =
        layout (string code) [ logo ctx; h2 [] [ str $"{code} {message}" ] ]
