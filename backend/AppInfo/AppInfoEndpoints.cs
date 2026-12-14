namespace Backend.AppInfo;

public record AppInfoResponse(string Environment, string Version, string CommitSha);

public static class AppInfoEndpoints
{
    private const string Production = "Production";
    private const string Local = "Local";
    private static readonly string[] Environments = ["Staging", Local, Production];

    public static void MapAppInfoEndpoints(this WebApplication app)
    {
        var info = new AppInfoResponse(
            ResolveEnvironment(app),
            app.Configuration["App:Version"] ?? "dev",
            app.Configuration["App:CommitSha"] ?? "local");

        app.MapGet("/api/app-info", () => Results.Ok(info));
    }

    private static string ResolveEnvironment(WebApplication app)
    {
        var configured = app.Configuration["App:Environment"]?.Trim();
        if (string.IsNullOrEmpty(configured))
        {
            return app.Environment.IsDevelopment() ? Local : Production;
        }

        return Environments.FirstOrDefault(name => name.Equals(configured, StringComparison.OrdinalIgnoreCase)) ?? Production;
    }
}
