using FileStorageService.Application.Abstractions;
using FileStorageService.Domain.Attachments;

namespace FileStorageService.Application.Attachments;

/// <summary>
/// Правило доступа к вложениям на просмотр.
/// </summary>
/// <remarks>
/// Владелец видит свои файлы, сотрудники — вложения по работе. Привязка к конкретному наряду
/// пока не реализована (STUB-28), поэтому сотруднику разрешены все доступные вложения.
/// </remarks>
public static class AttachmentAccessPolicy
{
    private static readonly string[] StaffRoles =
    [
        "Dispatcher",
        "Worker",
        "Foreman",
        "CityAdmin",
    ];

    /// <summary>Может ли пользователь просматривать вложение.</summary>
    /// <param name="attachment">Вложение.</param>
    /// <param name="user">Текущий пользователь.</param>
    /// <returns><c>true</c>, если пользователь владелец или сотрудник.</returns>
    public static bool CanView(Attachment attachment, ICurrentUser user)
        => attachment.OwnerId == user.UserId || IsStaff(user);

    /// <summary>Является ли пользователь сотрудником подрядной организации или мэрии.</summary>
    /// <param name="user">Текущий пользователь.</param>
    /// <returns><c>true</c>, если у пользователя есть staff-роль.</returns>
    public static bool IsStaff(ICurrentUser user)
        => user.Roles.Any(role => StaffRoles.Contains(role, StringComparer.OrdinalIgnoreCase));
}
