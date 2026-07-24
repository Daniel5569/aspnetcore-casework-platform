using Casework.Domain.Common;
using Casework.Domain.ValueObjects;
using FluentAssertions;

namespace Casework.UnitTests.Domain;

public sealed class CodiceFiscaleTests
{
    // A codice fiscale with a genuinely valid control character (derived from the algorithm).
    private static readonly string ValidCf = TestFiscalCodes.Valid;

    [Fact]
    public void Create_accepts_a_valid_codice_fiscale()
    {
        var cf = CodiceFiscale.Create(ValidCf);
        cf.Value.Should().Be(ValidCf);
    }

    [Fact]
    public void Create_normalises_case_and_whitespace()
    {
        var cf = CodiceFiscale.Create($"  {ValidCf.ToLowerInvariant()}  ");
        cf.Value.Should().Be(ValidCf);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("TOO-SHORT")]
    [InlineData("RSSMRA85M01H501")]        // 15 chars, missing control
    [InlineData("1SSMRA85M01H501Z")]       // digit where a letter is required
    public void TryCreate_rejects_malformed_input(string? raw)
    {
        CodiceFiscale.TryCreate(raw, out _, out var error).Should().BeFalse();
        error.Should().NotBeEmpty();
    }

    [Fact]
    public void TryCreate_rejects_a_wrong_control_character()
    {
        // Flip the valid control character to the next letter — checksum must fail.
        var tampered = ValidCf[..15] + (ValidCf[15] == 'Z' ? 'A' : 'Z');
        CodiceFiscale.TryCreate(tampered, out _, out var error).Should().BeFalse();
        error.Should().Contain("control");
    }

    [Fact]
    public void Create_throws_domain_validation_exception_on_bad_input()
    {
        var act = () => CodiceFiscale.Create("not-a-cf");
        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Masked_hides_all_but_the_last_four_characters()
    {
        var masked = CodiceFiscale.Create(ValidCf).Masked();
        masked.Should().Be(new string('*', 12) + ValidCf[12..]);
        masked.Should().EndWith(ValidCf[12..]);
        masked[..12].Should().Be("************");
    }

    [Fact]
    public void Equality_is_by_value()
    {
        CodiceFiscale.Create(ValidCf).Should().Be(CodiceFiscale.Create(ValidCf.ToLowerInvariant()));
    }
}
