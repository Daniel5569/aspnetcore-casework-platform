using System.Threading.RateLimiting;
using Casework.Api.Auth;
using Casework.Api.Endpoints;
using Casework.Api.Middleware;
using Casework.Api.OpenApi;
using Casework.Api.Outbox;
using Casework.Application.Abstractions;
using Casework.Application.Cases;
using Casework.Infrastructure;
using Casework.Infrastructure.Persistence;
using Casework.Infrastructure.Seeding;
using FluentValidation;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console());

    var connectionString = builder.Configuration.GetConnectionString("Casework")
        ?? Environment.GetEnvironmentVariable("CASEWORK_CONNECTION")
        ?? throw new InvalidOperationException("Connection string 'Casework' is not configured.");

    var protocolBaseUrl = builder.Configuration["Integrations:ProtocolRegistryBaseUrl"];

    builder.Services.AddInfrastructure(connectionString, protocolBaseUrl);
    builder.Services.AddCaseworkAuth(builder.Configuration);

    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
    builder.Services.AddValidatorsFromAssemblyContaining<CreateCaseRequestValidator>();

    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    // Serialise enums as their names ("Submitted") rather than integers — clearer API + docs.
    builder.Services.ConfigureHttpJsonOptions(options =>
        options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

    builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddFixedWindowLimiter("write", limiter =>
        {
            limiter.PermitLimit = 20;
            limiter.Window = TimeSpan.FromSeconds(10);
            limiter.QueueLimit = 0;
        });
    });

    builder.Services.AddHealthChecks().AddDbContextCheck<CaseworkDbContext>();
    builder.Services.AddHostedService<OutboxProcessor>();

    if (builder.Environment.IsDevelopment())
    {
        builder.Services.AddScoped<DevTokenIssuer>();
    }

    var app = builder.Build();

    await MigrateAndSeedAsync(app);

    app.UseSerilogRequestLogging();
    app.UseExceptionHandler();

    if (!app.Environment.IsDevelopment())
    {
        app.UseHsts();
    }

    // Baseline security headers on every response.
    app.Use(async (context, next) =>
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        await next();
    });

    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapCaseEndpoints();
    app.MapCitizenEndpoints();
    app.MapStatsEndpoints();

    app.MapHealthChecks("/health");
    app.MapHealthChecks("/health/ready");

    app.MapOpenApi();
    app.MapScalarApiReference(options => options.WithTitle("Casework API"));

    if (app.Environment.IsDevelopment())
    {
        app.MapDevTokenEndpoints();
    }

    app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Casework API terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

static async Task MigrateAndSeedAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CaseworkDbContext>();
    await db.Database.MigrateAsync();

    if (app.Configuration.GetValue("Seed:Enabled", false))
    {
        var seeder = scope.ServiceProvider.GetRequiredService<DataSeeder>();
        await seeder.SeedAsync(app.Configuration.GetValue("Seed:Cases", 40));
    }
}

/// <summary>Exposed so integration tests can reference the API host via WebApplicationFactory.</summary>
public partial class Program;
