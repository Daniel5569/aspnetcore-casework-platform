using Casework.Application.Abstractions;
using Casework.Infrastructure.Integrations;
using Casework.Infrastructure.Persistence;
using Casework.Infrastructure.Persistence.Interceptors;
using Casework.Infrastructure.Seeding;
using Casework.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Casework.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the persistence stack and integrations. Lifetimes are deliberate:
    /// the <see cref="Microsoft.EntityFrameworkCore.DbContext"/> and audit interceptor are
    /// scoped (one per request/unit of work); <see cref="TimeProvider"/> and stateless
    /// generators are singletons.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        string? protocolRegistryBaseUrl = null)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IProtocolNumberGenerator, ProtocolNumberGenerator>();

        // Scoped: the interceptor captures the per-request ICurrentUser.
        services.AddScoped<AuditSaveChangesInterceptor>();

        services.AddDbContext<CaseworkDbContext>((sp, options) =>
        {
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(CaseworkDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure();
            });
            options.AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>());
        });

        // External protocol system: real REST client with resilience when configured,
        // otherwise a self-contained logging stub so the pipeline is always runnable.
        if (!string.IsNullOrWhiteSpace(protocolRegistryBaseUrl))
        {
            services.AddHttpClient<IExternalProtocolRegistry, HttpProtocolRegistry>(client =>
                    client.BaseAddress = new Uri(protocolRegistryBaseUrl))
                .AddStandardResilienceHandler();
        }
        else
        {
            services.AddScoped<IExternalProtocolRegistry, LoggingProtocolRegistry>();
        }

        services.AddScoped<DataSeeder>();
        return services;
    }
}
