using Microsoft.Data.Sqlite;
using Tomlyn;

namespace Application {

    public sealed class ServerConfig {
        public string Host { get; set; } = "localhost";
        public string DatabasePath { get; set; } = Path.GetFullPath(Path.Combine("data", "application.db"));
        public int Port { get; set; } = 8080;
        public bool Ssl { get; set; } = false;
    };

    public sealed class Application {

        static void Main(string[] args) {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddRazorPages();
            builder.Services.AddControllers();

            var configPath = Path.GetFullPath("config.toml");

            if (!File.Exists(configPath)) {
                var serialized = TomlSerializer.Serialize(new ServerConfig());
                File.WriteAllText(configPath, serialized);
            }
            var configText = File.ReadAllText(configPath);
            var config = TomlSerializer.Deserialize<ServerConfig>(configText)!;

            var scheme = config.Ssl ? "https" : "http";
            builder.WebHost.UseUrls($"{scheme}://{config.Host}:{config.Port}");

            Directory.CreateDirectory(Path.GetDirectoryName(config.DatabasePath)!);
            var connectionString = new SqliteConnectionStringBuilder { DataSource = config.DatabasePath }.ToString();

            var app = builder.Build();

            if (!app.Environment.IsDevelopment()) {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            if (config.Ssl) {
                app.UseHttpsRedirection();
            }

            app.UseStaticFiles();
            app.UseRouting();

            app.MapRazorPages();
            app.MapControllers();

            app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

            app.Run();
        }
    }

}
