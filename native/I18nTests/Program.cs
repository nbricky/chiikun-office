using System.Globalization;
using System.Text.RegularExpressions;
using CHiiKUN.Office;
using CHiiKUN.Office.Core;

static void Assert(bool condition, string message) {
 if (!condition) throw new Exception("FAIL " + message);
 Console.WriteLine("PASS " + message);
}

static HashSet<string> Placeholders(string text) {
 string stripped = text.Replace("{{", "").Replace("}}", "");
 var matches = Regex.Matches(stripped, @"\{(\d+)(?:,[^}:]+)?(?::[^}]+)?\}");
 var set = new HashSet<string>(StringComparer.Ordinal);
 foreach (Match m in matches) set.Add(m.Groups[1].Value);
 string remainder = Regex.Replace(stripped, @"\{(\d+)(?:,[^}:]+)?(?::[^}]+)?\}", "");
 Assert(!remainder.Contains('{') && !remainder.Contains('}'), "balanced format braces for: " + text);
 return set;
}

// 1. Resource tables parity & format placeholder parity
var zh = Loc.Table(Loc.ZhCn);
var en = Loc.Table(Loc.En);
Assert(zh.Count > 100 && zh.Count == en.Count, "resource key count parity (" + zh.Count + ")");
foreach (var kv in zh) {
 Assert(!string.IsNullOrWhiteSpace(kv.Value), "non-empty zh-CN key " + kv.Key);
 Assert(en.TryGetValue(kv.Key, out string? enVal) && !string.IsNullOrWhiteSpace(enVal), "non-empty en key " + kv.Key);
 var phZh = Placeholders(kv.Value);
 var phEn = Placeholders(enVal!);
 Assert(phZh.SetEquals(phEn), "placeholder parity for " + kv.Key);
 if (phZh.Count > 0) {
  object[] sampleArgs = Enumerable.Range(0, phZh.Select(x => int.Parse(x, CultureInfo.InvariantCulture)).Max() + 1).Select(i => (object)("测试_Sample_" + i)).ToArray();
  string formattedZh = Loc.FLang(Loc.ZhCn, kv.Key, sampleArgs);
  string formattedEn = Loc.FLang(Loc.En, kv.Key, sampleArgs);
  Assert(formattedZh.Contains("测试_Sample_0") && formattedEn.Contains("测试_Sample_0"), "format execution with non-ASCII args for " + kv.Key);
 }
}

// 2. System default language detection (Chinese -> zh-CN, non-Chinese -> en)
Assert(Loc.DetectSystemLanguage(new CultureInfo("zh-CN")) == Loc.ZhCn, "detect zh-CN");
Assert(Loc.DetectSystemLanguage(new CultureInfo("zh-Hans")) == Loc.ZhCn, "detect zh-Hans");
Assert(Loc.DetectSystemLanguage(new CultureInfo("zh-TW")) == Loc.ZhCn, "detect zh-TW");
Assert(Loc.DetectSystemLanguage(new CultureInfo("zh-SG")) == Loc.ZhCn, "detect zh-SG");
Assert(Loc.DetectSystemLanguage(new CultureInfo("en-US")) == Loc.En, "detect en-US");
Assert(Loc.DetectSystemLanguage(new CultureInfo("en-GB")) == Loc.En, "detect en-GB");
Assert(Loc.DetectSystemLanguage(new CultureInfo("fr-FR")) == Loc.En, "detect fr-FR -> en");
Assert(Loc.DetectSystemLanguage(new CultureInfo("ja-JP")) == Loc.En, "detect ja-JP -> en");
Assert(Loc.DetectSystemLanguage(CultureInfo.InvariantCulture) == Loc.En, "detect Invariant -> en");

// 3. Explicit language overrides & persistence on non-ASCII path
string tempDir = Path.Combine(Path.GetTempPath(), "chiikun-i18n-测试-" + Guid.NewGuid().ToString("N"));
try {
 string settingsPath = Path.Combine(tempDir, "子目录", "settings.json");
 var initial = AppSettings.Load(settingsPath);
 Assert(initial.Language == AppSettings.AutoLanguage && !initial.DarkTheme, "missing settings returns defaults");

 AppSettings.Save(new AppSettingsData(Loc.En, true), settingsPath);
 var loaded = AppSettings.Load(settingsPath);
 Assert(loaded.Language == Loc.En && loaded.DarkTheme, "settings round-trip on non-ASCII path");

 File.WriteAllText(settingsPath, "{not valid json");
 var recovered = AppSettings.Load(settingsPath);
 Assert(recovered.Language == AppSettings.AutoLanguage && !recovered.DarkTheme, "corrupt settings falls back safely");
} finally {
 if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
}

// 4. Language switching preserves CultureInfo.CurrentCulture & fires event
var originalCulture = CultureInfo.CurrentCulture;
int changeEvents = 0;
void OnChanged() => changeEvents++;
Loc.LanguageChanged += OnChanged;
try {
 Loc.SetLanguage(Loc.ZhCn);
 Assert(Loc.CurrentLanguage == Loc.ZhCn && CultureInfo.CurrentCulture.Equals(originalCulture), "switch to zh-CN leaves CurrentCulture untouched");
 Loc.SetLanguage(Loc.En);
 Assert(Loc.CurrentLanguage == Loc.En && CultureInfo.CurrentCulture.Equals(originalCulture), "switch to en leaves CurrentCulture untouched");
 Assert(changeEvents == 2, "LanguageChanged fired twice");
} finally {
 Loc.LanguageChanged -= OnChanged;
}

