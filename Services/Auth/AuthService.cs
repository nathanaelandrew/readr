using Microsoft.AspNetCore.Components;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using static Supabase.Gotrue.Constants;

namespace Readr.Services.Auth;

public sealed record AuthResult(bool Ok, string? Error = null, bool NeedsEmailConfirmation = false);

/// <summary>Sign up, sign in, password reset, profile changes and account deletion.</summary>
public sealed class AuthService
{
    private readonly Supabase.Client _client;
    private readonly NavigationManager _nav;
    private readonly BrowserSessionHandler _sessions;

    public AuthService(Supabase.Client client, NavigationManager nav, BrowserSessionHandler sessions)
    {
        _client = client;
        _nav = nav;
        _sessions = sessions;
        _client.Auth.AddStateChangedListener((_, state) =>
        {
            if (state is AuthState.SignedIn or AuthState.SignedOut or AuthState.UserUpdated)
                Changed?.Invoke();
        });
    }

    /// <summary>Raised when the user signs in or out (including when a session expires) or their profile changes.</summary>
    public event Action? Changed;

    public User? User => _client.Auth.CurrentUser;
    // The client refreshes the token in the background; if that fails it signs out and raises Changed.
    public bool IsSignedIn => User is not null;
    public string? Email => User?.Email;
    public Guid? UserId => Guid.TryParse(User?.Id, out var id) ? id : null;
    public DateTime? MemberSince => User?.CreatedAt;

    /// <summary>The name they chose on the Account page, or the part of their email before the @.</summary>
    public string DisplayName
    {
        get
        {
            if (User?.UserMetadata.TryGetValue("display_name", out var value) == true)
            {
                var name = value?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(name)) return name;
            }
            return Email?.Split('@')[0] ?? "Reader";
        }
    }

    public string Initial => DisplayName.Length > 0 ? DisplayName[..1].ToUpperInvariant() : "?";

    // =====================================================================
    // Sign in / sign up / sign out
    // =====================================================================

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

    /// <param name="everywhere">Also sign out on every other phone and computer.</param>
    public async Task SignOutAsync(bool everywhere = false)
    {
        try { await _client.Auth.SignOut(everywhere ? SignOutScope.Global : SignOutScope.Local); }
        catch { ForgetLocalSession(); }   // offline or token already gone: still sign out here
        _nav.NavigateTo("login", replace: true);
    }

    /// <summary>Clears the saved session in this browser without asking the server.</summary>
    private void ForgetLocalSession()
    {
        _sessions.DestroySession();
        _client.Auth.LoadSession();       // nothing saved any more, so this signs out and raises Changed
    }

    // =====================================================================
    // Forgot password
    // =====================================================================

    /// <summary>Emails a link that opens /reset-password. Supabase answers "ok" even for unknown emails.</summary>
    public async Task<AuthResult> SendPasswordResetAsync(string email)
    {
        try
        {
            await _client.Auth.ResetPasswordForEmail(new ResetPasswordForEmailOptions(email.Trim())
            {
                RedirectTo = _nav.BaseUri + "reset-password"
            });
            return new(true);
        }
        catch (Exception ex) { return new(false, Friendly(ex)); }
    }

    /// <summary>Signs in with the tokens that the reset email put in the address bar.</summary>
    public async Task<AuthResult> OpenRecoveryLinkAsync(Uri uri)
    {
        try
        {
            var session = await _client.Auth.GetSessionFromUrl(uri);
            return session?.User is null ? new(false, "This link didn't work. Ask for a new one.") : new(true);
        }
        catch (Exception ex) { return new(false, Friendly(ex)); }
    }

    // =====================================================================
    // Account settings
    // =====================================================================

    public async Task<AuthResult> UpdatePasswordAsync(string newPassword)
    {
        try
        {
            await _client.Auth.Update(new UserAttributes { Password = newPassword });
            return new(true);
        }
        catch (Exception ex) { return new(false, Friendly(ex)); }
    }

    public async Task<AuthResult> UpdateDisplayNameAsync(string name)
    {
        try
        {
            await _client.Auth.Update(new UserAttributes
            {
                Data = new Dictionary<string, object> { ["display_name"] = name.Trim() }
            });
            return new(true);
        }
        catch (Exception ex) { return new(false, Friendly(ex)); }
    }

    /// <summary>
    /// Deletes the account for good (books, notes and streak go with it in the database).
    /// Remove the user's files first: storage files can't be deleted from SQL.
    /// </summary>
    public async Task<AuthResult> DeleteAccountAsync()
    {
        try
        {
            await _client.Rpc("delete_my_account", new Dictionary<string, object>());
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return new(false, ex is HttpRequestException
                ? "Can't reach the server. Check your internet connection."
                : "We couldn't delete your account. Try again in a moment.");
        }

        ForgetLocalSession();             // the account is gone, so there is nothing to sign out of
        _nav.NavigateTo("login?deleted=1", replace: true);
        return new(true);
    }

    // =====================================================================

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
        if (Has("different from the old") || Has("same_password"))
                                              return "Pick a password you haven't used here before.";
        if (Has("Password should be") || Has("weak_password"))
                                              return "Use a stronger password (at least 6 characters).";
        if (Has("expired") || (Has("invalid") && Has("link")) || Has("No access_token"))
                                              return "This link has expired or was already used. Ask for a new one.";
        if (Has("valid email") || Has("invalid format")) return "Enter a valid email address.";
        if (Has("rate limit") || Has("too many") || Has("security purposes"))
                                              return "Too many attempts. Wait a minute and try again.";
        if (Has("Not Logged in"))             return "Your session ended. Sign in again.";
        return "Something went wrong. Please try again.";
    }
}