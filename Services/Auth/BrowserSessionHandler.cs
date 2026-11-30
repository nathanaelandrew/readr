using Microsoft.JSInterop;
using System.Text.Json;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;

namespace Readr.Services.Auth;

/// <summary>
/// Keeps the Supabase sign-in session in the browser's localStorage,
/// so you stay signed in after a refresh or when you come back tomorrow.
/// Blazor WebAssembly runs in the browser, so these JS calls can be synchronous.
/// </summary>
public sealed class BrowserSessionHandler(IJSRuntime js) : IGotrueSessionPersistence<Session>
{
    private const string Key = "readr.session";
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private IJSInProcessRuntime Js => (IJSInProcessRuntime)js;

    public void SaveSession(Session session)
    {
        try { Js.InvokeVoid("localStorage.setItem", Key, JsonSerializer.Serialize(session, Json)); }
        catch { /* storage full or blocked (private mode): stay signed in for this tab only */ }
    }

    public void DestroySession()
    {
        try { Js.InvokeVoid("localStorage.removeItem", Key); } catch { }
    }

    public Session? LoadSession()
    {
        try
        {
            var json = Js.Invoke<string?>("localStorage.getItem", Key);
            return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<Session>(json, Json);
        }
        catch
        {
            return null;
        }
    }
}