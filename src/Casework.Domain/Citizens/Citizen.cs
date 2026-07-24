using Casework.Domain.Common;
using Casework.Domain.ValueObjects;

namespace Casework.Domain.Citizens;

/// <summary>A person who files cases with an ente.</summary>
public sealed class Citizen : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }
    public CodiceFiscale FiscalCode { get; private set; } = null!;
    public string FullName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string? Phone { get; private set; }

    private Citizen() { } // EF

    public Citizen(Guid tenantId, CodiceFiscale fiscalCode, string fullName, string email, string? phone = null)
    {
        TenantId = tenantId;
        FiscalCode = fiscalCode;
        FullName = fullName;
        Email = email;
        Phone = phone;
    }
}
