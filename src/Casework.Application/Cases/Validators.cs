using Casework.Domain.ValueObjects;
using FluentValidation;

namespace Casework.Application.Cases;

public sealed class CreateCaseRequestValidator : AbstractValidator<CreateCaseRequest>
{
    public CreateCaseRequestValidator()
    {
        RuleFor(x => x.CaseTypeId).NotEmpty();
        RuleFor(x => x.CitizenId).NotEmpty();
        RuleFor(x => x.Subject)
            .NotEmpty()
            .MaximumLength(200);
    }
}

public sealed class TransitionRequestValidator : AbstractValidator<TransitionRequest>
{
    public TransitionRequestValidator()
    {
        RuleFor(x => x.Action).IsInEnum();
        RuleFor(x => x.Note)
            .MaximumLength(1000)
            .When(x => x.Note is not null);
    }
}

public sealed class CaseSearchQueryValidator : AbstractValidator<CaseSearchQuery>
{
    public CaseSearchQueryValidator()
    {
        // Every field is optional; validate only what the caller actually supplied.
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).When(x => x.Page is not null);
        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, CaseSearchQuery.MaxPageSize).When(x => x.PageSize is not null);
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status is not null);
        RuleFor(x => x.Sort).IsInEnum().When(x => x.Sort is not null);
        RuleFor(x => x.Search).MaximumLength(200).When(x => x.Search is not null);
    }
}

/// <summary>
/// Reusable request payload for registering a citizen. The fiscal code is validated by the
/// same value-object algorithm used by the domain, so the API and the model agree.
/// </summary>
public sealed record CreateCitizenRequest(string FiscalCode, string FullName, string Email, string? Phone);

public sealed class CreateCitizenRequestValidator : AbstractValidator<CreateCitizenRequest>
{
    public CreateCitizenRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FiscalCode)
            .NotEmpty()
            .Must(fc => CodiceFiscale.TryCreate(fc, out _, out _))
            .WithMessage("'{PropertyValue}' is not a valid Italian codice fiscale.");
    }
}
