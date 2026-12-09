using FileStorageService.Domain.Attachments;
using Xunit;

namespace Domain.Tests.Files;

/// <summary>
/// Инварианты вложения: подтверждённое вложение создаётся только с проверенными метаданными.
/// </summary>
public sealed class AttachmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 21, 0, 0, TimeSpan.Zero);
    private static readonly string Checksum = new('a', 64);

    [Fact]
    public void CreateAvailable_SetsAvailableStatusAndFields()
    {
        var id = Guid.CreateVersion7();
        var ownerId = Guid.CreateVersion7();

        var attachment = CreateAttachment(id: id, ownerId: ownerId);

        Assert.Equal(id, attachment.Id);
        Assert.Equal(ownerId, attachment.OwnerId);
        Assert.Equal(AttachmentKind.ReportPhoto, attachment.Kind);
        Assert.Equal("attachments", attachment.Bucket);
        Assert.Equal($"reports/{id}.jpg", attachment.ObjectKey);
        Assert.Equal("image/jpeg", attachment.ContentType);
        Assert.Equal(1024, attachment.SizeBytes);
        Assert.Equal(Checksum, attachment.ChecksumSha256);
        Assert.Equal(AttachmentStatus.Available, attachment.Status);
        Assert.Null(attachment.BoundEntityId);
        Assert.Null(attachment.BoundEntityType);
        Assert.False(attachment.IsConfirmedByClient);
        Assert.Equal(Now, attachment.CreatedAt);
        Assert.Null(attachment.ExpiresAt);
    }

    [Fact]
    public void CreateAvailable_WithoutOwner_Throws()
    {
        Assert.Throws<ArgumentException>(() => CreateAttachment(ownerId: Guid.Empty));
    }

    [Fact]
    public void CreateAvailable_WithoutObjectKey_Throws()
    {
        Assert.Throws<ArgumentException>(() => Attachment.CreateAvailable(
            id: Guid.CreateVersion7(),
            ownerId: Guid.CreateVersion7(),
            ownerTenantId: null,
            kind: AttachmentKind.ReportPhoto,
            bucket: "attachments",
            objectKey: " ",
            contentType: "image/jpeg",
            sizeBytes: 1024,
            checksumSha256: Checksum,
            createdAt: Now));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    public void CreateAvailable_WithInvalidChecksum_Throws(string checksum)
    {
        Assert.Throws<ArgumentException>(() => CreateAttachment(checksum: checksum));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CreateAvailable_WithNonPositiveSize_Throws(long sizeBytes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateAttachment(sizeBytes: sizeBytes));
    }

    [Fact]
    public void CreateAvailable_WithExpiryBeforeCreation_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CreateAttachment(expiresAt: Now.AddMinutes(-1)));
    }

    [Fact]
    public void Reject_SetsRejectedStatus()
    {
        var attachment = CreateAttachment();

        attachment.Reject();

        Assert.Equal(AttachmentStatus.Rejected, attachment.Status);
    }

    [Fact]
    public void MarkDeleted_SetsDeletedStatus()
    {
        var attachment = CreateAttachment();

        attachment.MarkDeleted();

        Assert.Equal(AttachmentStatus.Deleted, attachment.Status);
    }

    [Fact]
    public void MarkDeleted_Twice_Throws()
    {
        var attachment = CreateAttachment();
        attachment.MarkDeleted();

        Assert.Throws<InvalidOperationException>(attachment.MarkDeleted);
    }

    [Fact]
    public void Reject_AfterDelete_Throws()
    {
        var attachment = CreateAttachment();
        attachment.MarkDeleted();

        Assert.Throws<InvalidOperationException>(attachment.Reject);
    }

    private static Attachment CreateAttachment(
        Guid? id = null,
        Guid? ownerId = null,
        string checksum = "",
        long sizeBytes = 1024,
        DateTimeOffset? expiresAt = null)
    {
        var attachmentId = id ?? Guid.CreateVersion7();

        return Attachment.CreateAvailable(
            id: attachmentId,
            ownerId: ownerId ?? Guid.CreateVersion7(),
            ownerTenantId: null,
            kind: AttachmentKind.ReportPhoto,
            bucket: "attachments",
            objectKey: $"reports/{attachmentId}.jpg",
            contentType: "image/jpeg",
            sizeBytes: sizeBytes,
            checksumSha256: string.IsNullOrEmpty(checksum) ? Checksum : checksum,
            createdAt: Now,
            expiresAt: expiresAt);
    }
}
