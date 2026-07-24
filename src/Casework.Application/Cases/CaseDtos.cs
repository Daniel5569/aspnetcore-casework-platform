using Casework.Domain.Cases;

namespace Casework.Application.Cases;

/// <summary>Payload to open a new case in Draft.</summary>
public sealed record CreateCaseRequest(Guid CaseTypeId, Guid CitizenId, string Subject);

/// <summary>Payload to move a case along its lifecycle.</summary>
public sealed record TransitionRequest(CaseAction Action, string? Note);

/// <summary>Compact row for lists and search results.</summary>
public sealed record CaseSummaryDto(
    Guid Id,
    string ProtocolNumber,
    string Subject,
    CaseStatus Status,
    string CaseTypeName,
    string CitizenName,
    DateTimeOffset? DueAt,
    bool IsOverdue,
    DateTimeOffset CreatedAt);

/// <summary>Full case view: header, documents and complete history.</summary>
public sealed record CaseDetailDto(
    Guid Id,
    string ProtocolNumber,
    string Subject,
    CaseStatus Status,
    string CaseTypeName,
    string CitizenName,
    string CitizenFiscalCode,
    int SlaDays,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? DueAt,
    DateTimeOffset? DecidedAt,
    bool IsOverdue,
    string? AssignedToSubjectId,
    IReadOnlyList<CaseAction> AllowedActions,
    IReadOnlyList<DocumentDto> Documents,
    IReadOnlyList<TransitionDto> History);

public sealed record DocumentDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    DateTimeOffset UploadedAt);

public sealed record TransitionDto(
    CaseStatus FromStatus,
    CaseStatus ToStatus,
    CaseAction Action,
    string PerformedBySubjectId,
    DateTimeOffset PerformedAt,
    string? Note);

/// <summary>One bucket of the "cases grouped by status" aggregate.</summary>
public sealed record StatusCountDto(CaseStatus Status, int Count);

/// <summary>A single historical version of a case, reconstructed from the temporal table.</summary>
public sealed record CaseHistoryEntryDto(
    CaseStatus Status,
    string? AssignedToSubjectId,
    DateTime ValidFrom,
    DateTime ValidTo);
