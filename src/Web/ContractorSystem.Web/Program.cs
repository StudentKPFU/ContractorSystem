using ContractorSystem.Web;
using ContractorSystem.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddMudServices();
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<ApiClient>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<FileUploadService>();
builder.Services.AddScoped<WorkOrderService>();
builder.Services.AddScoped<WorkOrderActionsService>();
builder.Services.AddScoped<ManualReviewService>();
builder.Services.AddScoped<NotificationHubService>();
builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<AuthenticationStateProvider, CookieAuthStateProvider>();
builder.Services.AddScoped<AuthService>();

await builder.Build().RunAsync();