// 5. Templates catalog: internal IDs separated from display names, zh-CN matches Core TemplateData, en round-trips cleanly
Assert(TemplatesCatalog.All.Count == 10, "all 10 templates registered");
var coreNameMap = new Dictionary<string, string> {
 ["meeting_minutes"] = Loc.T("template.meeting_minutes.name", Loc.ZhCn),
 ["weekly_report"] = Loc.T("template.weekly_report.name", Loc.ZhCn),
 ["work_plan"] = Loc.T("template.work_plan.name", Loc.ZhCn),
 ["resume"] = Loc.T("template.resume.name", Loc.ZhCn),
 ["purchase_request"] = Loc.T("template.purchase_request.name", Loc.ZhCn),
 ["expense_budget"] = Loc.T("template.expense_budget.name", Loc.ZhCn),
 ["inventory_ledger"] = Loc.T("template.inventory_ledger.name", Loc.ZhCn),
 ["sales_quote"] = Loc.T("template.sales_quote.name", Loc.ZhCn),
 ["project_progress"] = Loc.T("template.project_progress.name", Loc.ZhCn),
 ["attendance_summary"] = Loc.T("template.attendance_summary.name", Loc.ZhCn)
};

foreach (var spec in TemplatesCatalog.All) {
 var zhBuilt = TemplatesCatalog.Create(spec.Id, Loc.ZhCn);
 var coreBuilt = TemplateData.Make(coreNameMap[spec.Id]);
 var enBuilt = TemplatesCatalog.Create(spec.Id, Loc.En);

 if (spec.IsDocument) {
  Assert(zhBuilt.Doc != null && coreBuilt.Item1 != null && enBuilt.Doc != null, "doc template created: " + spec.Id);
  Assert(zhBuilt.Doc!.PlainText() == coreBuilt.Item1!.PlainText(), "zh-CN doc template matches Core TemplateData: " + spec.Id);
  byte[] enDocx = Docx.Write(enBuilt.Doc!);
  var enRead = Docx.Read(enDocx, enBuilt.Doc!.Name);
  Assert(enRead.PlainText().Contains(enBuilt.Doc!.Name), "en doc template DOCX round-trip: " + spec.Id);
 } else {
  Assert(zhBuilt.Book != null && coreBuilt.Item2 != null && enBuilt.Book != null, "sheet template created: " + spec.Id);
  Assert(zhBuilt.Book!.Sheet.Cells.Count == coreBuilt.Item2!.Sheet.Cells.Count, "zh-CN sheet template cell count matches Core: " + spec.Id);
  foreach (var cell in coreBuilt.Item2!.Sheet.Cells) {
   Assert(zhBuilt.Book!.Sheet.Get(cell.Key) == cell.Value, "zh-CN sheet template cell " + spec.Id + "!" + cell.Key);
  }
  Assert(enBuilt.Book!.Sheet.Name.Length <= 31 && enBuilt.Book!.Sheet.Name.IndexOfAny("[]:*?/\\".ToCharArray()) < 0, "en sheet template valid name: " + spec.Id);
  byte[] enXlsx = Xlsx.Write(enBuilt.Book!);
  var enRead = Xlsx.Read(enXlsx, enBuilt.Book!.Name);
  Assert(enRead.Sheet.FreezeRow && enRead.Sheet.Cells.Count == enBuilt.Book!.Sheet.Cells.Count, "en sheet template XLSX round-trip: " + spec.Id);
 }
}

// Verify spreadsheet template formulas calculate identically in zh-CN and en
var budgetZh = TemplatesCatalog.Create("expense_budget", Loc.ZhCn).Book!;
var budgetEn = TemplatesCatalog.Create("expense_budget", Loc.En).Book!;
Assert(Equals(new FormulaEngine(budgetZh).Calculate("D5"), 4500d) && Equals(new FormulaEngine(budgetEn).Calculate("D5"), 4500d), "expense_budget formula invariance");
var invEn = TemplatesCatalog.Create("inventory_ledger", Loc.En).Book!;
Assert(Equals(new FormulaEngine(invEn).Calculate("E2"), 25d), "inventory_ledger formula invariance");

// 6. Core error localization bridge
string coreMissingZh = Loc.T("core.err.missing_part_prefix", Loc.ZhCn) + "word/document.xml";
Assert(Loc.LocalizeMessage(coreMissingZh, Loc.En) == "Missing required package part: word/document.xml", "core missing-part prefix translation");
Assert(Loc.LocalizeMessage(coreMissingZh, Loc.ZhCn) == coreMissingZh, "core missing-part preserved in zh-CN");
string diskModifiedZh = Loc.T("core.err.disk_modified", Loc.ZhCn);
Assert(Loc.LocalizeMessage(diskModifiedZh, Loc.En) == Loc.T("core.err.disk_modified", Loc.En), "core exact error translation");

Console.WriteLine("ALL C# I18N UNIT TESTS PASSED");
