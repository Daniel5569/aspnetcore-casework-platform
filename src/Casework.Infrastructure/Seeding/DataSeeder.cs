using Bogus;
using Casework.Domain.Cases;
using Casework.Domain.Citizens;
using Casework.Domain.Tenancy;
using Casework.Domain.ValueObjects;
using Casework.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Casework.Infrastructure.Seeding;

/// <summary>
/// Deterministic (fixed-seed) data generator built on Bogus. Used both for a small demo
/// dataset at startup and for the large performance dataset created by the Bench tool.
/// </summary>
public sealed class DataSeeder(CaseworkDbContext db, TimeProvider clock, ILogger<DataSeeder> logger)
{
    // Fixed ids so dev tokens and the Keycloak realm can reference stable tenants.
    public static readonly Guid RomaTenantId = new("11111111-1111-1111-1111-111111111111");
    public static readonly Guid MilanoTenantId = new("22222222-2222-2222-2222-222222222222");

    private static readonly (Guid Id, string Name, string Code)[] Tenants =
    [
        (RomaTenantId, "Comune di Roma", "RM"),
        (MilanoTenantId, "Comune di Milano", "MI")
    ];

    private static readonly (string Code, string Name, int Sla, bool Attach)[] CaseTypes =
    [
        ("RES", "Certificato di residenza", 15, false),
        ("EDIL", "Permesso edilizio", 60, true),
        ("SUS", "Sussidio sociale", 30, true),
        ("SUAP", "Pratica attività produttiva", 45, true)
    ];

    /// <summary>Ensures reference data exists and tops up case files to <paramref name="targetCases"/>.</summary>
    public async Task SeedAsync(int targetCases, CancellationToken cancellationToken = default)
    {
        Randomizer.Seed = new Random(20260724);
        var now = clock.GetUtcNow();

        var tenants = await EnsureTenantsAsync(cancellationToken);
        var caseTypesByTenant = await EnsureCaseTypesAsync(tenants, cancellationToken);
        var citizensByTenant = await EnsureCitizensAsync(tenants, cancellationToken);

        var existing = await db.CaseFiles.IgnoreQueryFilters().CountAsync(cancellationToken);
        var toCreate = targetCases - existing;
        if (toCreate <= 0)
        {
            logger.LogInformation("Seed skipped: {Existing} cases already present.", existing);
            return;
        }

        logger.LogInformation("Seeding {Count} case files...", toCreate);
        const int batchSize = 5_000;
        var created = 0;

        while (created < toCreate)
        {
            var batch = Math.Min(batchSize, toCreate - created);
            for (var i = 0; i < batch; i++)
            {
                var tenant = Pick(tenants);
                var caseType = Pick(caseTypesByTenant[tenant.Id]);
                var citizen = Pick(citizensByTenant[tenant.Id]);

                // Continue the sequence past whatever is already stored. Restarting at zero
                // would regenerate protocol numbers that exist and violate the unique index
                // on (TenantId, ProtocolNumber) when topping an existing database up.
                var protocol = $"{tenant.Code}-{now:yyyy}-{existing + created + i:D8}";
                var caseFile = CaseFile.Draft(tenant.Id, protocol, caseType, citizen.Id, $"{caseType.Name} — {citizen.FullName}");
                AdvanceRandomly(caseFile, now);
                db.CaseFiles.Add(caseFile);
            }

            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
            created += batch;
            logger.LogInformation("  seeded {Created}/{Total}", created, toCreate);
        }
    }

    private static void AdvanceRandomly(CaseFile caseFile, DateTimeOffset now)
    {
        var faker = new Faker();
        var createdAt = now.AddDays(-faker.Random.Int(0, 120));
        var steps = faker.Random.Int(0, 6);
        var cursor = createdAt;

        // Walk the real workflow so statuses and history are internally consistent.
        CaseAction[] path =
        [
            CaseAction.Submit, CaseAction.BeginReview, CaseAction.Approve, CaseAction.Archive
        ];

        for (var s = 0; s < steps && s < path.Length; s++)
        {
            if (!CaseWorkflow.CanApply(caseFile.Status, path[s]))
            {
                break;
            }

            cursor = cursor.AddHours(faker.Random.Int(1, 72));
            caseFile.Apply(path[s], "seed-clerk", cursor);
        }
    }

    private async Task<List<Tenant>> EnsureTenantsAsync(CancellationToken ct)
    {
        var existing = await db.Tenants.ToListAsync(ct);
        if (existing.Count > 0)
        {
            return existing;
        }

        var created = Tenants.Select(t => new Tenant(t.Id, t.Name, t.Code)).ToList();
        db.Tenants.AddRange(created);
        await db.SaveChangesAsync(ct);
        return created;
    }

    private async Task<Dictionary<Guid, List<CaseType>>> EnsureCaseTypesAsync(List<Tenant> tenants, CancellationToken ct)
    {
        var result = new Dictionary<Guid, List<CaseType>>();
        foreach (var tenant in tenants)
        {
            var existing = await db.CaseTypes.IgnoreQueryFilters().Where(c => c.TenantId == tenant.Id).ToListAsync(ct);
            if (existing.Count == 0)
            {
                existing = CaseTypes.Select(c => new CaseType(tenant.Id, c.Code, c.Name, c.Sla, c.Attach)).ToList();
                db.CaseTypes.AddRange(existing);
                await db.SaveChangesAsync(ct);
            }

            result[tenant.Id] = existing;
        }

        return result;
    }

    private async Task<Dictionary<Guid, List<Citizen>>> EnsureCitizensAsync(List<Tenant> tenants, CancellationToken ct)
    {
        var result = new Dictionary<Guid, List<Citizen>>();
        foreach (var tenant in tenants)
        {
            var existing = await db.Citizens.IgnoreQueryFilters().Where(c => c.TenantId == tenant.Id).ToListAsync(ct);
            if (existing.Count == 0)
            {
                var faker = new Faker("it");
                existing = Enumerable.Range(0, 500).Select(_ =>
                {
                    var name = faker.Name.FullName();
                    return new Citizen(tenant.Id, GenerateFiscalCode(faker), name, faker.Internet.Email(), faker.Phone.PhoneNumber());
                }).ToList();
                db.Citizens.AddRange(existing);
                await db.SaveChangesAsync(ct);
                db.ChangeTracker.Clear();
                existing = await db.Citizens.IgnoreQueryFilters().Where(c => c.TenantId == tenant.Id).ToListAsync(ct);
            }

            result[tenant.Id] = existing;
        }

        return result;
    }

    /// <summary>
    /// Builds a codice fiscale with a valid control character by generating the first 15
    /// characters in the standard pattern and letting the value object accept exactly the
    /// one control letter that checks out.
    /// </summary>
    private static CodiceFiscale GenerateFiscalCode(Faker faker)
    {
        const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        string L(int n) => new(Enumerable.Range(0, n).Select(_ => faker.Random.Char('A', 'Z')).ToArray());
        string D(int n) => faker.Random.Int(0, (int)Math.Pow(10, n) - 1).ToString().PadLeft(n, '0');

        var first15 = $"{L(6)}{D(2)}{L(1)}{D(2)}{L(1)}{D(3)}";
        foreach (var control in letters)
        {
            if (CodiceFiscale.TryCreate(first15 + control, out var cf, out _))
            {
                return cf;
            }
        }

        // Unreachable: exactly one control character is always valid.
        throw new InvalidOperationException("Could not generate a valid codice fiscale.");
    }

    private static T Pick<T>(IReadOnlyList<T> items) => items[Random.Shared.Next(items.Count)];
}
