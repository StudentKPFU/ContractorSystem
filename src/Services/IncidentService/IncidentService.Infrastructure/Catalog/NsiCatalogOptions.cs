namespace IncidentService.Infrastructure.Catalog;

/// <summary>Настройки синхронизации категорий с NSI.</summary>
public sealed class NsiCatalogOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Nsi";

    /// <summary>Адрес gRPC-сервиса NSI (доверенная внутренняя сеть).</summary>
    public string GrpcAddress { get; set; } = "http://localhost:5236";

    /// <summary>Период сверки версии справочника категорий.</summary>
    public TimeSpan SyncInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Синхронизировать категории при старте и по таймеру.</summary>
    public bool Enabled { get; set; } = true;
}
