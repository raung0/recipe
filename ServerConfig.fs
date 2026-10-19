namespace Application

open System.IO

[<Sealed>]
type ServerConfig() =
    member val Host = "localhost" with get, set
    member val DatabasePath = Path.GetFullPath(Path.Combine("data", "application.db")) with get, set
    member val Port = 8080 with get, set
    member val Ssl = false with get, set
    member val Name = "fuckingrecipe" with get, set
    member val LogoAsset: string option = None with get, set
