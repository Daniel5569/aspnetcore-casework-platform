using Casework.Domain.Cases;

namespace Casework.Admin;

/// <summary>
/// Presentation-only helpers that turn enum names into readable labels
/// ("UnderReview" → "Under review"). The raw enum name is still used for CSS
/// classes, so styling stays keyed off a stable identifier.
/// </summary>
public static class Display
{
    public static string Label(this CaseStatus status) => status switch
    {
        CaseStatus.UnderReview => "Under review",
        CaseStatus.InfoRequested => "Info requested",
        _ => status.ToString()
    };

    public static string Label(this CaseAction action) => action switch
    {
        CaseAction.BeginReview => "Begin review",
        CaseAction.RequestInfo => "Request info",
        CaseAction.ProvideInfo => "Provide info",
        _ => action.ToString()
    };
}
