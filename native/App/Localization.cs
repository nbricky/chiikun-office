using System.Globalization;
using System.Text.Json;

namespace CHiiKUN.Office;

internal static class Loc {
 public const string ZhCn = "zh-CN";
 public const string En = "en";
 public const string CoreErrorPrefix = "core.err.";
 public const string MissingPartPrefixKey = "core.err.missing_part_prefix";
 public const string MissingPartKey = "core.err.missing_part";

 static readonly Dictionary<string, string> ZhTable = LoadEmbedded("CHiiKUN.Office.Resources.strings.zh-CN.json");
 static readonly Dictionary<string, string> EnTable = LoadEmbedded("CHiiKUN.Office.Resources.strings.en.json");
 static readonly Dictionary<string, string> CoreErrorZhToKey = BuildCoreErrorMap(ZhTable);
 static readonly string CoreMissingPartPrefixZh = ZhTable.GetValueOrDefault(MissingPartPrefixKey, "");

 public static string ConfiguredLanguage { get; private set; } = AppSettings.AutoLanguage;
 public static string CurrentLanguage { get; private set; } = DetectSystemLanguage();
 public static bool IsChinese => CurrentLanguage == ZhCn;
 public static string UiFontFamilyName => IsChinese ? "Microsoft YaHei UI, Segoe UI" : "Segoe UI, Microsoft YaHei UI";

 public static event Action? LanguageChanged;

 static Dictionary<string, string> LoadEmbedded(string resourceName) {
  using var stream = typeof(Loc).Assembly.GetManifestResourceStream(resourceName)
   ?? throw new InvalidOperationException("Missing embedded language resource: " + resourceName);
  var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
   ?? throw new InvalidDataException("Invalid language resource JSON: " + resourceName);
  return new Dictionary<string, string>(raw, StringComparer.Ordinal);
 }

 static Dictionary<string, string> BuildCoreErrorMap(Dictionary<string, string> zh) {
  var map = new Dictionary<string, string>(StringComparer.Ordinal);
  foreach (var kv in zh) {
   if (!kv.Key.StartsWith(CoreErrorPrefix, StringComparison.Ordinal)) continue;
   if (kv.Key == MissingPartPrefixKey || kv.Key == MissingPartKey) continue;
   map.TryAdd(kv.Value, kv.Key);
  }
  return map;
 }

 public static string DetectSystemLanguage(CultureInfo? culture = null) {
  var c = culture ?? CultureInfo.CurrentUICulture;
  if (c.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
   || c.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase)) {
   return ZhCn;
  }
  return En;
 }

 public static string ResolveLanguage(string? setting, CultureInfo? systemCulture = null) {
  string normalized = AppSettings.NormalizeSetting(setting);
  if (normalized == ZhCn) return ZhCn;
  if (normalized == En) return En;
  return DetectSystemLanguage(systemCulture);
 }

 public static void Initialize(string? configuredSetting, CultureInfo? systemCulture = null) {
  ConfiguredLanguage = AppSettings.NormalizeSetting(configuredSetting);
  CurrentLanguage = ResolveLanguage(ConfiguredLanguage, systemCulture);
 }

 public static void SetLanguage(string configuredSetting, CultureInfo? systemCulture = null) {
  ConfiguredLanguage = AppSettings.NormalizeSetting(configuredSetting);
  CurrentLanguage = ResolveLanguage(ConfiguredLanguage, systemCulture);
  LanguageChanged?.Invoke();
 }

 public static IReadOnlyDictionary<string, string> Table(string language) =>
  language == ZhCn ? ZhTable : EnTable;

 public static string T(string key, string? language = null) {
  string lang = language ?? CurrentLanguage;
  var primary = Table(lang);
  if (primary.TryGetValue(key, out string? value) && !string.IsNullOrEmpty(value)) return value;
  var fallback = lang == ZhCn ? EnTable : ZhTable;
  if (fallback.TryGetValue(key, out value) && !string.IsNullOrEmpty(value)) return value;
  return key;
 }

 public static string F(string key, params object?[] args) => FLang(CurrentLanguage, key, args);

 public static string FLang(string language, string key, params object?[] args) {
  string template = T(key, language);
  try {
   return string.Format(CultureInfo.InvariantCulture, template, args);
  } catch (FormatException) {
   return template;
  }
 }

 public static string LocalizeError(Exception ex, string? language = null) =>
  LocalizeMessage(ex.Message, language);

 public static string LocalizeMessage(string message, string? language = null) {
  if (string.IsNullOrEmpty(message)) return message;
  string lang = language ?? CurrentLanguage;
  if (lang == ZhCn) return message;
  if (CoreErrorZhToKey.TryGetValue(message, out string? key)) return T(key, lang);
  if (!string.IsNullOrEmpty(CoreMissingPartPrefixZh)
   && message.StartsWith(CoreMissingPartPrefixZh, StringComparison.Ordinal)) {
   return FLang(lang, MissingPartKey, message[CoreMissingPartPrefixZh.Length..]);
  }
  return message;
 }
}
