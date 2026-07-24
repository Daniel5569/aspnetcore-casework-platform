using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Casework.Infrastructure.Persistence;

/// <summary>
/// Design-time factory so <c>dotnet ef</c> can build the model and generate migrations
/// without booting the whole web host. The connection string is only used to know the
/// provider shape; no database is contacted when scaffolding a migration.
/// </summary>
public sealed class CaseworkDbContextFactory : IDesignTimeDbContextFactory<CaseworkDbContext>
{
    public CaseworkDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("CASEWORK_CONNECTION")
            ?? "Server=localhost,1433;Database=Casework;User Id=sa;Password=Your_strong_Pass123;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<CaseworkDbContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsAssembly(typeof(CaseworkDbContext).Assembly.FullName))
            .Options;

        return new CaseworkDbContext(options, new SystemCurrentUser());
    }
}
