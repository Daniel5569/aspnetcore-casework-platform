using Casework.Domain.ValueObjects;

namespace Casework.UnitTests;

/// <summary>
/// Provides a codice fiscale whose control character is genuinely valid according to the
/// official Agenzia delle Entrate algorithm implemented by <see cref="CodiceFiscale"/>.
/// We derive it (rather than hardcode a placeholder like "RSSMRA85M01H501Z", which is a
/// common example that does NOT pass the checksum) so tests exercise real, valid input.
/// </summary>
public static class TestFiscalCodes
{
    public const string Prefix = "RSSMRA85M01H501";

    public static readonly string Valid = Derive();

    private static string Derive()
    {
        for (var c = 'A'; c <= 'Z'; c++)
        {
            if (CodiceFiscale.TryCreate(Prefix + c, out _, out _))
            {
                return Prefix + c;
            }
        }

        throw new InvalidOperationException("No valid control character found for the test prefix.");
    }
}
