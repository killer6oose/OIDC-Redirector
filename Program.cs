using Microsoft.AspNetCore.Authentication.Cookies;
using Redirector.Models;
using Redirector.Services;

var builder = WebApplication.CreateBuilder(args);

// Add Razor Pages for a tiny admin UI
builder.Services.AddRazorPages();

// App registry pulls initial configs from appsettings and supports runtime edits in-memory
builder.Services.AddSingleton<AppRegistry>();

// Simple in-memory stores; swap to Redis or SQL in prod
builder.Services.AddSingleton<StateStore>();
builder.Services.AddSingleton<TicketStore>();
builder.Services.AddSingleton<JwksStore>();
builder.Services.AddSingleton<TokenValidator>();

// Options
builder.Services.Configure<RedirectorOptions>(builder.Configuration.GetSection("Redirector"));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

// Admin UI
app.MapRazorPages();

// Controllers (API)
app.MapControllers();

app.Run();


// Lightweight options class (kept here for brevity)
public sealed class RedirectorOptions
{
    public string PublicBaseUrl { get; set; } = "";
    public int StateTtlSeconds { get; set; } = 300;
    public int TicketTtlSeconds { get; set; } = 120;
    public bool NonceRequired { get; set; } = true;
}
