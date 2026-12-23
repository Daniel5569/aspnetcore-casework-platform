# Casework Platform: details

Full technical text. The short version is in the [README](../README.md).

**A back-end for a public-administration digital desk (sportello digitale), built with .NET 9.**
A clerk files a case (pratica) for a citizen; the public body (ente) reviews, integrates and closes it —
with a full audit trail, multi-tenant isolation, temporal history and SLA tracking.

[![CI](https://github.com/Daniel5569/aspnetcore-casework-platform/actions/workflows/ci.yml/badge.svg)](https://github.com/Daniel5569/aspnetcore-casework-platform/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-9.0-512BD4)
![C#](https://img.shields.io/badge/C%23-13-239120)
![License](https://img.shields.io/badge/license-MIT-blue)

> A portfolio project with invented data: it has never been used by a real public office.
> Modular monolith, clean layering, and one `docker compose up` to run it.

---

## Screenshots

**Back-office dashboard** — case counts by status, SLA breaches, and the most recent cases.

![Back-office dashboard](img/admin-dashboard.png)

**Case detail** — the full transition timeline, SLA dates, attachments, and only the actions the
state machine currently allows. Note the citizen's codice fiscale is masked.

![Case detail](img/admin-case-detail.png)

**Case list** — filter by status, paginated.

![Case list](img/admin-cases.png)

**OpenAPI reference (Scalar)** — every endpoint with descriptions, schemas and the JWT Bearer scheme.

![OpenAPI reference](img/api-scalar.png)

**Reports (MVC)** — approval rate by case type, rendered by a classic MVC controller alongside the
Razor Pages back-office.

![Reports](img/admin-reports.png)

---

## Quickstart

The API requires only Docker. The back-office also needs the .NET 9 SDK.

```bash
git clone https://github.com/Daniel5569/aspnetcore-casework-platform.git
cd aspnetcore-casework-platform
docker compose up -d
```

The first run takes a couple of minutes: SQL Server initialises its system databases, then the API
waits for it to report healthy before applying migrations and seeding demo data. Subsequent starts
are quick.

Then:

- **API + OpenAPI UI (Scalar):** http://localhost:8081/scalar/v1
- **Back-office (Razor Pages):** run it locally against the same database (see below) or add it to compose
- **Keycloak:** http://localhost:8080 (admin / admin)
- **Health:** http://localhost:8081/health

The API migrates the database and seeds demo data on startup. To call secured endpoints from Scalar,
grab a development token and click **Authorize**:

```bash
curl "http://localhost:8081/dev/token?role=Supervisor&tenantCode=RM"
```

### Run the back-office locally

The back-office reads the same database, and only the API creates and seeds it, so start the whole stack first:

```bash
docker compose up -d
dotnet run --project src/Casework.Admin --urls http://localhost:5200
# → http://localhost:5200  (Dashboard · Cases · Reports)
```

---

## Requirement → where it is proven

Every capability below is backed by real, runnable code — not prose.

| Requirement | Where in the repo |
|---|---|
| .NET 8 / .NET 9 | Targets `net9.0`; version centralised in `Directory.Build.props`; LTS-compatible |
| High-performance web apps | `docs/performance.md` with measured before/after numbers, `AsNoTracking`, composite indexes, projections |
| Minimal APIs | All public endpoints; grouped with `MapGroup` + `TypedResults` (`src/Casework.Api/Endpoints`) |
| ASP.NET Core (8/9) | `Casework.Api` + `Casework.Admin` |
| RESTful Web API | Correct verbs & status codes, RFC 9457 `ProblemDetails`, pagination (`X-Total-Count`), `/api/v1` versioning |
| MVC and Razor Pages | `Casework.Admin`: Razor Pages back-office **and** an MVC `ReportsController` |
| Native Dependency Injection | `AddInfrastructure` / `AddCaseworkAuth`; scoped/singleton lifetimes chosen deliberately |
| Middleware pipeline | Correlation-ID, Serilog request logging, global `IExceptionHandler`, native rate limiting |
| Model binding & validation | FluentValidation via a generic endpoint filter; codice fiscale value object |
| EF Core 8/9 | `Casework.Infrastructure` (SQL Server provider) |
| Code First | Versioned migrations; no scaffolding from an existing DB |
| Advanced LINQ | Projections to DTOs, `GroupBy` aggregates, joins, streaming `IAsyncEnumerable` export |
| Query optimisation & tuning | `docs/performance.md`: composite index, logical-reads before/after, `tools/Casework.Bench` |
| Migrations & schema management | Initial migration + CI check that the model has no un-migrated changes |
| C# 12/13 | Records, primary constructors, collection expressions, `required`, switch expressions |
| Advanced pattern matching | The case state machine (`CaseWorkflow`) |
| Async/await & concurrency | `CancellationToken` throughout, `IAsyncEnumerable` export, `BackgroundService` outbox |
| Nullable reference types | `<Nullable>enable</Nullable>` + `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` |
| OpenAPI / Swagger | Generated OpenAPI document + Scalar UI + Bearer security scheme |
| JWT Bearer | `AddJwtBearer` with full issuer/audience/lifetime/signature validation |
| OAuth2 / OpenID Connect | Keycloak in `docker-compose`, realm imported from `keycloak/realm-export.json`. By default the API validates local development tokens; set `Jwt__Authority` to use Keycloak |
| IdentityServer / Keycloak | Keycloak realm with roles mapped to .NET claims |
| External system integration | `Infrastructure/Integrations`: REST client via `IHttpClientFactory` + resilience (Polly) |
| SQL Server | SQL Server 2022 in `docker-compose`, with **temporal tables** |
| CI/CD & pipeline | GitHub Actions: build (warnings-as-errors), unit + integration tests, migration check, Docker build |

---

## Architecture

A **modular monolith** with a strictly one-way dependency flow:

```
Casework.Domain          entities, value objects, the case state machine, domain exceptions
        ▲                (ZERO dependencies on EF Core or ASP.NET Core)
        │
Casework.Application      DTOs, FluentValidation validators, port interfaces
        ▲
Casework.Infrastructure   DbContext, EF configurations, migrations, audit interceptor,
        ▲                 outbox, integrations, seeding
        │
Casework.Api  /  Casework.Admin   Minimal APIs / Razor Pages + MVC
```

The domain is the core and knows nothing about the database or the web. That isolation is enforced
by project references (the domain project has none) and is the clearest signal that business rules
are testable in isolation — which they are (`tests/Casework.UnitTests`, no I/O).

**The case lifecycle** is defined once, as a switch expression, and every transition goes through it:

```
Draft → Submitted → UnderReview → (InfoRequested ⇄ UnderReview) → Approved | Rejected → Archived
```

Any transition not explicitly listed is illegal by construction and throws a domain exception
(mapped to HTTP 422) — no caller can invent a state change the business never approved.

### Details that matter

- **Temporal tables (SQL Server):** `CaseFiles` is system-versioned; `GET /api/v1/cases/{id}/history?asOf=`
  reconstructs any past state via `TemporalAsOf` / `TemporalAll`.
- **Append-only audit trail:** a `SaveChangesInterceptor` writes an immutable `AuditEvent` for every
  insert/update/delete, with user, correlation-id and redaction of personal data. It runs in the
  persistence pipeline, so it can't be forgotten.
- **Multi-tenancy + soft delete as global query filters:** isolation keys off the JWT `tenant_id`
  claim, so a query in the API can't accidentally leak another ente's data. The back-office has no login and reads all tenants.
- **Optimistic concurrency:** `rowversion` on `CaseFile`; a conflicting update returns `409 Conflict`.
- **Outbox pattern:** notifications are written in the same transaction as the business change and
  delivered by a `BackgroundService` with retries and dead-lettering.
- **Separation of duties:** approving a case requires a supervisor from the same tenant who is *not*
  the officer that instructed it — enforced with resource-based authorization in the API. The back-office does not apply this rule.

---

## Performance

The flagship search query (filter by tenant + status, order by created date, paginated), measured
over **200,000 seeded cases**, 30 iterations after a warm-up. Produced by `tools/Casework.Bench` —
these numbers are the tool's output, not hand-written:

| Scenario | Avg time | Median time | Logical reads |
|---|---:|---:|---:|
| Without index (table scan) | 15.45 ms | 14.99 ms | 12,979 |
| **With composite index** `(TenantId, Status, CreatedAt)` | **0.75 ms** | **0.64 ms** | **66** |

**20.5× faster, 99.5% fewer logical reads.** The composite index matches the query's filter *and*
its sort order, so SQL Server seeks a small ordered range instead of scanning 200k rows and sorting
them. Logical reads are the honest metric — elapsed time flatters a warm buffer pool, while reads
count the 8 KB pages actually touched.

Reproduce it yourself:

```bash
docker compose up -d sqlserver
dotnet run --project tools/Casework.Bench -c Release -- --count 200000 --iterations 30
```

See [`docs/performance.md`](performance.md) for the full method and the other performance
choices (`AsNoTracking`, DTO projections, streaming export, server-side paging).

---

## Testing

| Level | Covers | Tech |
|---|---|---|
| Unit | State machine, codice fiscale checksum, SLA/overdue rules, validators | xUnit + FluentAssertions |
| Integration | Real endpoints on **SQL Server via Testcontainers** (not in-memory), auth included | xUnit + `WebApplicationFactory` |

Integration tests assert the *failure* modes on purpose: illegal transition → `422`, concurrency
conflict → `409`, cross-tenant read → `404` (not `403`, to avoid revealing the resource exists),
separation-of-duties → `403`.

```bash
dotnet test
```

---

## Security

- JWT Bearer with full validation (issuer, audience, lifetime, signature) — never `ValidateIssuer = false`.
- Keycloak (OIDC) realm imported automatically; realm roles mapped to .NET claims.
- Native rate limiting on write endpoints; security headers (nosniff, frame options, CSP on the back-office).
- Uploads validated by extension **and** magic bytes, size-capped, SHA-256 hashed.
- No secrets in the repo: local dev uses a clearly-labelled dev key; compose uses environment variables.
- Personal data (codice fiscale) is never written to logs in clear and is masked in API responses.

---

## Design decisions

- **Modular monolith, not microservices.** One well-factored deployable communicates competence better
  than five half-built services, and matches the problem size.
- **No generic `Repository<T>` over EF Core.** `DbContext` already is a unit of work; a repository on top
  would only hide LINQ and add indirection.
- **No MediatR.** The app is small enough that endpoint handlers reading the `DbContext` directly are
  clearer than a bus. It would be added only with a concrete reason.
- **Curated analyzer policy.** Warnings are errors; a short, documented set of purely stylistic /
  micro-performance rules is relaxed in `.editorconfig` rather than disabling analysis wholesale.

---

## Not included (and why)

- **SOAP client** — the integration port (`IExternalProtocolRegistry`) is abstracted and implemented
  over REST; a SOAP adapter would slot in behind the same interface. Left out to avoid shipping an
  unused code path.
- **Angular front-end** — the back-office (Razor Pages + MVC)
  already demonstrates the server-rendered UI stack.
- **Production secrets management** — wired for environment variables / user-secrets; a real deployment
  would source these from a vault.

---

## Tech stack

.NET 9 · ASP.NET Core 9 · EF Core 9 (SQL Server 2022, temporal tables) · Keycloak 26 · FluentValidation ·
Serilog · Polly resilience · xUnit + FluentAssertions + Testcontainers · Scalar (OpenAPI) · Docker · GitHub Actions.

## License

MIT — see [LICENSE](../LICENSE).
