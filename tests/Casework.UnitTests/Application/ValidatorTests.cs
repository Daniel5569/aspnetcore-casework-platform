using Casework.Application.Cases;
using Casework.Domain.Cases;
using FluentValidation.TestHelper;

namespace Casework.UnitTests.Application;

public sealed class ValidatorTests
{
    private readonly CreateCaseRequestValidator _createCase = new();
    private readonly TransitionRequestValidator _transition = new();
    private readonly CreateCitizenRequestValidator _createCitizen = new();

    [Fact]
    public void CreateCase_requires_subject()
    {
        var result = _createCase.TestValidate(new CreateCaseRequest(Guid.NewGuid(), Guid.NewGuid(), ""));
        result.ShouldHaveValidationErrorFor(x => x.Subject);
    }

    [Fact]
    public void CreateCase_rejects_empty_ids()
    {
        var result = _createCase.TestValidate(new CreateCaseRequest(Guid.Empty, Guid.Empty, "Valid subject"));
        result.ShouldHaveValidationErrorFor(x => x.CaseTypeId);
        result.ShouldHaveValidationErrorFor(x => x.CitizenId);
    }

    [Fact]
    public void CreateCase_accepts_a_valid_request()
    {
        var result = _createCase.TestValidate(new CreateCaseRequest(Guid.NewGuid(), Guid.NewGuid(), "Residence certificate"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Transition_rejects_an_overly_long_note()
    {
        var result = _transition.TestValidate(new TransitionRequest(CaseAction.Approve, new string('x', 1001)));
        result.ShouldHaveValidationErrorFor(x => x.Note);
    }

    [Fact]
    public void Transition_accepts_a_valid_request()
    {
        var result = _transition.TestValidate(new TransitionRequest(CaseAction.Approve, "looks good"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void CreateCitizen_rejects_invalid_fiscal_code_and_email()
    {
        var result = _createCitizen.TestValidate(new CreateCitizenRequest("bad-cf", "Mario Rossi", "not-an-email", null));
        result.ShouldHaveValidationErrorFor(x => x.FiscalCode);
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void CreateCitizen_accepts_a_valid_request()
    {
        var result = _createCitizen.TestValidate(
            new CreateCitizenRequest(TestFiscalCodes.Valid, "Mario Rossi", "mario.rossi@example.com", "+39 06 1234567"));
        result.ShouldNotHaveAnyValidationErrors();
    }
}
