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

        let scheme = if config.Ssl then "https" else "http"
        builder.WebHost.UseUrls $"{scheme}://{config.Host}:{config.Port}" |> ignore

        Directory.CreateDirectory(Path.GetDirectoryName config.DatabasePath) |> ignore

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
        app.UseGiraffe WebApp.routes

        app.Run()
        0
