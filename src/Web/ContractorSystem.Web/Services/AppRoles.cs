namespace ContractorSystem.Web.Services;

/// <summary>
/// Имена ролей Keycloak, по которым строится интерфейс.
/// </summary>
public static class AppRoles
{
    /// <summary>Житель: создаёт обращения и подтверждает устранение.</summary>
    public const string Resident = "Resident";

    /// <summary>Диспетчер организации.</summary>
    public const string Dispatcher = "Dispatcher";

    /// <summary>Исполнитель.</summary>
    public const string Worker = "Worker";

    /// <summary>Штатный бригадир.</summary>
    public const string Foreman = "Foreman";

    /// <summary>Администрация города.</summary>
    public const string CityAdmin = "CityAdmin";
}
