using System.Globalization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Readr;
using Readr.Services;
using Readr.Services.Auth;
using Readr.Services.Data;
using Readr.Services.Reading;
using Readr.Services.Storage;
using Supabase;

// Keeps number formatting (SVG coordinates, percentages) consistent on every device.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

// ---- Supabase (values come from wwwroot/appsettings.json) ----
var supabaseUrl = builder.Configuration["Supabase:Url"];
var supabaseKey = builder.Configuration["Supabase:Key"];
if (string.IsNullOrWhiteSpace(supabaseUrl) || supabaseUrl.Contains("YOUR-PROJECT") ||
    string.IsNullOrWhiteSpace(supabaseKey) || supabaseKey.Contains("YOUR_"))
{
    throw new InvalidOperationException(
        "Add your Supabase Project URL and publishable key to wwwroot/appsettings.json (see README.md).");
}

builder.Services.AddSingleton<BrowserSessionHandler>();
builder.Services.AddSingleton(sp => new Supabase.Client(supabaseUrl, supabaseKey, new SupabaseOptions
{
    AutoRefreshToken = true,
    AutoConnectRealtime = false,     // not used
    SessionHandler = sp.GetRequiredService<BrowserSessionHandler>()
}));

builder.Services.AddSingleton<AuthService>();
builder.Services.AddSingleton<BookRepository>();
builder.Services.AddSingleton<ReaderInterop>();
builder.Services.AddSingleton<BookFileService>();
builder.Services.AddSingleton<LibraryService>();
builder.Services.AddSingleton<UiState>();

var host = builder.Build();

// Restore the saved sign-in (refreshing it if needed) before the first page renders.
try
{
    await host.Services.GetRequiredService<Supabase.Client>().InitializeAsync();
}
catch (Exception ex)
{
    // Offline, or the saved session is no longer valid: start signed out.
    Console.Error.WriteLine($"Supabase: {ex.Message}");
}

await host.RunAsync();