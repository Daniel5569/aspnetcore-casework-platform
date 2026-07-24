using Casework.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace Casework.IntegrationTests;

/// <summary>
/// Boots the real API against a throwaway SQL Server 2022 container (Testcontainers) — not
/// the in-memory provider, so temporal tables, row-version concurrency and real SQL
/// behaviour are all exercised. Configuration is injected through environment variables so
/// it is available before the host reads it at startup.
/// </summary>
public sealed class CaseworkApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder()
        .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();

        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        Environment.SetEnvironmentVariable("ConnectionStrings__Casework", _sql.GetConnectionString());
        Environment.SetEnvironmentVariable("Jwt__Authority", "");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "casework-local");
        Environment.SetEnvironmentVariable("Jwt__Audience", "casework-api");
        Environment.SetEnvironmentVariable("Jwt__SigningKey", "integration-tests-signing-key-0123456789-abcdefghijklmnop");
        Environment.SetEnvironmentVariable("Seed__Enabled", "true");
        Environment.SetEnvironmentVariable("Seed__Cases", "40");

        // Force host creation so migrations + seed run before the first test.
        using var scope = Services.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<CaseworkDbContext>();
    }

    public new async Task DisposeAsync()
    {
        await _sql.DisposeAsync();
        await base.DisposeAsync();
    }
}
