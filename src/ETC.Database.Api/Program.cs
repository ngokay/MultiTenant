using ETC.Database.Api.Authentication;
using ETC.Database.Application.DependencyInjection;
using ETC.Database.Infrastructure.Persistence;
using ETC.Database.Api.Middleware;
using ETC.Database.Infrastructure.DependencyInjection;
using ETC.Database.Infrastructure.Configurations;
using ETC.Database.Vault;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi;
using Microsoft.Extensions.Configuration;
using System.Reflection;

var builder = WebApplication.CreateBuilder(args);

var vaultOptions = builder.Configuration.GetSection("DatabaseCore:Vault").Get<VaultClientOptions>()
    ?? new VaultClientOptions();
if (vaultOptions.LoadApplicationConfig)
{
    await builder.Configuration.AddVaultApplicationConfigurationAsync<DatabaseCoreOptions>(
        builder.Services,
        vaultOptions,
        vaultOptions.ConfigurationPath,
        TimeSpan.FromSeconds(vaultOptions.ConfigurationRefreshIntervalSeconds),
        static options => options.IsValid());
}

builder.Services.AddControllers();
builder.Services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(options =>
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ETC Database Multi-Tenant API",
        Version = "v1",
        Description = "Multi-tenant PostgreSQL API. X-Tenant-Code selects the tenant database. " +
                      "In Production, the header must match the authenticated tenant_code claim."
    });

    options.AddSecurityDefinition("TenantCode", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        Name = "X-Tenant-Code",
        In = ParameterLocation.Header,
        Description = "Tenant identifier. Example: TENANT_001. In Production, it must match the tenant_code claim in the JWT."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "JWT access token. Paste the raw token; Swagger UI adds the Bearer prefix."
    });

    // Development uses the demo X-Tenant-Code authentication handler.
    // Production requires both a JWT and the tenant header.
    if (builder.Environment.IsDevelopment())
    {
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("TenantCode", document)] = []
        });
    }
    else
    {
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
            [new OpenApiSecuritySchemeReference("TenantCode", document)] = []
        });
    }

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
        options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
});
builder.Services.AddApplication();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
builder.Services.AddTenantDatabaseCore(builder.Configuration);
builder.Services.AddTenantDbContext<AppDbContext>();

if (builder.Environment.IsDevelopment())
{
    builder.Services
        .AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = DevelopmentHeaderAuthenticationHandler.SchemeName;
            options.DefaultChallengeScheme = DevelopmentHeaderAuthenticationHandler.SchemeName;
        })
        .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, DevelopmentHeaderAuthenticationHandler>(
            DevelopmentHeaderAuthenticationHandler.SchemeName, _ => { });
}
else
{
    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.Authority = builder.Configuration["Authentication:Authority"];
            options.Audience = builder.Configuration["Authentication:Audience"];
            options.RequireHttpsMetadata = true;
        });
}

builder.Services.AddAuthorization();

var app = builder.Build();

app.UseExceptionHandler();
app.UseHttpsRedirection();

if (builder.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "ETC Database Multi-Tenant API v1");
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "ETC Database API - Swagger";
        options.DisplayRequestDuration();
    });
}

app.UseRouting();
app.UseAuthentication();
app.UseTenantDatabase(); // Must run after authentication so it can validate tenant_code claims.
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health/ready").AllowAnonymous();
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
}).AllowAnonymous();

app.Run();
