namespace Application

open Giraffe
open Microsoft.AspNetCore.Antiforgery
open Microsoft.AspNetCore.Http.Features

module FormHandlers =
    let recipeLimits: HttpHandler =
        fun next ctx ->
            let multipart =
                ctx.Request.HasFormContentType
                && ctx.Request.ContentType.StartsWith("multipart/form-data", System.StringComparison.OrdinalIgnoreCase)

            let requestLimit =
                if multipart then
                    int64 PhotoImage.maxUploads * PhotoImage.maxBytes + 1048576L
                else
                    1048576L

            let options =
                FormOptions(
                    ValueLengthLimit = 524288,
                    ValueCountLimit = 8 + PhotoImage.maxUploads,
                    MultipartBodyLengthLimit = PhotoImage.maxBytes + 65536L
                )

            ctx.Features.Set<IFormFeature>(FormFeature(ctx.Request, options))
            let size = ctx.Features.Get<IHttpMaxRequestBodySizeFeature>()

            if not (isNull size) && not size.IsReadOnly then
                size.MaxRequestBodySize <- System.Nullable requestLimit

            if ctx.Request.ContentLength.GetValueOrDefault() > requestLimit then
                (setStatusCode 413 >=> text "The recipe submission is too large.") next ctx
            else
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
