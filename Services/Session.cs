using System.Text.Json;
using nutri.Models;
using Windows.Security.Credentials;

namespace nutri.Services;

/// <summary>
/// App-wide state: local preferences (JSON in %LOCALAPPDATA%\nutri), the device
/// token (Windows Credential Locker), and the API client for the signed-in server.
/// </summary>
public static class Session
{
    private const string VaultResource = "nutri";
    private static readonly string SettingsDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "nutri");
    private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.json");

    /// <summary>
    /// The nutri server this app talks to. Set NUTRI_SERVER (e.g. http://localhost:3000)
    /// to point a development build at a local server.
    /// </summary>
    public static Uri Server { get; } = ResolveServer();

    private static Uri ResolveServer()
    {
        var env = Environment.GetEnvironmentVariable("NUTRI_SERVER");
        return Uri.TryCreate(env?.Trim(), UriKind.Absolute, out var u) &&
               (u.Scheme == Uri.UriSchemeHttps || (u.Scheme == Uri.UriSchemeHttp && u.IsLoopback))
            ? u
            : new Uri("https://nutri.run/");
    }

    public static LocalSettings Local { get; private set; } = LoadLocal();
    public static NutriApi? Api { get; private set; }
    public static MeResponse? Me { get; set; }

    /// <summary>Raised after sign-in or sign-out so the window can swap pages.</summary>
    public static event EventHandler? Changed;

    private static LocalSettings LoadLocal()
    {
        try
        {
            if (File.Exists(SettingsPath))
                return JsonSerializer.Deserialize(File.ReadAllText(SettingsPath), NutriJson.Default.LocalSettings) ?? new();
        }
        catch (Exception) { /* corrupt or unreadable: start fresh */ }
        return new LocalSettings();
    }

    public static void SaveLocal()
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(Local, NutriJson.Default.LocalSettings));
        }
        catch (Exception) { /* preferences are best-effort */ }
    }

    private static string VaultUser(string server, string email) => $"{server.TrimEnd('/')}|{email}";

    /// <summary>Restore the saved session, if any. Returns true when a token was found.</summary>
    public static bool TryRestore()
    {
        if (Local.Email is null || !Uri.TryCreate(Local.ServerUrl, UriKind.Absolute, out var uri)) return false;
        // A token saved for a different server (e.g. a dev build) doesn't apply here.
        if (WithSlash(uri).AbsoluteUri != Server.AbsoluteUri) return false;
        try
        {
            var cred = new PasswordVault().Retrieve(VaultResource, VaultUser(Local.ServerUrl, Local.Email));
            cred.RetrievePassword();
            UseApi(new NutriApi(WithSlash(uri), cred.Password));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static Uri WithSlash(Uri uri) => uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");

    public static async Task SignInAsync(Uri server, string email, string password)
    {
        var api = new NutriApi(WithSlash(server));
        try
        {
            var res = await api.SignInAsync(email, password);
            api.SetToken(res.Token);
            Me = await api.MeAsync();

            var serverText = server.GetLeftPart(UriPartial.Authority);
            new PasswordVault().Add(new PasswordCredential(VaultResource, VaultUser(serverText, res.User.Email), res.Token));
            Local.ServerUrl = serverText;
            Local.Email = res.User.Email;
            Local.UserName = res.User.Name;
            SaveLocal();
            UseApi(api);
        }
        catch
        {
            api.Dispose();
            throw;
        }
        Changed?.Invoke(null, EventArgs.Empty);
    }

    public static async Task SignOutAsync(bool revoke = true)
    {
        var api = Api;
        if (api is not null && revoke)
        {
            try { await api.SignOutAsync(); } catch (Exception) { /* token may already be revoked */ }
        }
        ForgetToken();
        Api = null;
        Me = null;
        api?.Dispose();
        Changed?.Invoke(null, EventArgs.Empty);
    }

    private static void ForgetToken()
    {
        if (Local.Email is null) return;
        try
        {
            var vault = new PasswordVault();
            vault.Remove(vault.Retrieve(VaultResource, VaultUser(Local.ServerUrl, Local.Email)));
        }
        catch (Exception) { /* nothing stored */ }
    }

    private static void UseApi(NutriApi api)
    {
        if (Api is not null) Api.Unauthorized -= OnUnauthorized;
        Api = api;
        api.Unauthorized += OnUnauthorized;
    }

    private static void OnUnauthorized(object? sender, EventArgs e) =>
        App.MainDispatcher?.TryEnqueue(async () => await SignOutAsync(revoke: false));
}
