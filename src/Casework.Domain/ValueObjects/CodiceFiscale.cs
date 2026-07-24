using System.Text.RegularExpressions;
using Casework.Domain.Common;

namespace Casework.Domain.ValueObjects;

/// <summary>
/// The Italian tax code (codice fiscale). A value object: immutable, self-validating,
/// and equal by value. Construction is impossible unless the format <b>and</b> the
/// control character are both valid, so an invalid CF can never reach the database.
/// </summary>
public sealed partial record CodiceFiscale
{
    public string Value { get; }

    private CodiceFiscale(string value) => Value = value;

    /// <summary>Parses and validates, throwing <see cref="DomainValidationException"/> on any error.</summary>
    public static CodiceFiscale Create(string? raw)
    {
        if (!TryCreate(raw, out var cf, out var error))
        {
            throw new DomainValidationException(error);
        }

        return cf;
    }

    /// <summary>Non-throwing parse used by validators to produce friendly messages.</summary>
    public static bool TryCreate(string? raw, out CodiceFiscale result, out string error)
    {
        result = null!;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "Codice fiscale is required.";
            return false;
        }

        var normalised = raw.Trim().ToUpperInvariant();

        if (!FormatRegex().IsMatch(normalised))
        {
            error = "Codice fiscale must be 16 alphanumeric characters in the standard pattern.";
            return false;
        }

        var expected = ComputeControlChar(normalised[..15]);
        if (expected != normalised[15])
        {
            error = "Codice fiscale control character is not valid.";
            return false;
        }

        result = new CodiceFiscale(normalised);
        return true;
    }

    /// <summary>Masks all but the last four characters — safe to write to logs.</summary>
    public string Masked() => string.Concat(new string('*', 12), Value[12..]);

    public override string ToString() => Value;

    // --- Control-character algorithm (Agenzia delle Entrate) -------------------

    private static char ComputeControlChar(string first15)
    {
        var sum = 0;
        for (var i = 0; i < 15; i++)
        {
            var c = first15[i];
            var isOddPosition = (i + 1) % 2 == 1; // positions are 1-based in the spec
            sum += isOddPosition ? OddValue(c) : EvenValue(c);
        }

        return (char)('A' + sum % 26);
    }

    private static int EvenValue(char c) => char.IsDigit(c) ? c - '0' : c - 'A';

    private static int OddValue(char c) => c switch
    {
        '0' or 'A' => 1,  '1' or 'B' => 0,  '2' or 'C' => 5,  '3' or 'D' => 7,
        '4' or 'E' => 9,  '5' or 'F' => 13, '6' or 'G' => 15, '7' or 'H' => 17,
        '8' or 'I' => 19, '9' or 'J' => 21, 'K' => 2,  'L' => 4,  'M' => 18,
        'N' => 20, 'O' => 11, 'P' => 3,  'Q' => 6,  'R' => 8,  'S' => 12,
        'T' => 14, 'U' => 16, 'V' => 10, 'W' => 22, 'X' => 25, 'Y' => 24, 'Z' => 23,
        _ => 0
    };

    [GeneratedRegex("^[A-Z]{6}[0-9]{2}[A-Z][0-9]{2}[A-Z][0-9]{3}[A-Z]$")]
    private static partial Regex FormatRegex();
}
