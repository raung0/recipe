namespace Application

open System
open System.IO
open System.Threading.Tasks
open Giraffe
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Hosting
open Microsoft.AspNetCore.WebUtilities
open Microsoft.AspNetCore.Diagnostics
open Microsoft.Extensions.Hosting
open Microsoft.Extensions.DependencyInjection
open Microsoft.AspNetCore.Http
open Microsoft.AspNetCore.Http.Features
open System.Threading.RateLimiting
open Tomlyn

module Program =
    open Microsoft.AspNetCore.ResponseCompression

    [<EntryPoint>]
    let main args =
        let builder = WebApplication.CreateBuilder args

        builder.Services.AddResponseCompression(fun options ->
            options.EnableForHttps = true |> ignore
            options.Providers.Add<BrotliCompressionProvider>() |> ignore
            options.Providers.Add<GzipCompressionProvider>() |> ignore)
        |> ignore

        builder.Services.AddGiraffe() |> ignore

        let configPath = Path.GetFullPath "config.toml"

        if not (File.Exists configPath) then
            File.WriteAllText(configPath, TomlSerializer.Serialize(ServerConfig()))

        let config = TomlSerializer.Deserialize<ServerConfig>(File.ReadAllText configPath)
        builder.Services.AddSingleton<ServerConfig> config |> ignore

        let database = Database config
        database.Migrate()

        let accounts = Accounts database
        let auth = AuthSettings config
        builder.Services.AddSingleton<Database> database |> ignore
        builder.Services.AddSingleton<Accounts> accounts |> ignore
        let photos = RecipePhotos database
        builder.Services.AddSingleton<Recipes>(Recipes(database, photos)) |> ignore
        builder.Services.AddSingleton<RecipePhotos> photos |> ignore
        builder.Services.AddSingleton<AuthSettings> auth |> ignore
        Auth.configure builder.Services auth
        builder.Services.AddAntiforgery() |> ignore

        builder.Services.Configure<FormOptions>(fun (options: FormOptions) ->
            options.ValueLengthLimit <- 4096
            options.ValueCountLimit <- 8)
        |> ignore

        builder.Services.AddRateLimiter(fun options ->
            options.RejectionStatusCode <- 429

            options.GlobalLimiter <-
                PartitionedRateLimiter.Create<HttpContext, string>(fun ctx ->
                    let accountPost =
                        ctx.Request.Method = "POST"
                        && (ctx.Request.Path = PathString "/login"
                            || ctx.Request.Path = PathString "/register")

                    let recipePost =
                        ctx.Request.Method = "POST"
                        && ctx.Request.Path.StartsWithSegments(PathString "/recipe")

                    if accountPost || recipePost then
                        let ip = string ctx.Connection.RemoteIpAddress

                        RateLimitPartition.GetFixedWindowLimiter(
                            (if accountPost then "account:" else "recipe:") + ip,
                            fun _ ->
                                FixedWindowRateLimiterOptions(
                                    PermitLimit = (if accountPost then 10 else 30),
                                    Window = TimeSpan.FromMinutes 1.,
                                    QueueLimit = 0
                                )
                        )
                    else
                        RateLimitPartition.GetNoLimiter "other"))
        |> ignore

        let scheme = if config.Ssl then "https" else "http"
        builder.WebHost.UseUrls $"{scheme}://{config.Host}:{config.Port}" |> ignore

        let app = builder.Build()

        if app.Environment.IsDevelopment() then
            app.UseDeveloperExceptionPage() |> ignore
        else
            app.UseGiraffeErrorHandler WebApp.errorHandler |> ignore
            app.UseHsts() |> ignore

        if config.Ssl then
            app.UseHttpsRedirection() |> ignore

        app.UseStatusCodePages(
            Func<StatusCodeContext, Task>(fun statusContext ->
                task {
                    let ctx = statusContext.HttpContext
                    let code = ctx.Response.StatusCode
                    let reason = ReasonPhrases.GetReasonPhrase code
                    let! _ = ctx.WriteHtmlViewAsync(Views.statusPage ctx code reason)
                    return ()
                })
        )
        |> ignore

        app.UseStaticFiles() |> ignore
        app.UseRateLimiter() |> ignore
        app.UseAuthentication() |> ignore
        app.UseGiraffe WebApp.routes

        app.Run()
        0
