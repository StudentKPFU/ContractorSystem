using Contracts.Messaging;
using IncidentService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IncidentService.Api;

/// <summary>
/// Точка входа сервиса Incident.
/// </summary>
/// <remarks>
/// Класс не статический: <c>WebApplicationFactory&lt;Program&gt;</c> в интеграционных тестах
/// требует тип, который можно использовать как аргумент обобщения.
/// </remarks>
public sealed class Program
{
    /// <summary>Запускает сервис.</summary>
    /// <param name="args">Аргументы командной строки.</param>
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var connectionString = builder.Configuration.GetConnectionString("IncidentDb")
            ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:IncidentDb.");

        builder.Services.AddDbContext<IncidentDbContext>(options => options.UseNpgsql(connectionString));
        builder.Services.AddOutbox<IncidentDbContext>(builder.Configuration);

        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();

        var app = builder.Build();

        // Миграции на старте — только там, где это явно включено (Development).
        if (builder.Configuration.GetValue<bool>("Database:AutoMigrate"))
        {
            using var scope = app.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<IncidentDbContext>().Database.Migrate();
        }

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.MapHealthChecks("/health");
        app.Run();
    }
}
