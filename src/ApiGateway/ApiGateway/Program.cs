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

// Статика клиента не версионируется в URL (css/js/vendor/index.html): без запрета
// эвристического кэширования браузер (Safari) может держать старые стили и скрипты после
// обновления клиента. no-cache заставляет перепроверять файл по ETag/Last-Modified.
app.Use(async (context, next) =>
{
    if (!context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.Headers.CacheControl = "no-cache";
    }

    await next();
});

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
