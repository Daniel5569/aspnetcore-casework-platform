using Casework.Domain.Cases;

namespace Casework.Application.Cases;

/// <summary>
/// Bound from the query string on <c>GET /api/v1/cases</c>. Sorting is whitelisted by an
/// enum (never string concatenation into SQL), so the sort column can only ever be one of
/// a fixed, safe set.
/// </summary>
public sealed record CaseSearchQuery
{
    private const int MaxPageSize = 100;

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public CaseStatus? Status { get; init; }

    /// <summary>Free-text match against protocol number, subject and citizen name.</summary>
    public string? Search { get; init; }

    public CaseSortField Sort { get; init; } = CaseSortField.CreatedAtDesc;

    /// <summary>Only cases past their SLA deadline and not yet decided.</summary>
    public bool OverdueOnly { get; init; }

    public int NormalisedPage => Page < 1 ? 1 : Page;
    public int NormalisedPageSize => Math.Clamp(PageSize, 1, MaxPageSize);
    public int Skip => (NormalisedPage - 1) * NormalisedPageSize;
}

public enum CaseSortField
{
    CreatedAtDesc = 0,
    CreatedAtAsc = 1,
    DueAtAsc = 2,
    ProtocolNumber = 3,
    Status = 4
}
