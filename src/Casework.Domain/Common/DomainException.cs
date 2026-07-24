using Casework.Domain.Cases;

namespace Casework.Domain.Common;

/// <summary>
/// Base class for every rule violation raised by the domain. The API layer maps
/// these to RFC 9457 ProblemDetails responses — a domain rule never surfaces as a
/// raw 500.
/// </summary>
public abstract class DomainException(string message) : Exception(message);

/// <summary>A value object or entity was created with data that breaks an invariant.</summary>
public sealed class DomainValidationException(string message) : DomainException(message);

/// <summary>
/// A case was asked to perform a transition that the state machine forbids from its
/// current status (e.g. approving a Draft). Maps to HTTP 422.
/// </summary>
public sealed class IllegalCaseTransitionException(CaseStatus from, CaseAction action)
    : DomainException($"Action '{action}' is not allowed from status '{from}'.")
{
    public CaseStatus From { get; } = from;
    public CaseAction Action { get; } = action;
}
