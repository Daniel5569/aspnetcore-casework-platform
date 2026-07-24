# Architecture

## Goals

- Keep business rules independent of frameworks, so they are testable in isolation.
- Make security and data-isolation structural, not something a developer must remember.
- Stay a single, well-factored deployable (modular monolith) — the right size for this problem.

## Layers and dependency flow

```
┌─────────────────────────────────────────────────────────────┐
│  Casework.Api (Minimal APIs)   Casework.Admin (Razor + MVC)   │  presentation
└───────────────┬─────────────────────────────┬───────────────┘
                │                             │
                ▼                             ▼
┌─────────────────────────────────────────────────────────────┐
│  Casework.Infrastructure                                     │  EF Core, migrations,
│  DbContext · configurations · interceptors · outbox · seed   │  interceptor, integrations
└───────────────┬─────────────────────────────────────────────┘
                │
                ▼
┌─────────────────────────────────────────────────────────────┐
│  Casework.Application   DTOs · validators · port interfaces   │  use-case contracts
└───────────────┬─────────────────────────────────────────────┘
                │
                ▼
┌─────────────────────────────────────────────────────────────┐
│  Casework.Domain   entities · value objects · state machine   │  business core
│  (no dependency on EF Core or ASP.NET Core)                   │
└─────────────────────────────────────────────────────────────┘
```

Dependencies point inward only. `Casework.Domain` references nothing external; the compiler
enforces the boundary because the domain project simply has no package or project references
to infrastructure.

## Why these choices

| Decision | Rationale |
|---|---|
| Modular monolith | One deployable is simpler to run, test and reason about than premature microservices. Boundaries are enforced by projects, not network hops. |
| Domain with zero infra deps | Business rules (the state machine, SLA logic, codice fiscale) are unit-tested with no database or web host. |
| No generic repository | `DbContext` is already a unit of work and a repository. Wrapping it hides LINQ and adds indirection for no gain. |
| Interceptor-based audit | Auditing in the persistence pipeline cannot be bypassed by a forgetful caller. |
| Global query filters | Tenant isolation and soft-delete are applied to every query automatically. |
| Outbox + hosted service | Side effects are transactional and delivered reliably, decoupled from the request. |

## The case lifecycle

The state machine is the heart of the domain and lives in one place (`CaseWorkflow`):

```
Draft ──Submit──▶ Submitted ──BeginReview──▶ UnderReview
                                              │  ▲
                              RequestInfo ────┘  │ ProvideInfo
                                              ▼  │
                                         InfoRequested
UnderReview ──Approve──▶ Approved ──Archive──▶ Archived
UnderReview ──Reject───▶ Rejected ──Archive──▶ Archived
```

Every transition is applied through `CaseFile.Apply`, which asks `CaseWorkflow.Next` for the
next status. Illegal moves throw `IllegalCaseTransitionException` (HTTP 422). A history row is
appended for every successful step, and — because `CaseFiles` is a temporal table — the full
row history is retained by SQL Server as well.

## Request pipeline (API)

```
Correlation-Id → Serilog request log → security headers → rate limiter
   → authentication (JWT) → authorization (policies) → endpoint
        → FluentValidation filter → handler → DbContext (+ audit interceptor)
Global IExceptionHandler wraps everything → RFC 9457 ProblemDetails
```
