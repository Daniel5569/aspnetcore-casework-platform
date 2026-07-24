using System.Diagnostics;
using System.Globalization;
using Casework.Infrastructure.Persistence;
using Casework.Infrastructure.Seeding;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

// -----------------------------------------------------------------------------
// Performance harness: seeds a large dataset, then measures the flagship search
// query WITH and WITHOUT its covering index, reporting elapsed time and logical
// reads. The numbers printed here are the real numbers that go into
// docs/performance.md — nothing is hand-written.
// -----------------------------------------------------------------------------

// The tool prints a Markdown table that goes straight into the docs, so the numbers must not
// change shape with the machine's locale.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

var count = ArgValue("--count", 200_000);
var iterations = ArgValue("--iterations", 30);
var connectionString =
    ArgValueString("--conn")
    ?? Environment.GetEnvironmentVariable("CASEWORK_CONNECTION")
    ?? "Server=localhost,1433;Database=Casework;User Id=sa;Password=Your_strong_Pass123;TrustServerCertificate=True";

const string IndexName = "IX_CaseFiles_Tenant_Status_CreatedAt";

Console.WriteLine($"Casework benchmark — target rows: {count:N0}, iterations: {iterations}");

var options = new DbContextOptionsBuilder<CaseworkDbContext>()
    .UseSqlServer(connectionString)
    .Options;

await using (var db = new CaseworkDbContext(options, new SystemCurrentUser()))
{
    Console.WriteLine("Applying migrations...");
    await db.Database.MigrateAsync();

    using var loggerFactory = LoggerFactory.Create(b => b.AddSimpleConsole());
    var seeder = new DataSeeder(db, TimeProvider.System, loggerFactory.CreateLogger<DataSeeder>());
    await seeder.SeedAsync(count);
}

// Pick a tenant + a busy status to filter on.
var tenantId = await ScalarAsync<Guid>(connectionString, "SELECT TOP(1) Id FROM Tenants ORDER BY Code");
const string status = "UnderReview";

const string querySql = """
    SELECT TOP(20) Id, ProtocolNumber, CreatedAt
    FROM CaseFiles
    WHERE TenantId = @tenant AND Status = @status AND IsDeleted = 0
    ORDER BY CreatedAt DESC;
    """;

Console.WriteLine("\nWarming up...");
await MeasureAsync(connectionString, querySql, tenantId, status, 5);

Console.WriteLine("Scenario A — WITH covering index");
var withIndex = await MeasureAsync(connectionString, querySql, tenantId, status, iterations);

Console.WriteLine($"Dropping index {IndexName}...");
await ExecuteAsync(connectionString, $"DROP INDEX {IndexName} ON CaseFiles;");

Console.WriteLine("Scenario B — WITHOUT index (table scan)");
var withoutIndex = await MeasureAsync(connectionString, querySql, tenantId, status, iterations);

Console.WriteLine($"Recreating index {IndexName}...");
await ExecuteAsync(connectionString,
    $"CREATE INDEX {IndexName} ON CaseFiles (TenantId, Status, CreatedAt);");

Console.WriteLine("\n===== RESULTS (paste into docs/performance.md) =====\n");
Console.WriteLine("| Scenario | Avg time | Median time | Logical reads |");
Console.WriteLine("|---|---:|---:|---:|");
Console.WriteLine($"| Without index (table scan) | {withoutIndex.AvgMs:F2} ms | {withoutIndex.MedianMs:F2} ms | {withoutIndex.LogicalReads:N0} |");
Console.WriteLine($"| With covering index | {withIndex.AvgMs:F2} ms | {withIndex.MedianMs:F2} ms | {withIndex.LogicalReads:N0} |");

var speedup = withoutIndex.AvgMs / Math.Max(withIndex.AvgMs, 0.0001);
var readsCut = withoutIndex.LogicalReads == 0 ? 0 : 100.0 * (withoutIndex.LogicalReads - withIndex.LogicalReads) / withoutIndex.LogicalReads;
Console.WriteLine($"\nSpeed-up: {speedup:F1}× · logical reads reduced by {readsCut:F1}%");

return;

static int ArgValue(string name, int fallback)
{
    var raw = ArgValueString(name);
    return int.TryParse(raw, out var value) ? value : fallback;
}

static string? ArgValueString(string name)
{
    var args = Environment.GetCommandLineArgs();
    var index = Array.IndexOf(args, name);
    return index >= 0 && index < args.Length - 1 ? args[index + 1] : null;
}

/// <summary>
/// Runs the query <paramref name="iterations"/> times on one connection and reports the
/// elapsed time plus the logical reads it cost. Reads are taken as the delta of the session's
/// cumulative counter in <c>sys.dm_exec_sessions</c> — more reliable than scraping the text of
/// <c>SET STATISTICS IO</c>, and it measures exactly the work this session did.
/// </summary>
static async Task<Measurement> MeasureAsync(string conn, string sql, Guid tenant, string status, int iterations)
{
    var timings = new List<double>(iterations);
    var reads = new List<long>(iterations);

    await using var connection = new SqlConnection(conn);
    await connection.OpenAsync();

    for (var i = 0; i < iterations; i++)
    {
        var readsBefore = await SessionLogicalReadsAsync(connection);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@tenant", tenant);
        command.Parameters.AddWithValue("@status", status);

        var sw = Stopwatch.StartNew();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync()) { /* drain */ }
        }
        sw.Stop();

        var readsAfter = await SessionLogicalReadsAsync(connection);

        timings.Add(sw.Elapsed.TotalMilliseconds);
        reads.Add(readsAfter - readsBefore);
    }

    timings.Sort();
    reads.Sort();
    return new Measurement(timings.Average(), timings[timings.Count / 2], reads[reads.Count / 2]);
}

static async Task<long> SessionLogicalReadsAsync(SqlConnection connection)
{
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT logical_reads FROM sys.dm_exec_sessions WHERE session_id = @@SPID";
    return Convert.ToInt64(await command.ExecuteScalarAsync());
}

static async Task ExecuteAsync(string conn, string sql)
{
    await using var connection = new SqlConnection(conn);
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = sql;
    await command.ExecuteNonQueryAsync();
}

static async Task<T> ScalarAsync<T>(string conn, string sql)
{
    await using var connection = new SqlConnection(conn);
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = sql;
    var result = await command.ExecuteScalarAsync();
    return (T)result!;
}

internal readonly record struct Measurement(double AvgMs, double MedianMs, long LogicalReads);
