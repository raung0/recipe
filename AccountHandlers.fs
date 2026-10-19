namespace Application

open System
open System.Text.RegularExpressions
open Giraffe
open Microsoft.AspNetCore.Antiforgery
open Microsoft.AspNetCore.Http

module AccountHandlers =
    let form registering : HttpHandler =
        fun next ctx ->
            if ctx.User.Identity.IsAuthenticated then
                redirectTo false "/" next ctx
            else
                htmlView (Views.accountForm ctx registering "" "") next ctx

    let private validateCsrf: HttpHandler =
        fun next ctx ->
            task {
                try
                    do! ctx.GetService<IAntiforgery>().ValidateRequestAsync ctx
                    return! next ctx
                with :? AntiforgeryValidationException ->
                    return! (setStatusCode 400 >=> text "Invalid form token. Reload the page and try again.") next ctx
            }

    let private submit registering : HttpHandler =
        fun next ctx ->
            task {
                let! fields = ctx.Request.ReadFormAsync(ctx.RequestAborted)
                let username = (string fields["username"]).Trim()
                let password = string fields["password"]
                let accounts = ctx.GetService<Accounts>()

                let fail status message =
                    (setStatusCode status
                     >=> htmlView (Views.accountForm ctx registering username message))
                        next
                        ctx

                if password.Length > 128 || password.Length = 0 then
                    return! fail 400 "Password must be between 12 and 128 characters."
                elif registering then
                    if not (Regex.IsMatch(username, "\\A[A-Za-z0-9_]{3,32}\\z")) then
                        return! fail 400 "Username must be 3-32 letters, numbers or underscores."
                    elif password.Length < 12 then
                        return! fail 400 "Password must be between 12 and 128 characters."
                    else
                        let! hash = Passwords.hash password

                        match accounts.Create(username, hash) with
                        | None -> return! fail 409 "That username is already taken."
                        | Some account ->
                            Application.Auth.signIn ctx account
                            return! redirectTo false "/" next ctx
                elif username.Length > 32 then
                    return! fail 400 "Invalid username or password."
                else
                    let account = accounts.Find username

                    let! valid =
                        match account with
                        | Some account -> Passwords.verify password account.PasswordHash
                        | None ->
                            task {
                                let! _ = Passwords.hash password
                                return false
                            }

                    match account, valid with
                    | Some account, true ->
                        Application.Auth.signIn ctx account
                        return! redirectTo false "/" next ctx
                    | _ -> return! fail 400 "Invalid username or password."
            }

    let register: HttpHandler = validateCsrf >=> submit true
    let login: HttpHandler = validateCsrf >=> submit false

    let logout: HttpHandler =
        validateCsrf
        >=> fun next ctx ->
            Application.Auth.signOut ctx
            redirectTo false "/" next ctx
