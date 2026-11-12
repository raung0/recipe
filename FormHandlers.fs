namespace Application

open Giraffe
open Microsoft.AspNetCore.Antiforgery
open Microsoft.AspNetCore.Http.Features

module FormHandlers =
    let recipeLimits: HttpHandler =
        fun next ctx ->
            let options = FormOptions(ValueLengthLimit = 524288, ValueCountLimit = 8)
            ctx.Features.Set<IFormFeature>(FormFeature(ctx.Request, options))
            let size = ctx.Features.Get<IHttpMaxRequestBodySizeFeature>()

            if not (isNull size) && not size.IsReadOnly then
                size.MaxRequestBodySize <- System.Nullable 1048576L

            next ctx

    let validateCsrf: HttpHandler =
        fun next ctx ->
            task {
                try
                    do! ctx.GetService<IAntiforgery>().ValidateRequestAsync ctx
                    return! next ctx
                with :? AntiforgeryValidationException ->
                    return! (setStatusCode 400 >=> text "Invalid form token. Reload the page and try again.") next ctx
            }
