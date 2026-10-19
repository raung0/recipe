namespace Application

open System
open Giraffe
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.Logging

module WebApp =
    let private index: HttpHandler =
        fun next ctx ->
            let message = $"View in server time is {DateTime.Now}"
            htmlView (Views.index ctx message) next ctx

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
                routeCi "/Index" >=> index
                route "/api/health" >=> json {| status = "ok" |}
                routeCi "/Error" >=> problem 500
            ]
        ]
