using Casework.Application.Abstractions;
using Casework.Infrastructure;
using Casework.Infrastructure.Persistence;
using Serilog;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console());

    var connectionString = builder.Configuration.GetConnectionString("Casework")
        ?? Environment.GetEnvironmentVariable("CASEWORK_CONNECTION")
        ?? throw new InvalidOperationException("Connection string 'Casework' is not configured.");

    builder.Services.AddInfrastructure(connectionString);

    // The back-office is an internal tool; it reads across tenants via the system principal.
    builder.Services.AddScoped<ICurrentUser, SystemCurrentUser>();

    builder.Services.AddRazorPages();
    builder.Services.AddControllersWithViews();

    var app = builder.Build();

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Error");
        app.UseHsts();
    }

    // Content Security Policy for the back-office (no inline scripts are used).
    app.Use(async (context, next) =>
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; style-src 'self'; img-src 'self' data:; script-src 'self'";
        await next();
    });

    app.UseStaticFiles();
    app.UseRouting();

    app.MapRazorPages();
    app.MapControllers();

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Casework Admin terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}
