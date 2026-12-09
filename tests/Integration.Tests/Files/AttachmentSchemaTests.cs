using FileStorageService.Domain.Attachments;
using FileStorageService.Domain.Uploads;
using FileStorageService.Infrastructure.Persistence;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Integration.Tests.Files;

/// <summary>
/// Схема File Storage: миграция применяется, сущности читаются обратно с enum-строками.
/// </summary>
/// <remarks>
/// Тест работает в собственной базе контейнера: миграция создаёт общие таблицы <c>outbox</c>,
/// которые не должны пересекаться с базами других сервисов.
/// </remarks>
[Collection(FileStorageCollection.Name)]
public sealed class AttachmentSchemaTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 21, 0, 0, TimeSpan.Zero);

    private FileStorageDbContext _dbContext = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"filestorage_{Guid.NewGuid():N}",
            CancellationToken.None);

        _dbContext = new FileStorageDbContext(
            new DbContextOptionsBuilder<FileStorageDbContext>()
                .UseNpgsql(connectionString)
                .Options);

        await _dbContext.Database.MigrateAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task Migrate_IsIdempotent()
    {
        await _dbContext.Database.MigrateAsync();
        await _dbContext.Database.MigrateAsync();
    }

    [Fact]
    public async Task Attachment_RoundTripsWithEnumStrings()
    {
        var id = Guid.CreateVersion7();

        var attachment = Attachment.CreateAvailable(
            id: id,
            ownerId: Guid.CreateVersion7(),
            ownerTenantId: null,
            kind: AttachmentKind.ReportPhoto,
            bucket: "attachments",
            objectKey: $"reports/{id}.jpg",
            contentType: "image/jpeg",
            sizeBytes: 2048,
            checksumSha256: new string('b', 64),
            createdAt: Now);

        _dbContext.Attachments.Add(attachment);
        await _dbContext.SaveChangesAsync();
        _dbContext.ChangeTracker.Clear();

        var stored = await _dbContext.Attachments
            .AsNoTracking()
            .SingleAsync(item => item.Id == id);

        Assert.Equal(AttachmentStatus.Available, stored.Status);
        Assert.Equal(AttachmentKind.ReportPhoto, stored.Kind);
        Assert.Equal("attachments", stored.Bucket);
        Assert.Equal($"reports/{id}.jpg", stored.ObjectKey);
        Assert.Equal("image/jpeg", stored.ContentType);
        Assert.Equal(2048, stored.SizeBytes);
        Assert.Equal(new string('b', 64), stored.ChecksumSha256);
        Assert.Equal(Now, stored.CreatedAt);
    }

    [Fact]
    public async Task UploadSession_RoundTripsWithEnumStrings()
    {
        var id = Guid.CreateVersion7();

        var session = UploadSession.Create(
            id: id,
            ownerId: Guid.CreateVersion7(),
            ownerTenantId: null,
            intendedKind: AttachmentKind.ActPhoto,
            declaredContentType: "image/png",
            declaredSizeBytes: 4096,
            objectKey: $"uploads/{id}.png",
            issuedAt: Now,
            lifetime: TimeSpan.FromMinutes(15));

        _dbContext.UploadSessions.Add(session);
        await _dbContext.SaveChangesAsync();
        _dbContext.ChangeTracker.Clear();

        var stored = await _dbContext.UploadSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == id);

        Assert.Equal(UploadSessionStatus.Issued, stored.Status);
        Assert.Equal(AttachmentKind.ActPhoto, stored.IntendedKind);
        Assert.Equal("image/png", stored.DeclaredContentType);
        Assert.Equal(4096, stored.DeclaredSizeBytes);
        Assert.Equal(Now, stored.IssuedAt);
        Assert.Equal(Now.AddMinutes(15), stored.ExpiresAt);
        Assert.Null(stored.CompletedAt);
    }

    [Fact]
    public async Task OutboxTable_IsEmptyAndAvailable()
    {
        Assert.Equal(0, await _dbContext.Outbox.CountAsync());
    }
}
