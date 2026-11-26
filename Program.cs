using System.Globalization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Readr;
using Readr.Services;

// Keeps number formatting (SVG coordinates, percentages) consistent on every device.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

// In-memory sample data for the design phase. Swapped for a real backend later.
builder.Services.AddSingleton<LibraryService>();
builder.Services.AddSingleton<UiState>();

await builder.Build().RunAsync();
