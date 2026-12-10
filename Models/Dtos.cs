using System.Text.Json.Serialization;

namespace nutri.Models;

// JSON shapes returned by the nutri REST API (see nutri-web/src/lib/domain/dto.ts
// and nutri-web/src/lib/services/*). Property names are camelCased on the wire.

public sealed class NutrientValue
{
    public double? Value { get; set; }
    public string Unit { get; set; } = "";
    public string Status { get; set; } = "unknown";
    public string? Source { get; set; }
    public string? Note { get; set; }
}

public sealed class NutrientTotal
{
    public double? Value { get; set; }
    public string Unit { get; set; } = "";
    public bool Complete { get; set; }
    public int EntryCount { get; set; }
    public int KnownCount { get; set; }
    public int UnknownCount { get; set; }
    public int EstimatedCount { get; set; }
    public int VerifiedCount { get; set; }
}

public sealed class Serving
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public double Quantity { get; set; } = 1;
    public string Unit { get; set; } = "serving";
    public double? Grams { get; set; }
    public double? Ml { get; set; }
}

public sealed class NutrientBasis
{
    public string Type { get; set; } = "mass";
    public double? Grams { get; set; }
    public double? Ml { get; set; }
    public string? ServingId { get; set; }
}

public sealed class EntryPortion
{
    public double Quantity { get; set; }
    public string Unit { get; set; } = "g";
    public string? ServingId { get; set; }
    public string Description { get; set; } = "";
}

public sealed class EntryFood
{
    public string Name { get; set; } = "";
    public string? Brand { get; set; }
    public string? Location { get; set; }
    public string Provider { get; set; } = "custom";
    public NutrientBasis Basis { get; set; } = new();
    public List<Serving> Servings { get; set; } = [];
    public Dictionary<string, NutrientValue> BasisNutrients { get; set; } = [];
}

public sealed class DataQuality
{
    public string Status { get; set; } = "unknown";
    public double CoreCompleteness { get; set; }
}

public sealed class Entry
{
    public string Id { get; set; } = "";
    public string Date { get; set; } = "";
    public string Meal { get; set; } = "snack";
    public string? FoodId { get; set; }
    public EntryFood Food { get; set; } = new();
    public EntryPortion Portion { get; set; } = new();
    public double? Grams { get; set; }
    public double? Ml { get; set; }
    public double Factor { get; set; }
    public Dictionary<string, NutrientValue> Nutrients { get; set; } = [];
    public string PortionAccuracy { get; set; } = "measured";
    public string? Notes { get; set; }
    public string Channel { get; set; } = "web";
    public string LoggedAt { get; set; } = "";
    public bool Deleted { get; set; }
    public DataQuality? Quality { get; set; }
}

public sealed class MealSummary
{
    public string Meal { get; set; } = "";
    public List<Entry> Entries { get; set; } = [];
    public Dictionary<string, NutrientTotal> Totals { get; set; } = [];
}

public sealed class NutrientGoal
{
    public double Value { get; set; }
    public string Kind { get; set; } = "target";
}

public sealed class GoalProgress
{
    public string Nutrient { get; set; } = "";
    public double Goal { get; set; }
    public string Kind { get; set; } = "target";
    public double? Value { get; set; }
    public double? Ratio { get; set; }
    public bool Complete { get; set; }
    public string Status { get; set; } = "no_data";
}

public sealed class MacroEnergy
{
    public double? Protein { get; set; }
    public double? Carbohydrate { get; set; }
    public double? Fat { get; set; }
    public double? Alcohol { get; set; }
    public double Total { get; set; }
    public bool Complete { get; set; }
}

public sealed class DailyNutrition
{
    public string Date { get; set; } = "";
    public int EntryCount { get; set; }
    public Dictionary<string, NutrientTotal> Totals { get; set; } = [];
    public MacroEnergy MacroEnergy { get; set; } = new();
    public List<MealSummary> Meals { get; set; } = [];
    public Dictionary<string, NutrientGoal> Goals { get; set; } = [];
    public List<GoalProgress> Progress { get; set; } = [];
    public List<string> IncompleteCore { get; set; } = [];
    public List<string> EstimatedCore { get; set; } = [];
}

public sealed class TrendDayNutrient
{
    public double? Value { get; set; }
    public bool Complete { get; set; }
    public int KnownCount { get; set; }
    public int UnknownCount { get; set; }
    public int EstimatedCount { get; set; }
}

