using Casework.Domain.Cases;

namespace Casework.Application.Cases;

/// <summary>
/// Bound from the query string on <c>GET /api/v1/cases</c>. Every field is nullable so that it is
/// genuinely optional — a non-nullable value type bound with <c>[AsParameters]</c> is treated as
/// required and a missing <c>?sort=</c> would fail the request. Defaults are applied by the
/// <c>…OrDefault</c> members instead.
///
/// Sorting is whitelisted by an enum (never string concatenation into SQL), so the sort column can
/// only ever be one of a fixed, safe set.
/// </summary>
public sealed record CaseSearchQuery
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public int? Page { get; init; }
    public int? PageSize { get; init; }
    public CaseStatus? Status { get; init; }

    /// <summary>Free-text match against protocol number, subject and citizen name.</summary>
    public string? Search { get; init; }

    public CaseSortField? Sort { get; init; }

    /// <summary>Only cases past their SLA deadline and not yet decided.</summary>
    public bool? OverdueOnly { get; init; }

    public int NormalisedPage => Page is > 0 ? Page.Value : 1;
    public int NormalisedPageSize => Math.Clamp(PageSize ?? DefaultPageSize, 1, MaxPageSize);
    public CaseSortField SortOrDefault => Sort ?? CaseSortField.CreatedAtDesc;
    public bool OverdueOnlyOrDefault => OverdueOnly ?? false;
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
