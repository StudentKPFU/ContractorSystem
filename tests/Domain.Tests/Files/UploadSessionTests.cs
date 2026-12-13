using FileStorageService.Domain.Attachments;
using FileStorageService.Domain.Uploads;
using Xunit;

namespace Domain.Tests.Files;

/// <summary>
/// Инварианты сессии загрузки: разрешение живёт ограниченное время и подтверждается один раз.
/// </summary>
public sealed class UploadSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 21, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    [Fact]
    public void Create_SetsIssuedStatusAndExpiry()
    {
        var session = CreateSession();

        Assert.Equal(UploadSessionStatus.Issued, session.Status);
        Assert.Equal(Now, session.IssuedAt);
        Assert.Equal(Now + Lifetime, session.ExpiresAt);
        Assert.Null(session.CompletedAt);
        Assert.Equal(AttachmentKind.ReportPhoto, session.IntendedKind);
        Assert.Equal("image/jpeg", session.DeclaredContentType);
        Assert.Equal(1024, session.DeclaredSizeBytes);
    }

    [Fact]
    public void Create_WithNonPositiveLifetime_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateSession(lifetime: TimeSpan.Zero));
    }

    [Fact]
    public void Create_WithNonPositiveSize_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateSession(sizeBytes: 0));
    }

    [Fact]
    public void IsActive_AfterExpiry_ReturnsFalse()
    {
        var session = CreateSession();

        Assert.True(session.IsActive(Now));
        Assert.False(session.IsActive(Now + Lifetime));
    }

    [Fact]
    public void MarkUploaded_SetsUploadedStatusAndCompletedAt()
    {
        var session = CreateSession();
        var uploadedAt = Now.AddMinutes(1);

        session.MarkUploaded(uploadedAt);

        Assert.Equal(UploadSessionStatus.Uploaded, session.Status);
        Assert.Equal(uploadedAt, session.CompletedAt);
    }

    [Fact]
    public void MarkUploaded_AfterExpiry_Throws()
    {
        var session = CreateSession();

        Assert.Throws<InvalidOperationException>(() => session.MarkUploaded(Now + Lifetime));
    }

    [Fact]
    public void MarkUploaded_Twice_Throws()
    {
        var session = CreateSession();
        session.MarkUploaded(Now.AddMinutes(1));

        Assert.Throws<InvalidOperationException>(() => session.MarkUploaded(Now.AddMinutes(2)));
    }

    [Fact]
    public void MarkExpired_AfterExpiry_SetsExpiredStatus()
    {
        var session = CreateSession();

        session.MarkExpired(Now + Lifetime);

        Assert.Equal(UploadSessionStatus.Expired, session.Status);
    }

    [Fact]
    public void MarkExpired_BeforeExpiry_Throws()
    {
        var session = CreateSession();

        Assert.Throws<InvalidOperationException>(() => session.MarkExpired(Now.AddMinutes(1)));
    }

    private static UploadSession CreateSession(
        long sizeBytes = 1024,
        TimeSpan? lifetime = null)
        => UploadSession.Create(
            id: Guid.CreateVersion7(),
            ownerId: Guid.CreateVersion7(),
            ownerTenantId: null,
            intendedKind: AttachmentKind.ReportPhoto,
            declaredContentType: "image/jpeg",
            declaredSizeBytes: sizeBytes,
            objectKey: $"uploads/{Guid.CreateVersion7()}.jpg",
            issuedAt: Now,
            lifetime: lifetime ?? Lifetime);
}
