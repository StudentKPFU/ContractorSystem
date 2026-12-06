namespace IncidentService.Domain.Reports;

/// <summary>Состояние обращения.</summary>
public enum ReportStatus
{
    /// <summary>Создано, ждёт валидации.</summary>
    Pending,

    /// <summary>Проверено, инцидент зарегистрирован.</summary>
    Validated,

    /// <summary>Отклонено при валидации.</summary>
    Rejected,
}

/// <summary>Канал поступления обращения.</summary>
public enum ReportChannel
{
    /// <summary>Клиентское приложение жителя.</summary>
    Portal,

    /// <summary>Ввод диспетчером.</summary>
    Admin,

    /// <summary>Телефонный звонок.</summary>
    Hotline,
}
