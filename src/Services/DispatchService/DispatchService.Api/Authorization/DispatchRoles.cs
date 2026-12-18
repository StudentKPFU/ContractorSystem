namespace DispatchService.Api.Authorization;

/// <summary>Роли, которыми оперирует Dispatch API.</summary>
public static class DispatchRoles
{
    /// <summary>Диспетчер организации.</summary>
    public const string Dispatcher = "Dispatcher";

    /// <summary>Исполнитель работ.</summary>
    public const string Worker = "Worker";

    /// <summary>Штатный бригадир.</summary>
    public const string Foreman = "Foreman";

    /// <summary>Администрация города.</summary>
    public const string CityAdmin = "CityAdmin";
}