public sealed class TrendDay
{
    public string Date { get; set; } = "";
    public int EntryCount { get; set; }
    public Dictionary<string, TrendDayNutrient> Nutrients { get; set; } = [];
}

public sealed class PeriodAverageValue
{
    public double? Value { get; set; }
    public bool Complete { get; set; }
}

public sealed class PeriodAverage
{
    public string Period { get; set; } = "";
    public int LoggedDays { get; set; }
    public Dictionary<string, PeriodAverageValue> Averages { get; set; } = [];
}

public sealed class TrendsResult
{
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
    public List<string> Nutrients { get; set; } = [];
    public List<TrendDay> Days { get; set; } = [];
    public List<PeriodAverage> Weekly { get; set; } = [];
    public List<PeriodAverage> Monthly { get; set; } = [];
}

public sealed class TopFood
{
    public string Name { get; set; } = "";
    public string? Brand { get; set; }
    public string? FoodId { get; set; }
    public int Count { get; set; }
    public double? Energy { get; set; }
    public string LastDate { get; set; } = "";
}

public sealed class SummaryAverage
{
    public double? Value { get; set; }
    public string Unit { get; set; } = "";
    public bool Complete { get; set; }
    public int IncompleteDays { get; set; }
}

public sealed class Adherence
{
    public string Nutrient { get; set; } = "";
    public string Kind { get; set; } = "";
    public int Met { get; set; }
    public int Missed { get; set; }
    public int Incomplete { get; set; }
    public int EvaluatedDays { get; set; }
}

public sealed class MacroSplit
{
    public double? Protein { get; set; }
    public double? Carbohydrate { get; set; }
    public double? Fat { get; set; }
    public double? Alcohol { get; set; }
    public double Total { get; set; }
}

public sealed class NutritionSummary
{
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
    public int DayCount { get; set; }
    public int LoggedDays { get; set; }
    public int EntryCount { get; set; }
    public Dictionary<string, SummaryAverage> Averages { get; set; } = [];
    public List<Adherence> Adherence { get; set; } = [];
    public MacroSplit MacroSplit { get; set; } = new();
    public List<TopFood> TopFoods { get; set; } = [];
}

public sealed class Overview
{
    public string Date { get; set; } = "";
    public string Today { get; set; } = "";
    public DailyNutrition Daily { get; set; } = new();
    public List<TrendDay> Week { get; set; } = [];
    public List<TopFood> FrequentFoods { get; set; } = [];
}

public sealed class NutrientPreview
{
    public string Per { get; set; } = "";
    public double? Energy { get; set; }
    public double? Protein { get; set; }
    public double? Carbohydrate { get; set; }
    public double? Fat { get; set; }
}

public sealed class FoodSearchItem
{
    public string Ref { get; set; } = "";
    public string? FoodId { get; set; }
    public bool InLibrary { get; set; }
    public string Name { get; set; } = "";
    public string? Brand { get; set; }
    public string? Location { get; set; }
    public string? Barcode { get; set; }
    public string Provider { get; set; } = "custom";
    public string? DataType { get; set; }
    public bool Verified { get; set; }
    public bool Favorite { get; set; }
    public int UseCount { get; set; }
    public NutrientBasis Basis { get; set; } = new();
    public List<Serving> Servings { get; set; } = [];
    public string? DefaultServingId { get; set; }
    public Dictionary<string, NutrientValue> Nutrients { get; set; } = [];
    public NutrientPreview Preview { get; set; } = new();
    public DataQuality? Quality { get; set; }
    public string Match { get; set; } = "partial";
    public bool Partial { get; set; }
}

public sealed class SearchProviderStatus
{
    public string Id { get; set; } = "";
    public bool Queried { get; set; }
    public string? Error { get; set; }
}

public sealed class FoodSearchResponse
{
    public string Query { get; set; } = "";
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<FoodSearchItem> Results { get; set; } = [];
    public bool HasMore { get; set; }
    public int TotalExternalHits { get; set; }
    public List<SearchProviderStatus> Providers { get; set; } = [];
}

public sealed class GoalsDto
{
    public Dictionary<string, NutrientGoal> Goals { get; set; } = [];
    public string? EffectiveFrom { get; set; }
    public bool IsDefault { get; set; }
}

public sealed class UnitPrefs
{
    public string Weight { get; set; } = "g";
    public string Volume { get; set; } = "ml";
}

