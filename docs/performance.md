# Performance

This document records a real, reproducible optimisation of the platform's most-used query:
the paginated case search (filter by tenant + status, ordered by creation date).

## Method

1. Seed a large dataset with `tools/Casework.Bench` (default **200,000** cases via Bogus).
2. Measure the search query **with** its composite index — elapsed time and logical reads,
   averaged over 30 iterations, captured through `SET STATISTICS IO`.
3. Drop the index and measure again (forcing a scan).
4. Recreate the index.

Logical reads are taken as the delta of the session's cumulative counter in
`sys.dm_exec_sessions` around each execution — more reliable than scraping the text of
`SET STATISTICS IO`, and it attributes exactly the work this session did.

The query under test:

```sql
SELECT TOP(20) Id, ProtocolNumber, CreatedAt
FROM CaseFiles
WHERE TenantId = @tenant AND Status = @status AND IsDeleted = 0
ORDER BY CreatedAt DESC;
```

The composite index that supports it (defined in `CaseFileConfiguration`):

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

Measured on **200,000 seeded cases**, 30 iterations after a warm-up, SQL Server 2022 in Docker
(2 GB cap) on a Windows 11 laptop. These rows are the harness's own output, not hand-written.

| Scenario | Avg time | Median time | Logical reads |
|---|---:|---:|---:|
| Without index (table scan) | 15.45 ms | 14.99 ms | 12,979 |
| **With composite index** | **0.75 ms** | **0.64 ms** | **66** |

**20.5× faster, with 99.5% fewer logical reads.**

Logical reads are the honest metric here: elapsed time flatters a warm buffer pool, whereas reads
count the 8 KB pages SQL Server actually had to touch. Dropping from 12,979 pages to 66 is the
difference between reading the whole table and seeking straight to the rows that matter.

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
