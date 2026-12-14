using DispatchService.Infrastructure.Persistence;
using DispatchService.Infrastructure.Sla;
using Integration.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Integration.Tests.Sla;

/// <summary>
/// Подбор норматива SLA по категории, городу и приоритету категории.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class SlaRuleResolverTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly Guid _waterRuleId = Guid.CreateVersion7();
    private DispatchDbContext _dbContext = default!;
    private SlaRuleResolver _resolver = default!;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        var connectionString = await PostgresDatabase.CreateAsync(
            postgres.ConnectionString,
            $"dispatch_sla_{Guid.CreateVersion7():N}",
            CancellationToken.None);

        _dbContext = new DispatchDbContext(
            new DbContextOptionsBuilder<DispatchDbContext>()
                .UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite())
                .Options);
        await _dbContext.Database.MigrateAsync();

        await SeedCategoryAsync("WATER", "Normal", isActive: true);
        await SeedCategoryAsync("HEAT", "Normal", isActive: true);
        await SeedCategoryAsync("ELECTRICITY", "Normal", isActive: true);
        await SeedCategoryAsync("INACTIVE", "Normal", isActive: false);

        await SeedRuleAsync(_waterRuleId, "WATER", "PERM", "Normal", 60, 480, isActive: true);
        await SeedRuleAsync(Guid.CreateVersion7(), "HEAT", "PERM", "Normal", 30, 240, isActive: false);
        await SeedRuleAsync(Guid.CreateVersion7(), "ELECTRICITY", "PERM", "Normal", 30, 240, isActive: true);
        await SeedRuleAsync(Guid.CreateVersion7(), "ELECTRICITY", "PERM", "Normal", 15, 120, isActive: true);
        await SeedRuleAsync(Guid.CreateVersion7(), "INACTIVE", "PERM", "Normal", 30, 240, isActive: true);

        _resolver = new SlaRuleResolver(_dbContext);
    }

    /// <inheritdoc />
    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task Resolve_ReturnsRuleForCategoryCityAndDefaultPriority()
    {
        var result = await _resolver.ResolveAsync("WATER", "PERM", CancellationToken.None);

        Assert.True(result.IsResolved);
        Assert.Equal(_waterRuleId, result.SlaRuleId);
        Assert.Equal("Normal", result.Priority);
        Assert.Equal(60, result.ReactionMinutes);
        Assert.Equal(480, result.ResolutionMinutes);
    }

    [Fact]
    public async Task Resolve_NoActiveRule_ReturnsUnresolved()
    {
        var result = await _resolver.ResolveAsync("HEAT", "PERM", CancellationToken.None);

        Assert.False(result.IsResolved);
        Assert.Contains("Нет активного норматива", result.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Resolve_SeveralActiveRules_ReturnsUnresolved()
    {
        var result = await _resolver.ResolveAsync("ELECTRICITY", "PERM", CancellationToken.None);

        Assert.False(result.IsResolved);
        Assert.Contains("несколько", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Resolve_OtherCity_ReturnsUnresolved()
    {
        var result = await _resolver.ResolveAsync("WATER", "MSK", CancellationToken.None);

        Assert.False(result.IsResolved);
        Assert.Contains("Нет активного норматива", result.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Resolve_InactiveCategory_ReturnsUnresolved()
    {
        var result = await _resolver.ResolveAsync("INACTIVE", "PERM", CancellationToken.None);

        Assert.False(result.IsResolved);
        Assert.Contains("неактивна", result.Reason, StringComparison.Ordinal);
    }

    private async Task SeedCategoryAsync(string code, string priority, bool isActive)
    {
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into category_projection (code, name, parent_code, default_priority, duplicate_window_hours, duplicate_radius_meters, is_active) values ({code}, {code}, null, {priority}, 24, 150, {isActive})");
    }

    private async Task SeedRuleAsync(
        Guid id,
        string categoryCode,
        string cityCode,
        string priority,
        int reactionMinutes,
        int resolutionMinutes,
        bool isActive)
    {
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"insert into sla_rule_projection (id, category_code, city_code, priority, reaction_minutes, resolution_minutes, is_active) values ({id}, {categoryCode}, {cityCode}, {priority}, {reactionMinutes}, {resolutionMinutes}, {isActive})");
    }
}
