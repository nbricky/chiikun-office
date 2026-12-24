using System.Text.Json;
using CHiiKUN.Office.Core;

namespace CHiiKUN.Office;

internal sealed record AppSettingsData(string Language = AppSettings.AutoLanguage, bool DarkTheme = false);

internal static class AppSettings {
 public const string AutoLanguage = "auto";

 public static string DefaultPath => Path.Combine(
  Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
  "CHiiKUN",
  "OfficeNative",
  "settings.json");

 public static AppSettingsData Load(string? path = null) {
  string file = path ?? DefaultPath;
  try {
   if (!File.Exists(file)) return new AppSettingsData();
   byte[] raw = SafeFiles.Read(file, 256 * 1024);
   var data = JsonSerializer.Deserialize<AppSettingsData>(raw, Serial.Options);
   if (data == null) return new AppSettingsData();
   return data with { Language = NormalizeSetting(data.Language) };
  } catch {
   return new AppSettingsData();
  }
 }

 public static void Save(AppSettingsData data, string? path = null) {
  string file = path ?? DefaultPath;
  var normalized = data with { Language = NormalizeSetting(data.Language) };
  string? dir = Path.GetDirectoryName(file);
  if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
  byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(normalized, Serial.Options);
  SafeFiles.Write(file, bytes, confirmedOverwrite: true);
 }

 public static string NormalizeSetting(string? value) {
  if (string.IsNullOrWhiteSpace(value)) return AutoLanguage;
  string v = value.Trim();
  if (v.Equals(AutoLanguage, StringComparison.OrdinalIgnoreCase)) return AutoLanguage;
  if (v.Equals(Loc.ZhCn, StringComparison.OrdinalIgnoreCase) || v.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return Loc.ZhCn;
  if (v.Equals(Loc.En, StringComparison.OrdinalIgnoreCase) || v.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return Loc.En;
  return AutoLanguage;
 }
}
