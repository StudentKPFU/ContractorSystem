using Contracts.Messaging;
using DispatchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DispatchService.Api;

/// <summary>
/// Точка входа сервиса Dispatch.
/// </summary>
public static class Program
{
    /// <summary>Запускает сервис.</summary>
    /// <param name="args">Аргументы командной строки.</param>
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var connectionString = builder.Configuration.GetConnectionString("DispatchDb")
            ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:DispatchDb.");

        builder.Services.AddDbContext<DispatchDbContext>(options => options.UseNpgsql(connectionString));
        builder.Services.AddOutbox<DispatchDbContext>(builder.Configuration);

        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.MapHealthChecks("/health");
        app.Run();
    }
}
