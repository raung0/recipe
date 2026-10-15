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

    let index message =
        layout "" [ h2 [] [ str "Giraffe view" ]; p [] [ str message ] ]

    let statusPage code message =
        layout (string code) [ h2 [] [ str $"{code} {message}" ] ]
