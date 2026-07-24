namespace Casework.Application.Citizens;

public sealed record CitizenSummaryDto(Guid Id, string FullName, string Email, string FiscalCodeMasked);
