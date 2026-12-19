using System.Text.Json.Serialization;

namespace ContractorSystem.Web.Services;

/// <summary>
/// Текущий пользователь из <c>/api/auth/me</c>.
/// </summary>
public sealed record CurrentUserInfo
{
    /// <summary>Логин пользователя.</summary>
    [JsonPropertyName("username")]
    public string UserName { get; init; } = string.Empty;

    /// <summary>Роли пользователя.</summary>
    [JsonPropertyName("roles")]
    public IReadOnlyList<string> Roles { get; init; } = [];

    /// <summary>Идентификатор сотрудника из LDAP; у жителя отсутствует.</summary>
    [JsonPropertyName("employeeId")]
    public Guid? EmployeeId { get; init; }

    /// <summary>Организация сотрудника; у жителя отсутствует.</summary>
    [JsonPropertyName("organizationId")]
    public Guid? OrganizationId { get; init; }

    /// <summary>Идентификатор жителя; у сотрудника отсутствует.</summary>
    [JsonPropertyName("residentId")]
    public Guid? ResidentId { get; init; }
}
