using ApiGateway.Configuration;
using ApiGateway.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.AddGateway();
builder.Services
    .AddOptions<ManualTestOptions>()
    .Bind(builder.Configuration.GetSection(ManualTestOptions.SectionName));
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();

// Корень приложения пока не занят клиентом. Без сессии сразу начинается вход в Keycloak,
// с сессией отдаётся, кто вошёл, чтобы после возврата не упираться в 404.
// Когда появится WASM-клиент, этот обработчик заменится отдачей статики.
app.MapGet("/", (HttpContext context) =>
{
    if (context.User.Identity?.IsAuthenticated != true)
    {
        return Challenge(context);
    }

    return Results.Ok(new
    {
        user = context.User.Identity.Name,
        roles = context.User.FindAll(Roles.ClaimType).Select(claim => claim.Value).ToArray(),
    });
}).AllowAnonymous();

// Выход завершает и локальную сессию, и сессию в Keycloak: без второго шага
// Keycloak сразу авторизует пользователя снова по своей cookie.
app.MapGet("/logout", async context =>
{
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    await context.SignOutAsync(OpenIdConnectDefaults.AuthenticationScheme);
}).AllowAnonymous();

if (app.Environment.IsDevelopment()
    && app.Services.GetRequiredService<IOptions<ManualTestOptions>>().Value.Enabled)
{
    app.MapManualAuth();
}

app.MapReverseProxy();

// Всё, что не обслуживается явно, тоже за периметром входа: без сессии любой путь,
// включая ещё не заведённый в YARP api-префикс, уводит в Keycloak и возвращает обратно,
// с сессией — честный 404.
app.MapFallback((HttpContext context) =>
    context.User.Identity?.IsAuthenticated == true ? Results.NotFound() : Challenge(context))
    .AllowAnonymous();

app.Run();

// Единая точка начала входа для «страничных» адресов: уводим в Keycloak и после него
// возвращаем ровно на запрошенный адрес. Так все пути ведут себя одинаково — один шаг.
static IResult Challenge(HttpContext context)
{
    var returnUrl = context.Request.PathBase + context.Request.Path + context.Request.QueryString;

    return Results.Challenge(
        new AuthenticationProperties { RedirectUri = returnUrl.ToString() },
        [OpenIdConnectDefaults.AuthenticationScheme]);
}
