namespace Application

open Giraffe
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.Logging

module WebApp =
    let private index: HttpHandler = fun next ctx -> htmlView (Views.index ctx) next ctx

    let private problem statusCode : HttpHandler =
        fun _ ctx ->
            task {
                let title =
                    if statusCode >= 500 then
                        "An unexpected error occurred."
                    else
                        "The request could not be completed."

                let result =
                    Results.Problem(statusCode = statusCode, title = title, instance = ctx.Request.Path.Value)

                do! result.ExecuteAsync ctx
                return Some ctx
            }

    let errorHandler (error: exn) (logger: ILogger) : HttpHandler =
        logger.LogError(error, "An unhandled exception occurred while processing the request.")
        clearResponse >=> problem 500

    let routes: HttpHandler =
        choose [
            GET_HEAD
            >=> choose [
                route "/" >=> index
                route "/login" >=> AccountHandlers.form false
                route "/register" >=> AccountHandlers.form true
                route "/browse" >=> RecipeHandlers.browse
                route "/recipe/new" >=> RecipeHandlers.form
                routef "/recipe/%d/edit" RecipeHandlers.edit
                routef "/recipe/%d/images/%d" RecipeHandlers.photoImage
                routef "/recipe/%d" RecipeHandlers.detail
                routeCi "/Index" >=> index
                route "/api/health" >=> json {| status = "ok" |}
                routeCi "/Error" >=> problem 500
            ]
            POST
            >=> choose [
                route "/register" >=> AccountHandlers.register
                route "/login" >=> AccountHandlers.login
                route "/logout" >=> AccountHandlers.logout
                route "/recipe/new" >=> RecipeHandlers.create
                routef "/recipe/%d/edit" RecipeHandlers.save
            ]
        ]
