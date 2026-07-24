using Casework.Domain.Common;

namespace Casework.Domain.Cases;

/// <summary>
/// Configuration for a kind of case (e.g. "Residence certificate"): how many working
/// days the ente commits to (SLA) and which documents are mandatory.
/// </summary>
public sealed class CaseType : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public int SlaDays { get; private set; }
    public bool RequiresAttachment { get; private set; }

    private CaseType() { } // EF

    public CaseType(Guid tenantId, string code, string name, int slaDays, bool requiresAttachment)
    {
        TenantId = tenantId;
        Code = code.ToUpperInvariant();
        Name = name;
        SlaDays = slaDays;
        RequiresAttachment = requiresAttachment;
    }
}