public sealed class UserSettings
{
    public string Timezone { get; set; } = "UTC";
    public UnitPrefs Units { get; set; } = new();
    public string Theme { get; set; } = "system";
}

public sealed class UserInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
}

public sealed class MeResponse
{
    public UserInfo User { get; set; } = new();
    public UserSettings Settings { get; set; } = new();
    public string Today { get; set; } = "";
    public List<string> Scopes { get; set; } = [];
}

public sealed class SignInResponse
{
    public string Token { get; set; } = "";
    public string TokenId { get; set; } = "";
    public string? ExpiresAt { get; set; }
    public UserInfo User { get; set; } = new();
}

public sealed class ApiErrorDetail
{
    public string Code { get; set; } = "error";
    public string Message { get; set; } = "";
}

public sealed class ApiErrorBody
{
    public ApiErrorDetail? Error { get; set; }
}

public sealed class EntryResult
{
    public Entry Entry { get; set; } = new();
    public bool Replayed { get; set; }
}

// ---- Requests --------------------------------------------------------------

public sealed class SignInRequest
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string DeviceName { get; set; } = "";
}

public sealed class LogFoodRequest
{
    public string Food { get; set; } = "";
    public double Quantity { get; set; }
    public string Unit { get; set; } = "g";
    public string? ServingId { get; set; }
    public string? Date { get; set; }
    public string Meal { get; set; } = "snack";
    public string? PortionAccuracy { get; set; }
    public string? IdempotencyKey { get; set; }
}

public sealed class QuickAddRequest
{
    public bool QuickAdd { get; set; } = true;
    public string Name { get; set; } = "";
    public string? Date { get; set; }
    public string Meal { get; set; } = "snack";
    public Dictionary<string, double?> Nutrients { get; set; } = [];
    public string DataQuality { get; set; } = "estimated";
    public string? IdempotencyKey { get; set; }
}

public sealed class UpdateEntryRequest
{
    public double? Quantity { get; set; }
    public string? Unit { get; set; }
    public string? ServingId { get; set; }
    public string? Meal { get; set; }
    public string? Date { get; set; }
    public string? Name { get; set; }
    public string? Notes { get; set; }
}

public sealed class DuplicateRequest
{
    public string? Date { get; set; }
    public string? Meal { get; set; }
}

public sealed class GoalsUpdateRequest
{
    public Dictionary<string, NutrientGoal?> Goals { get; set; } = [];
}

public sealed class SettingsPatch
{
    public UnitPrefs? Units { get; set; }
    public string? Timezone { get; set; }
}

public sealed class OkResponse
{
    public bool Ok { get; set; }
}

/// <summary>Trim- and AOT-safe System.Text.Json metadata for every API shape.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    PropertyNameCaseInsensitive = true,
    NumberHandling = JsonNumberHandling.AllowReadingFromString)]
[JsonSerializable(typeof(Overview))]
[JsonSerializable(typeof(DailyNutrition))]
[JsonSerializable(typeof(TrendsResult))]
[JsonSerializable(typeof(NutritionSummary))]
[JsonSerializable(typeof(FoodSearchResponse))]
[JsonSerializable(typeof(FoodSearchItem))]
[JsonSerializable(typeof(GoalsDto))]
[JsonSerializable(typeof(UserSettings))]
[JsonSerializable(typeof(MeResponse))]
[JsonSerializable(typeof(SignInResponse))]
[JsonSerializable(typeof(ApiErrorBody))]
[JsonSerializable(typeof(EntryResult))]
[JsonSerializable(typeof(Entry))]
[JsonSerializable(typeof(SignInRequest))]
[JsonSerializable(typeof(LogFoodRequest))]
[JsonSerializable(typeof(QuickAddRequest))]
[JsonSerializable(typeof(UpdateEntryRequest))]
[JsonSerializable(typeof(DuplicateRequest))]
[JsonSerializable(typeof(GoalsUpdateRequest))]
[JsonSerializable(typeof(SettingsPatch))]
[JsonSerializable(typeof(OkResponse))]
[JsonSerializable(typeof(LocalSettings))]
internal sealed partial class NutriJson : JsonSerializerContext;

/// <summary>Device-local preferences (not synced to the server).</summary>
public sealed class LocalSettings
{
    public string ServerUrl { get; set; } = "https://nutri.run";
    public string? Email { get; set; }
    public string? UserName { get; set; }
    public string Theme { get; set; } = "system";
    public string Backdrop { get; set; } = "mica";
}
