namespace ETC.Database.Api.Middleware;

public static class ApplicationBuilderExtensions
{
    public static IApplicationBuilder UseTenantDatabase(this IApplicationBuilder app) =>
        app.UseMiddleware<TenantDatabaseMiddleware>();
}
