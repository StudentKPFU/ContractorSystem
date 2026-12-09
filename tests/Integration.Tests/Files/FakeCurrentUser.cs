using FileStorageService.Application.Abstractions;

namespace Integration.Tests.Files;

/// <summary>
/// Текущий пользователь для тестов File Storage без Keycloak.
/// </summary>
internal sealed class FakeCurrentUser(Guid userId) : ICurrentUser
{
    /// <inheritdoc />
    public Guid UserId { get; set; } = userId;

    /// <inheritdoc />
    public Guid? OrganizationId { get; set; }

    /// <inheritdoc />
    public IReadOnlyCollection<string> Roles { get; set; } = [];
}
