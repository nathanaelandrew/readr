using Microsoft.AspNetCore.Components;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using static Supabase.Gotrue.Constants;

namespace Readr.Services.Auth;

public sealed record AuthResult(bool Ok, string? Error = null, bool NeedsEmailConfirmation = false);

/// <summary>Sign up, sign in and sign out with email + password.</summary>
public sealed class AuthService
{
    private readonly Supabase.Client _client;
    private readonly NavigationManager _nav;

    public AuthService(Supabase.Client client, NavigationManager nav)
    {
        _client = client;
        _nav = nav;
        _client.Auth.AddStateChangedListener((_, state) =>
        {
            if (state is AuthState.SignedIn or AuthState.SignedOut or AuthState.UserUpdated)
                Changed?.Invoke();
        });
    }

    /// <summary>Raised when the user signs in or out (including when a session expires).</summary>
    public event Action? Changed;

    public User? User => _client.Auth.CurrentUser;
    // The client refreshes the token in the background; if that fails it signs out and raises Changed.
    public bool IsSignedIn => User is not null;
    public string? Email => User?.Email;
    public Guid? UserId => Guid.TryParse(User?.Id, out var id) ? id : null;

    public async Task<AuthResult> SignInAsync(string email, string password)
    {
        try
        {
            var session = await _client.Auth.SignIn(email.Trim(), password);
            return session?.User is null ? new(false, "We couldn't sign you in. Try again.") : new(true);
        }
        catch (Exception ex) { return new(false, Friendly(ex)); }
    }

    public async Task<AuthResult> SignUpAsync(string email, string password)
    {
        try
        {
            var signedUp = await _client.Auth.SignUpAsync(SignUpType.Email, email.Trim(), password, new SignUpOptions
            {
                // where the confirmation e-mail link sends people back to
                RedirectTo = _nav.BaseUri + "login?confirmed=1"
            });

            // If "Confirm email" is on in Supabase, there is no session until they click the link.
            return signedUp.Session?.AccessToken is null
                ? new(true, NeedsEmailConfirmation: true)
                : new(true);
        }
        catch (Exception ex) { return new(false, Friendly(ex)); }
    }

    public async Task SignOutAsync()
    {
        try { await _client.Auth.SignOut(); }
        catch { /* offline: the local session is cleared anyway */ }
        _nav.NavigateTo("login", replace: true);
    }

    private static string Friendly(Exception ex)
    {
        var msg = (ex as GotrueException)?.Message ?? ex.Message;
        bool Has(string s) => msg.Contains(s, StringComparison.OrdinalIgnoreCase);

        if (ex is HttpRequestException || Has("Failed to fetch") || Has("NetworkError"))
            return "Can't reach the server. Check your internet connection.";
        if (Has("Invalid login credentials")) return "That email and password don't match.";
        if (Has("Email not confirmed"))       return "Confirm your email first. Check your inbox for the link.";
        if (Has("already registered") || Has("already been registered"))
                                              return "An account with this email already exists. Sign in instead.";
        if (Has("Password should be") || Has("weak_password"))
                                              return "Use a stronger password (at least 6 characters).";
        if (Has("valid email") || Has("invalid format")) return "Enter a valid email address.";
        if (Has("rate limit") || Has("too many")) return "Too many attempts. Wait a minute and try again.";
        return "Something went wrong. Please try again.";
    }
}