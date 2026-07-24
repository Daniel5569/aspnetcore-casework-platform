using Casework.Domain.Common;

namespace Casework.Domain.Cases;

/// <summary>
/// The single source of truth for the case lifecycle:
///
///   Draft → Submitted → UnderReview → (InfoRequested ⇄ UnderReview) → Approved | Rejected → Archived
///
/// Every legal transition lives in one <c>switch</c> expression. Anything not listed
/// is illegal by construction and throws <see cref="IllegalCaseTransitionException"/>,
/// so no caller can invent a transition the business never approved.
/// </summary>
public static class CaseWorkflow
{
    /// <summary>Returns the status reached by applying <paramref name="action"/>, or throws if illegal.</summary>
    public static CaseStatus Next(CaseStatus current, CaseAction action) =>
        (current, action) switch
        {
            (CaseStatus.Draft,         CaseAction.Submit)      => CaseStatus.Submitted,
            (CaseStatus.Submitted,     CaseAction.BeginReview) => CaseStatus.UnderReview,
            (CaseStatus.UnderReview,   CaseAction.RequestInfo) => CaseStatus.InfoRequested,
            (CaseStatus.InfoRequested, CaseAction.ProvideInfo) => CaseStatus.UnderReview,
            (CaseStatus.UnderReview,   CaseAction.Approve)     => CaseStatus.Approved,
            (CaseStatus.UnderReview,   CaseAction.Reject)      => CaseStatus.Rejected,
            (CaseStatus.Approved,      CaseAction.Archive)     => CaseStatus.Archived,
            (CaseStatus.Rejected,      CaseAction.Archive)     => CaseStatus.Archived,
            _ => throw new IllegalCaseTransitionException(current, action)
        };

    /// <summary>Non-throwing probe used by the UI to render only the buttons that make sense.</summary>
    public static bool CanApply(CaseStatus current, CaseAction action) =>
        (current, action) switch
        {
            (CaseStatus.Draft,         CaseAction.Submit)      => true,
            (CaseStatus.Submitted,     CaseAction.BeginReview) => true,
            (CaseStatus.UnderReview,   CaseAction.RequestInfo) => true,
            (CaseStatus.InfoRequested, CaseAction.ProvideInfo) => true,
            (CaseStatus.UnderReview,   CaseAction.Approve)     => true,
            (CaseStatus.UnderReview,   CaseAction.Reject)      => true,
            (CaseStatus.Approved,      CaseAction.Archive)     => true,
            (CaseStatus.Rejected,      CaseAction.Archive)     => true,
            _ => false
        };

    /// <summary>The actions an operator may currently take on a case in <paramref name="current"/>.</summary>
    public static IReadOnlyList<CaseAction> AllowedActions(CaseStatus current) =>
        [.. Enum.GetValues<CaseAction>().Where(a => CanApply(current, a))];

    /// <summary>A terminal status accepts no further transitions.</summary>
    public static bool IsTerminal(CaseStatus status) => status is CaseStatus.Archived;
}
