namespace Casework.Domain.Cases;

/// <summary>Lifecycle status of a case file (pratica).</summary>
public enum CaseStatus
{
    Draft = 0,
    Submitted = 1,
    UnderReview = 2,
    InfoRequested = 3,
    Approved = 4,
    Rejected = 5,
    Archived = 6
}

/// <summary>The verbs that drive a case from one status to the next.</summary>
public enum CaseAction
{
    Submit = 0,
    BeginReview = 1,
    RequestInfo = 2,
    ProvideInfo = 3,
    Approve = 4,
    Reject = 5,
    Archive = 6
}
