using System.Security.Claims;
using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Models;
using ETC.Database.Domain.Common;
using ETC.Database.Domain.Exceptions;

namespace ETC.Database.Api.Middleware;

public sealed class TenantDatabaseMiddleware(RequestDelegate next, ILogger<TenantDatabaseMiddleware> logger)
{
    public async Task InvokeAsync(
        HttpContext context,
        ITenantDatabaseResolutionService resolutionService,
        ITenantDatabaseSessionInitializer sessionInitializer)
    {
        var path = context.Request.Path;
        if (path.StartsWithSegments("/health") || path.StartsWithSegments("/swagger"))
        {
            await next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue("X-Tenant-Code", out var headerValue) ||
            !TenantCodeNormalizer.TryNormalize(headerValue.ToString(), out var tenantCode))
        {
            await WriteErrorAsync(context, StatusCodes.Status400BadRequest, "missing_tenant_code", "Header X-Tenant-Code is required.");
            return;
        }

        if (context.User.Identity?.IsAuthenticated != true)
        {
            await WriteErrorAsync(context, StatusCodes.Status401Unauthorized, "unauthorized", "Authentication is required.");
            return;
        }

        var authorizedTenantCodes = context.User.FindAll("tenant_code")
            .Select(claim => claim.Value.Trim().ToUpperInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!authorizedTenantCodes.Contains(tenantCode))
        {
            await WriteErrorAsync(context, StatusCodes.Status403Forbidden, "tenant_forbidden", "The authenticated user is not allowed to access this tenant.");
            return;
        }

        ResolvedTenantDatabase? resolved = null;
        try
        {
            resolved = await resolutionService.ResolveAsync(tenantCode, context.RequestAborted);
            sessionInitializer.Initialize(resolved);
            resolved = null; // The scoped CurrentTenantDatabase now owns the lease.
        }
        catch (TenantDatabaseNotFoundException exception)
        {
            if (resolved is not null) await resolved.DisposeAsync();
            await WriteErrorAsync(context, StatusCodes.Status404NotFound, "tenant_database_not_found", exception.Message);
            return;
        }
        catch (TenantDatabaseDisabledException exception)
        {
            if (resolved is not null) await resolved.DisposeAsync();
            await WriteErrorAsync(context, StatusCodes.Status403Forbidden, "tenant_database_disabled", exception.Message);
            return;
        }
        catch (DataSourceCapacityExceededException exception)
        {
            if (resolved is not null) await resolved.DisposeAsync();
            logger.LogError(exception, "Tenant data source capacity reached.");
            await WriteErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "tenant_database_capacity_reached", "Tenant database capacity is currently reached.");
            return;
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            if (resolved is not null) await resolved.DisposeAsync();
            return;
        }
        catch (Exception exception)
        {
            if (resolved is not null) await resolved.DisposeAsync();
            logger.LogError(exception, "Could not resolve tenant database for {TenantCode}.", tenantCode);
            await WriteErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "tenant_database_unavailable", "Tenant database is temporarily unavailable.");
            return;
        }

        await next(context);
    }

    private static Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(new { error = code, message }, context.RequestAborted);
    }
}
