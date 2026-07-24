using Casework.Domain.Common;

namespace Casework.Domain.Documents;

/// <summary>
/// Metadata for a file attached to a case. The binary itself lives on disk/blob;
/// here we keep the SHA-256 hash so tampering is detectable and duplicates are cheap
/// to spot.
/// </summary>
public sealed class Document : Entity, ITenantOwned
{
    public Guid TenantId { get; private set; }
    public Guid CaseFileId { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }

    /// <summary>Lowercase hex SHA-256 of the stored bytes.</summary>
    public string Sha256 { get; private set; } = string.Empty;

    /// <summary>Opaque pointer into the blob/file store.</summary>
    public string StorageKey { get; private set; } = string.Empty;

    public DateTimeOffset UploadedAt { get; private set; }
    public string UploadedBySubjectId { get; private set; } = string.Empty;

    private Document() { } // EF

    public Document(
        Guid tenantId,
        Guid caseFileId,
        string fileName,
        string contentType,
        long sizeBytes,
        string sha256,
        string storageKey,
        DateTimeOffset uploadedAt,
        string uploadedBySubjectId)
    {
        TenantId = tenantId;
        CaseFileId = caseFileId;
        FileName = fileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Sha256 = sha256;
        StorageKey = storageKey;
        UploadedAt = uploadedAt;
        UploadedBySubjectId = uploadedBySubjectId;
    }
}
