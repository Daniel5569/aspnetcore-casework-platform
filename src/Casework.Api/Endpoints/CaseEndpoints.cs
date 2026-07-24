using System.Security.Cryptography;
using System.Text.Json;
using Casework.Api.Auth;
using Casework.Api.Filters;
using Casework.Application.Abstractions;
using Casework.Application.Cases;
using Casework.Application.Common;
using Casework.Domain.Cases;
using Casework.Domain.Documents;
using Casework.Domain.Outbox;
using Casework.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casework.Api.Endpoints;

/// <summary>All case (pratica) endpoints, grouped under <c>/api/v1/cases</c>.</summary>
public static class CaseEndpoints
{
    public static IEndpointRouteBuilder MapCaseEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/cases")
            .WithTags("Cases")
            .RequireAuthorization(Policies.RequireClerk);

        group.MapPost("/", CreateCase)
            .AddEndpointFilter<ValidationFilter<CreateCaseRequest>>()
            .RequireRateLimiting("write")
            .WithSummary("Open a new case in Draft.");

        group.MapPost("/{id:guid}/submit", SubmitCase)
            .RequireRateLimiting("write")
            .WithSummary("Submit a Draft case (Draft → Submitted) and enqueue notification via the outbox.");

        group.MapPost("/{id:guid}/transitions", Transition)
            .AddEndpointFilter<ValidationFilter<TransitionRequest>>()
            .RequireRateLimiting("write")
            .WithSummary("Apply a workflow action; approval enforces separation of duties.");

        group.MapGet("/", Search)
            .AddEndpointFilter<ValidationFilter<CaseSearchQuery>>()
            .WithSummary("Filtered, paginated, whitelisted-sort search. Total in X-Total-Count.");

        group.MapGet("/{id:guid}", GetById)
            .WithSummary("Full case with documents and history.");

        group.MapGet("/{id:guid}/history", GetHistory)
            .WithSummary("Temporal history of the case; optional ?asOf= for a point in time.");

        group.MapPost("/{id:guid}/documents", UploadDocument)
            .DisableAntiforgery()
            .RequireRateLimiting("write")
            .WithSummary("Upload an attachment (SHA-256 hashed, MIME + magic-byte validated).");

        group.MapGet("/export", ExportNdjson)
            .WithSummary("Stream all cases as NDJSON via IAsyncEnumerable (no buffering).");

