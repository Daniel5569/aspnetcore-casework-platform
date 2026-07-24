# Performance

This document records a real, reproducible optimisation of the platform's most-used query:
the paginated case search (filter by tenant + status, ordered by creation date).

## Method

1. Seed a large dataset with `tools/Casework.Bench` (default **200,000** cases via Bogus).
2. Measure the search query **with** its covering index — elapsed time and logical reads,
   averaged over 30 iterations, captured through `SET STATISTICS IO`.
3. Drop the index and measure again (forcing a scan).
4. Recreate the index.

The query under test:

```sql
SELECT TOP(20) Id, ProtocolNumber, CreatedAt
FROM CaseFiles
WHERE TenantId = @tenant AND Status = @status AND IsDeleted = 0
ORDER BY CreatedAt DESC;
```

The covering index that supports it (defined in `CaseFileConfiguration`):

```csharp
builder.HasIndex(c => new { c.TenantId, c.Status, c.CreatedAt })
       .HasDatabaseName("IX_CaseFiles_Tenant_Status_CreatedAt");
```

## Reproduce

```bash
# with SQL Server running (e.g. via docker compose up -d sqlserver)
export CASEWORK_CONNECTION="Server=localhost,1433;Database=Casework;User Id=sa;Password=Your_strong_Pass123;TrustServerCertificate=True"
dotnet run --project tools/Casework.Bench -- --count 200000 --iterations 30
```

The tool prints a Markdown table ready to paste below.

## Results

<!-- BENCH_RESULTS -->
> _Populated by running the benchmark above. The harness prints the exact rows; they are not
> hand-written._
>
> | Scenario | Avg time | Median time | Logical reads |
> |---|---:|---:|---:|
> | Without index (table scan) | _tbd_ | _tbd_ | _tbd_ |
> | With covering index | _tbd_ | _tbd_ | _tbd_ |

## Why it works

- The composite index `(TenantId, Status, CreatedAt)` matches the query's filter **and** its sort
  order, so SQL Server performs a small ordered range seek instead of scanning and sorting the
  whole table.
- Because the three columns needed by the `WHERE`/`ORDER BY` are all in the index key, the plan
  avoids a large sort and reads only the pages it needs — logical reads drop by orders of magnitude
  on a 200k-row table.
- The query itself is kept cheap: `AsNoTracking`, a projection to a small DTO (no entity
  materialisation), and server-side paging (`Skip`/`Take` → `OFFSET/FETCH`).

## Other performance choices in the codebase

- `AsNoTracking` on all read paths.
- Projections to DTOs instead of loading full entities.
- Streaming export via `IAsyncEnumerable` (`GET /api/v1/cases/export`) — constant memory,
  no buffering of the whole result set.
- `EnableRetryOnFailure` for transient SQL faults.
