namespace Backend.Auth;

public static class EasyAuthHeader
{
    private const string Name = "X-MS-CLIENT-PRINCIPAL";

    public static void UseEasyAuthHeaderRequirement(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Auth:RequireEasyAuthHeader"))
        {
            return;
        }

        app.Use((context, next) =>
        {
            if (IsProtected(context.Request.Path) && string.IsNullOrWhiteSpace(context.Request.Headers[Name]))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }

            return next(context);
        });
    }

    private static bool IsProtected(PathString path) =>
        path.StartsWithSegments("/api")
        && !string.Equals(path.Value?.TrimEnd('/'), "/api/health", StringComparison.OrdinalIgnoreCase);
}
