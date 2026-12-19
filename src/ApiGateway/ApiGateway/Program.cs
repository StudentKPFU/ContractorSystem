using ApiGateway.Configuration;
using ApiGateway.Infrastructure;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.AddGateway();
builder.Services
    .AddOptions<ManualTestOptions>()
    .Bind(builder.Configuration.GetSection(ManualTestOptions.SectionName));
builder.Services.AddHealthChecks();

var app = builder.Build();

// Статика клиентского приложения (Blazor WASM) отдаётся без аутентификации: иначе после
// возврата из Keycloak браузер не сможет загрузить ассеты. Доступ к данным закрыт на /api/**.
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();

if (app.Environment.IsDevelopment()
    && app.Services.GetRequiredService<IOptions<ManualTestOptions>>().Value.Enabled)
{
    app.MapManualAuth();
}

app.MapControllers();
app.MapReverseProxy();

// Остальные пути — оболочка клиентского приложения: маршрутизацией занимается SPA.
app.MapFallbackToFile("index.html");

app.Run();
