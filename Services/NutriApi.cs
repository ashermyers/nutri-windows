using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using nutri.Models;

namespace nutri.Services;

public sealed class NutriApiException(HttpStatusCode status, string code, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
    public string Code { get; } = code;
}

/// <summary>
/// Typed client for the nutri REST API. Authenticates with a device token
/// (<c>Authorization: Bearer ntk_…</c>) issued by <c>POST /api/desktop/session</c>.
/// </summary>
public sealed class NutriApi : IDisposable
{
    private readonly HttpClient _http;
    private string? _token;

    /// <summary>Raised when the server rejects the stored token (revoked or expired).</summary>
    public event EventHandler? Unauthorized;

    public Uri BaseUri { get; }

    public NutriApi(Uri baseUri, string? token = null)
    {
        BaseUri = baseUri;
        _token = token;
        _http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, UseCookies = false })
        {
            BaseAddress = baseUri,
            Timeout = TimeSpan.FromSeconds(30),
        };
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("nutri-windows", "1.0"));
        if (IanaTimeZone() is { } tz) _http.DefaultRequestHeaders.Add("X-Timezone", tz);
    }

    public bool HasToken => !string.IsNullOrEmpty(_token);

    public void SetToken(string? token) => _token = token;

    private static string? IanaTimeZone()
    {
        var local = TimeZoneInfo.Local;
        if (local.HasIanaId) return local.Id;
        return TimeZoneInfo.TryConvertWindowsIdToIanaId(local.Id, out var iana) ? iana : null;
    }

    private async Task<TRes> SendAsync<TRes>(
        HttpMethod method,
        string path,
        JsonTypeInfo<TRes> resInfo,
        HttpContent? content = null,
        CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(method, path.TrimStart('/')) { Content = content };
        if (_token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);

        HttpResponseMessage res;
        try
        {
            res = await _http.SendAsync(req, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new NutriApiException(0, "network", $"Can't reach {BaseUri.Host}. {ex.Message}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new NutriApiException(HttpStatusCode.RequestTimeout, "timeout", "The server took too long to respond.");
        }

        using (res)
        {
            var body = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                ApiErrorDetail? err = null;
                try { err = JsonSerializer.Deserialize(body, NutriJson.Default.ApiErrorBody)?.Error; } catch (JsonException) { }
                if (res.StatusCode == HttpStatusCode.Unauthorized && _token is not null) Unauthorized?.Invoke(this, EventArgs.Empty);
                throw new NutriApiException(res.StatusCode, err?.Code ?? "error",
                    err?.Message is { Length: > 0 } m ? m : $"Request failed ({(int)res.StatusCode} {res.ReasonPhrase}).");
            }
            try
            {
                return JsonSerializer.Deserialize(body, resInfo)
                    ?? throw new NutriApiException(res.StatusCode, "bad_response", "The server returned an empty response.");
            }
            catch (JsonException)
            {
                throw new NutriApiException(res.StatusCode, "bad_response",
                    "The server's response wasn't understood. Is this a nutri server?");
            }
        }
    }

    private static StringContent Json<T>(T value, JsonTypeInfo<T> info) =>
        new(JsonSerializer.Serialize(value, info), Encoding.UTF8, "application/json");

    private static string Q(params (string Key, string? Value)[] pairs)
    {
        var parts = pairs.Where(p => !string.IsNullOrEmpty(p.Value))
            .Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}");
        var s = string.Join("&", parts);
        return s.Length > 0 ? "?" + s : "";
    }

    // ---- Desktop session -------------------------------------------------

    public Task<SignInResponse> SignInAsync(string email, string password, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/desktop/session", NutriJson.Default.SignInResponse,
            Json(new SignInRequest { Email = email, Password = password, DeviceName = Environment.MachineName },
                NutriJson.Default.SignInRequest), ct);

    public Task<OkResponse> SignOutAsync(CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, "api/desktop/session", NutriJson.Default.OkResponse, null, ct);

    public Task<MeResponse> MeAsync(CancellationToken ct = default) =>
        SendAsync(HttpMethod.Get, "api/desktop/me", NutriJson.Default.MeResponse, null, ct);

    public Task<Overview> OverviewAsync(string? date, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Get, "api/desktop/overview" + Q(("date", date)), NutriJson.Default.Overview, null, ct);

    private static bool IsBarcode(string q) => q.Length is >= 6 and <= 14 && q.All(char.IsAsciiDigit);

    // ---- Foods -----------------------------------------------------------

    public Task<FoodSearchResponse> SearchFoodsAsync(string query, IEnumerable<string> sources, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Get,
            "api/foods/search" + (IsBarcode(query) ? Q(("barcode", query)) + "&" : Q(("q", query)) + "&") + Q(("pageSize", "25"), ("sources", string.Join(",", sources))).TrimStart('?'),
            NutriJson.Default.FoodSearchResponse, null, ct);

    public Task<FoodSearchItem> FoodDetailsAsync(string foodRef, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Get, "api/foods/" + Uri.EscapeDataString(foodRef), NutriJson.Default.FoodSearchItem, null, ct);

    // ---- Entries ---------------------------------------------------------

    public Task<EntryResult> LogFoodAsync(LogFoodRequest body, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/entries", NutriJson.Default.EntryResult, Json(body, NutriJson.Default.LogFoodRequest), ct);

    public Task<EntryResult> QuickAddAsync(QuickAddRequest body, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/entries", NutriJson.Default.EntryResult, Json(body, NutriJson.Default.QuickAddRequest), ct);

    public Task<Entry> UpdateEntryAsync(string id, UpdateEntryRequest body, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Patch, "api/entries/" + id, NutriJson.Default.Entry, Json(body, NutriJson.Default.UpdateEntryRequest), ct);

    public Task<Entry> DeleteEntryAsync(string id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, "api/entries/" + id, NutriJson.Default.Entry, null, ct);

    public Task<Entry> RestoreEntryAsync(string id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, $"api/entries/{id}/restore", NutriJson.Default.Entry, null, ct);

    public Task<Entry> DuplicateEntryAsync(string id, string? date, string? meal, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, $"api/entries/{id}/duplicate", NutriJson.Default.Entry,
            Json(new DuplicateRequest { Date = date, Meal = meal }, NutriJson.Default.DuplicateRequest), ct);

    // ---- Nutrition, goals, settings ----------------------------------------

    public Task<TrendsResult> TrendsAsync(string start, string end, string nutrients, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Get, "api/nutrition/trends" + Q(("start", start), ("end", end), ("nutrients", nutrients)),
            NutriJson.Default.TrendsResult, null, ct);

    public Task<NutritionSummary> SummaryAsync(string start, string end, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Get, "api/nutrition/summary" + Q(("start", start), ("end", end)),
            NutriJson.Default.NutritionSummary, null, ct);

    public Task<GoalsDto> GoalsAsync(CancellationToken ct = default) =>
        SendAsync(HttpMethod.Get, "api/goals", NutriJson.Default.GoalsDto, null, ct);

    public Task<GoalsDto> UpdateGoalsAsync(GoalsUpdateRequest body, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, "api/goals", NutriJson.Default.GoalsDto, Json(body, NutriJson.Default.GoalsUpdateRequest), ct);

    public Task<UserSettings> UpdateSettingsAsync(SettingsPatch body, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Patch, "api/settings", NutriJson.Default.UserSettings, Json(body, NutriJson.Default.SettingsPatch), ct);

    public void Dispose() => _http.Dispose();
}
