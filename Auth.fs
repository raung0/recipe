namespace Application

open System
open System.IO
open System.IdentityModel.Tokens.Jwt
open System.Security.Claims
open System.Security.Cryptography
open System.Text
open System.Threading.Tasks
open Konscious.Security.Cryptography
open Microsoft.AspNetCore.Authentication.JwtBearer
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Microsoft.IdentityModel.Tokens

module Passwords =
    let private prefix = "$argon2id$v=19$m=65536,t=3,p=1$"

    let private derive (password: string) salt =
        task {
            use argon = new Argon2id(Encoding.UTF8.GetBytes password)
            argon.Salt <- salt
            argon.MemorySize <- 65536
            argon.Iterations <- 3
            argon.DegreeOfParallelism <- 1
            return! argon.GetBytesAsync 32
        }

    let hash password =
        task {
            let salt = RandomNumberGenerator.GetBytes 16
            let! bytes = derive password salt
            return prefix + Convert.ToBase64String salt + "$" + Convert.ToBase64String bytes
        }

    let verify password (encoded: string) =
        task {
            if not (encoded.StartsWith(prefix, StringComparison.Ordinal)) then
                return false
            else
                let parts = encoded.Substring(prefix.Length).Split '$'

                if parts.Length <> 2 then
                    return false
                else
                    try
                        let salt = Convert.FromBase64String parts[0]
                        let expected = Convert.FromBase64String parts[1]

                        if salt.Length <> 16 || expected.Length <> 32 then
                            return false
                        else
                            let! actual = derive password salt
                            return CryptographicOperations.FixedTimeEquals(actual, expected)
                    with :? FormatException ->
                        return false
        }

type AuthSettings(config: ServerConfig) =
    let keyPath =
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath config.DatabasePath), "jwt.key")

    let key =
        Directory.CreateDirectory(Path.GetDirectoryName keyPath) |> ignore

        if not (File.Exists keyPath) then
            let options =
                FileStreamOptions(Mode = FileMode.CreateNew, Access = FileAccess.Write)

            if not (OperatingSystem.IsWindows()) then
                options.UnixCreateMode <- UnixFileMode.UserRead ||| UnixFileMode.UserWrite

            use file = new FileStream(keyPath, options)
            file.Write(RandomNumberGenerator.GetBytes 32)

        let bytes = File.ReadAllBytes keyPath

        if bytes.Length <> 32 then
            invalidOp "jwt.key must contain 32 random bytes."

        SymmetricSecurityKey bytes

    member _.Key = key
    member _.Issuer = "fuckingrecipe"
    member _.CookieName = "recipe_auth"

module Auth =
    let configure (services: IServiceCollection) (settings: AuthSettings) =
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(fun options ->
                options.MapInboundClaims <- false

                options.TokenValidationParameters <-
                    TokenValidationParameters(
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = settings.Key,
                        ValidateIssuer = true,
                        ValidIssuer = settings.Issuer,
                        ValidateAudience = true,
                        ValidAudience = settings.Issuer,
                        ValidateLifetime = true,
                        RequireExpirationTime = true,
                        ValidAlgorithms = [| SecurityAlgorithms.HmacSha256 |],
                        ClockSkew = TimeSpan.Zero,
                        NameClaimType = "name",
                        RoleClaimType = "role"
                    )

                options.Events <-
                    JwtBearerEvents(
                        OnMessageReceived =
                            Func<_, _>(fun ctx ->
                                match ctx.Request.Cookies.TryGetValue settings.CookieName with
                                | true, token -> ctx.Token <- token
                                | _ -> ()

                                Task.CompletedTask),
                        OnTokenValidated =
                            Func<_, _>(fun ctx ->
                                let session = ctx.Principal.FindFirst "jti"
                                let account = ctx.Principal.FindFirst "sub"
                                let accounts = ctx.HttpContext.RequestServices.GetRequiredService<Accounts>()

                                if
                                    isNull session
                                    || isNull account
                                    || not (accounts.HasSession(session.Value, account.Value))
                                then
                                    ctx.Fail "Session expired or logged out."

                                Task.CompletedTask)
                    ))
        |> ignore

    let cookieOptions (ctx: HttpContext) =
        CookieOptions(HttpOnly = true, Secure = ctx.Request.IsHttps, SameSite = SameSiteMode.Lax, Path = "/")

    let signIn (ctx: HttpContext) (account: Account) =
        let settings = ctx.RequestServices.GetRequiredService<AuthSettings>()
        let accounts = ctx.RequestServices.GetRequiredService<Accounts>()
        let expires = DateTimeOffset.UtcNow.AddDays 7
        let session = accounts.CreateSession(account.Id, expires)

        let token =
            JwtSecurityToken(
                issuer = settings.Issuer,
                audience = settings.Issuer,
                claims =
                    [ Claim("sub", string account.Id)
                      Claim("name", account.Username)
                      Claim("role", account.Role)
                      Claim("jti", session) ],
                notBefore = DateTime.UtcNow,
                expires = expires.UtcDateTime,
                signingCredentials = SigningCredentials(settings.Key, SecurityAlgorithms.HmacSha256)
            )

        let options = cookieOptions ctx
        options.Expires <- Nullable expires
        ctx.Response.Cookies.Append(settings.CookieName, JwtSecurityTokenHandler().WriteToken token, options)

    let signOut (ctx: HttpContext) =
        let session = ctx.User.FindFirst "jti"

        if not (isNull session) then
            ctx.RequestServices.GetRequiredService<Accounts>().DeleteSession session.Value

        let settings = ctx.RequestServices.GetRequiredService<AuthSettings>()
        ctx.Response.Cookies.Delete(settings.CookieName, cookieOptions ctx)