        return app;
    }

    private static async Task<Created<CaseDetailDto>> CreateCase(
        CreateCaseRequest request,
        CaseworkDbContext db,
        ICurrentUser user,
        TimeProvider clock,
        IProtocolNumberGenerator protocolGenerator,
        CancellationToken ct)
    {
        var tenantId = user.TenantId ?? throw new UnauthorizedAccessException("Token carries no tenant.");
        var caseType = await db.CaseTypes.FirstOrDefaultAsync(t => t.Id == request.CaseTypeId, ct)
            ?? throw new KeyNotFoundException("Case type not found.");
        if (!await db.Citizens.AnyAsync(c => c.Id == request.CitizenId, ct))
        {
            throw new KeyNotFoundException("Citizen not found.");
        }

        var tenant = await db.Tenants.FirstAsync(t => t.Id == tenantId, ct);
        var protocol = protocolGenerator.Generate(tenant.Code, clock.GetUtcNow());

        var caseFile = CaseFile.Draft(tenantId, protocol, caseType, request.CitizenId, request.Subject);
        db.CaseFiles.Add(caseFile);
        await db.SaveChangesAsync(ct);

        var detail = await LoadDetailAsync(db, caseFile.Id, clock, ct);
        return TypedResults.Created($"/api/v1/cases/{caseFile.Id}", detail!);
    }

    private static async Task<Ok<CaseDetailDto>> SubmitCase(
        Guid id, CaseworkDbContext db, ICurrentUser user, TimeProvider clock, CancellationToken ct)
    {
        var caseFile = await db.CaseFiles.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException("Case not found.");

        var now = clock.GetUtcNow();
        caseFile.Apply(CaseAction.Submit, user.SubjectId, now);

        // Enqueue the external-system notification in the SAME transaction (outbox pattern).
        db.OutboxMessages.Add(new OutboxMessage(
            caseFile.TenantId,
            "CaseSubmitted",
            JsonSerializer.Serialize(new { caseFile.Id, caseFile.ProtocolNumber, caseFile.Subject }),
            now));

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await LoadDetailAsync(db, id, clock, ct))!);
    }

    private static async Task<Ok<CaseDetailDto>> Transition(
        Guid id,
        TransitionRequest request,
        CaseworkDbContext db,
        ICurrentUser user,
        TimeProvider clock,
        IAuthorizationService authorization,
        HttpContext http,
        CancellationToken ct)
    {
        var caseFile = await db.CaseFiles.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException("Case not found.");

        if (request.Action == CaseAction.Approve)
        {
            var result = await authorization.AuthorizeAsync(http.User, caseFile, Policies.CanApproveCase);
            if (!result.Succeeded)
            {
                throw new UnauthorizedAccessException("Approval requires a supervisor other than the instructing officer.");
            }
        }

        caseFile.Apply(request.Action, user.SubjectId, clock.GetUtcNow(), request.Note);
        await db.SaveChangesAsync(ct); // concurrency conflict → DbUpdateConcurrencyException → 409

        return TypedResults.Ok((await LoadDetailAsync(db, id, clock, ct))!);
    }

    private static async Task<Ok<PagedResult<CaseSummaryDto>>> Search(
        [AsParameters] CaseSearchQuery query,
        CaseworkDbContext db,
        TimeProvider clock,
        HttpContext http,
        CancellationToken ct)
    {
        var now = clock.GetUtcNow();

        var rows =
            from c in db.CaseFiles.AsNoTracking()
            join type in db.CaseTypes.AsNoTracking() on c.CaseTypeId equals type.Id
            join citizen in db.Citizens.AsNoTracking() on c.CitizenId equals citizen.Id
            select new { Case = c, TypeName = type.Name, CitizenName = citizen.FullName };

        if (query.Status is { } status)
        {
            rows = rows.Where(r => r.Case.Status == status);
        }

        if (query.OverdueOnlyOrDefault)
        {
            rows = rows.Where(r => r.Case.DueAt != null && r.Case.DecidedAt == null
                                   && now > r.Case.DueAt && r.Case.Status != CaseStatus.Archived);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search;
            rows = rows.Where(r => r.Case.ProtocolNumber.Contains(term)
                                   || r.Case.Subject.Contains(term)
                                   || r.CitizenName.Contains(term));
        }

        var total = await rows.LongCountAsync(ct);

        rows = query.SortOrDefault switch
        {
            CaseSortField.CreatedAtAsc => rows.OrderBy(r => r.Case.CreatedAt),
            CaseSortField.DueAtAsc => rows.OrderBy(r => r.Case.DueAt),
            CaseSortField.ProtocolNumber => rows.OrderBy(r => r.Case.ProtocolNumber),
            // Status is stored as a string, so this sorts by status name — deliberate and stable.
            CaseSortField.Status => rows.OrderBy(r => r.Case.Status).ThenByDescending(r => r.Case.CreatedAt),
            _ => rows.OrderByDescending(r => r.Case.CreatedAt)
        };

        var items = await rows
            .Skip(query.Skip)
            .Take(query.NormalisedPageSize)
            .Select(r => new CaseSummaryDto(
                r.Case.Id,
                r.Case.ProtocolNumber,
                r.Case.Subject,
                r.Case.Status,
                r.TypeName,
                r.CitizenName,
                r.Case.DueAt,
                r.Case.DueAt != null && r.Case.DecidedAt == null && now > r.Case.DueAt && r.Case.Status != CaseStatus.Archived,
                r.Case.CreatedAt))
            .ToListAsync(ct);

        http.Response.Headers["X-Total-Count"] = total.ToString();
        return TypedResults.Ok(new PagedResult<CaseSummaryDto>(items, query.NormalisedPage, query.NormalisedPageSize, total));
    }

    private static async Task<Ok<CaseDetailDto>> GetById(
        Guid id, CaseworkDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var detail = await LoadDetailAsync(db, id, clock, ct)
            ?? throw new KeyNotFoundException("Case not found.");
        return TypedResults.Ok(detail);
    }

    private static async Task<Ok<List<CaseHistoryEntryDto>>> GetHistory(
        Guid id, DateTimeOffset? asOf, CaseworkDbContext db, CancellationToken ct)
    {
        var query = asOf is { } at
            ? db.CaseFiles.TemporalAsOf(at.UtcDateTime).Where(c => c.Id == id)
            : db.CaseFiles.TemporalAll().Where(c => c.Id == id);

        var entries = await query
            .OrderBy(c => EF.Property<DateTime>(c, "ValidFrom"))
            .Select(c => new CaseHistoryEntryDto(
                c.Status,
                c.AssignedToSubjectId,
                EF.Property<DateTime>(c, "ValidFrom"),
                EF.Property<DateTime>(c, "ValidTo")))
            .ToListAsync(ct);

        if (entries.Count == 0)
        {
            throw new KeyNotFoundException("Case not found.");
        }

        return TypedResults.Ok(entries);
    }

    private static async Task<Created<DocumentDto>> UploadDocument(
        Guid id,
        IFormFile file,
        CaseworkDbContext db,
        ICurrentUser user,
        TimeProvider clock,
        IWebHostEnvironment env,
        CancellationToken ct)
    {
        var caseFile = await db.CaseFiles.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException("Case not found.");

        var header = new byte[8];
        await using (var peek = file.OpenReadStream())
        {
            _ = await peek.ReadAsync(header.AsMemory(), ct);
        }

        if (!UploadValidation.IsAllowed(file.FileName, file.Length, header, out var error))
        {
            throw new Casework.Domain.Common.DomainValidationException(error);
        }

        var uploads = Path.Combine(env.ContentRootPath, "uploads");
        Directory.CreateDirectory(uploads);
        var storageKey = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName)}";
        var path = Path.Combine(uploads, storageKey);

        string hash;
        await using (var target = File.Create(path))
        await using (var source = file.OpenReadStream())
        {
            await source.CopyToAsync(target, ct);
            target.Position = 0;
            hash = Convert.ToHexString(await SHA256.HashDataAsync(target, ct)).ToLowerInvariant();
        }

        var document = new Document(
            caseFile.TenantId, id, file.FileName, file.ContentType ?? "application/octet-stream",
            file.Length, hash, storageKey, clock.GetUtcNow(), user.SubjectId);

        db.Documents.Add(document);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created(
            $"/api/v1/cases/{id}/documents/{document.Id}",
            new DocumentDto(document.Id, document.FileName, document.ContentType, document.SizeBytes, document.Sha256, document.UploadedAt));
    }

    private static async Task ExportNdjson(CaseworkDbContext db, HttpContext http, TimeProvider clock, CancellationToken ct)
    {
        http.Response.ContentType = "application/x-ndjson";
        var now = clock.GetUtcNow();
        var newline = "\n"u8.ToArray();

        var stream =
            (from c in db.CaseFiles.AsNoTracking()
             join type in db.CaseTypes.AsNoTracking() on c.CaseTypeId equals type.Id
             join citizen in db.Citizens.AsNoTracking() on c.CitizenId equals citizen.Id
             orderby c.CreatedAt
             select new CaseSummaryDto(
                 c.Id, c.ProtocolNumber, c.Subject, c.Status, type.Name, citizen.FullName,
                 c.DueAt,
                 c.DueAt != null && c.DecidedAt == null && now > c.DueAt && c.Status != CaseStatus.Archived,
                 c.CreatedAt))
            .AsAsyncEnumerable();

        await foreach (var item in stream.WithCancellation(ct))
        {
            await JsonSerializer.SerializeAsync(http.Response.Body, item, cancellationToken: ct);
            await http.Response.Body.WriteAsync(newline, ct);
        }
    }

    private static async Task<CaseDetailDto?> LoadDetailAsync(
        CaseworkDbContext db, Guid id, TimeProvider clock, CancellationToken ct)
    {
        var caseFile = await db.CaseFiles.AsNoTracking()
            .Include(c => c.Documents)
            .Include(c => c.Transitions)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (caseFile is null)
        {
            return null;
        }

        var type = await db.CaseTypes.AsNoTracking().FirstAsync(t => t.Id == caseFile.CaseTypeId, ct);
        var citizen = await db.Citizens.AsNoTracking().FirstAsync(c => c.Id == caseFile.CitizenId, ct);

        return new CaseDetailDto(
            caseFile.Id,
            caseFile.ProtocolNumber,
            caseFile.Subject,
            caseFile.Status,
            type.Name,
            citizen.FullName,
            citizen.FiscalCode.Masked(),
            caseFile.SlaDays,
            caseFile.SubmittedAt,
            caseFile.DueAt,
            caseFile.DecidedAt,
            caseFile.IsOverdue(clock.GetUtcNow()),
            caseFile.AssignedToSubjectId,
            CaseWorkflow.AllowedActions(caseFile.Status),
            [.. caseFile.Documents.Select(d => new DocumentDto(d.Id, d.FileName, d.ContentType, d.SizeBytes, d.Sha256, d.UploadedAt))],
            [.. caseFile.Transitions.OrderBy(t => t.PerformedAt).Select(t => new TransitionDto(t.FromStatus, t.ToStatus, t.Action, t.PerformedBySubjectId, t.PerformedAt, t.Note))]);
    }
}
