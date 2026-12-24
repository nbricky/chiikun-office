using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using CHiiKUN.Office.Core;

namespace CHiiKUN.Office;

internal static class Program {
 [STAThread]
 public static void Main(string[] args) {
  var settings = AppSettings.Load();
  Loc.Initialize(settings.Language);
  var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
  app.DispatcherUnhandledException += (_, e) => {
   MessageBox.Show(Loc.LocalizeError(e.Exception), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
   e.Handled = true;
  };
  app.Run(new OfficeWindow(args, settings));
 }
}

internal sealed class OfficeWindow : Window {
 sealed class Entry {
  public string Id { get; set; } = Guid.NewGuid().ToString("N");
  public string Name { get; set; } = "";
  public bool Dirty { get; set; } = true;
  public string? DisplayPath { get; set; }
  public DiskStamp? Stamp { get; set; }
  public TabItem Item { get; set; } = null!;
  public DocumentEditor? Doc { get; set; }
  public SheetEditor? Sheet { get; set; }
 }

 sealed record Draft(string Id, string Name, bool Dirty, DocumentModel? Doc, Workbook? Sheet);

 readonly List<Entry> entries = [];
 readonly TabControl files = new() { Margin = new Thickness(10, 7, 10, 7) };
 readonly WrapPanel nav = new() { Margin = new Thickness(12, 7, 12, 7) };
 readonly WrapPanel ribbon = new() { Margin = new Thickness(12, 4, 12, 4) };
 readonly TextBlock status = new() { Margin = new Thickness(12, 5, 12, 5) };
 readonly Border top = new() { Background = Visuals.Brush("223651") };
 readonly DockPanel root = new();
 readonly string recovery = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CHiiKUN", "OfficeNative", "recovery-v3.json");
 readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(4) };
 bool closing, restoring, dark;

 Entry? Current => files.SelectedItem is TabItem t ? entries.FirstOrDefault(e => e.Item == t) : null;

 public OfficeWindow(string[] args, AppSettingsData settings) {
  dark = settings.DarkTheme;
  Width = 1440;
  Height = 900;
  MinWidth = 900;
  MinHeight = 620;
  Content = root;

  top.Child = nav;
  DockPanel.SetDock(top, Dock.Top);
  root.Children.Add(top);

  var ribbonBorder = new Border {
   Child = ribbon,
   Background = Visuals.Brush("E5EBF1"),
   BorderBrush = Visuals.Brush("C6D0DC"),
   BorderThickness = new Thickness(0, 0, 0, 1)
  };
  DockPanel.SetDock(ribbonBorder, Dock.Top);
  root.Children.Add(ribbonBorder);

  DockPanel.SetDock(status, Dock.Bottom);
  root.Children.Add(status);
  root.Children.Add(files);

  ApplyTheme();
  ApplyLanguageChrome();
  status.Text = Loc.T("app.status_offline");

  Loc.LanguageChanged += OnLanguageChanged;
  Closed += (_, _) => Loc.LanguageChanged -= OnLanguageChanged;

  files.SelectionChanged += (_, e) => { if (e.Source == files) Ribbon(); };
  PreviewKeyDown += (_, e) => {
   if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
   switch (e.Key) {
    case Key.S: Save(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); e.Handled = true; break;
    case Key.O: OpenDialog(); e.Handled = true; break;
    case Key.N: NewDoc(); e.Handled = true; break;
    case Key.P: Print(); e.Handled = true; break;
   }
  };
  Closing += (_, e) => {
   if (closing) return;
   if (entries.Any(x => x.Dirty) && MessageBox.Show(Loc.T("dialog.close_app_confirm"), Loc.T("dialog.close_title"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) {
    e.Cancel = true;
    return;
   }
   try {
    RecoverWrite();
    closing = true;
    timer.Stop();
   } catch (Exception ex) {
    MessageBox.Show(Loc.F("dialog.recovery_write_failed", Loc.LocalizeError(ex)), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
    e.Cancel = true;
   }
  };
  Loaded += (_, _) => {
   RecoverRead();
   if (entries.Count == 0) NewDoc();
   foreach (var file in args.Take(20)) if (File.Exists(file)) TryOpen(file);
   timer.Tick += (_, _) => {
    try {
     RecoverWrite();
    } catch (Exception ex) {
     status.Text = Loc.F("status.recovery_not_written", Loc.LocalizeError(ex));
    }
   };
   timer.Start();
  };
 }

 void OnLanguageChanged() {
  if (!Dispatcher.CheckAccess()) {
   Dispatcher.BeginInvoke(new Action(OnLanguageChanged));
   return;
  }
  ApplyLanguageChrome();
  Ribbon();
 }

 void ApplyLanguageChrome() {
  Title = Loc.T("app.window_title");
  FontFamily = new FontFamily(Loc.UiFontFamilyName);
  BuildNav();
 }

 void BuildNav() {
  nav.Children.Clear();
  var brand = new TextBlock {
   Text = Loc.T("app.name"),
   Foreground = Brushes.White,
   FontSize = 19,
   FontWeight = FontWeights.SemiBold,
   Margin = new Thickness(4, 6, 22, 4)
  };
  nav.Children.Add(brand);

  void Nav(string key, Action action) => nav.Children.Add(Visuals.Button(Loc.T(key), action));
  Nav("nav.new_doc", NewDoc);
  Nav("nav.new_sheet", NewSheet);
  Nav("nav.open", OpenDialog);
  Nav("nav.save", () => Save(false));
  Nav("nav.save_as", () => Save(true));
  Nav("nav.templates", Templates);
  Nav("nav.print_pdf", Print);
  Nav("nav.close_file", CloseCurrent);
  Nav("nav.appearance", ToggleTheme);
  Nav("nav.settings", OpenSettings);

  var langGroup = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0) };
  langGroup.Children.Add(MakeLangButton("中文", Loc.ZhCn, Loc.T("nav.lang_zh_tooltip")));
  langGroup.Children.Add(MakeLangButton("English", Loc.En, Loc.T("nav.lang_en_tooltip")));
  nav.Children.Add(langGroup);
 }

 Button MakeLangButton(string autonym, string langCode, string tooltip) {
  bool active = Loc.CurrentLanguage == langCode;
  var b = Visuals.Button(autonym, () => SwitchLanguage(langCode));
  b.ToolTip = tooltip;
  b.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
  b.Background = active ? Visuals.Brush("D9E8F7") : Visuals.Brush("2E4668");
  b.Foreground = active ? Visuals.Brush("16273B") : Brushes.White;
  b.BorderBrush = active ? Visuals.Brush("8BB6E5") : Visuals.Brush("4E698D");
  return b;
 }

 void SwitchLanguage(string configuredSetting) {
  bool savedOk = true;
  string? saveError = null;
  try {
   AppSettings.Save(new AppSettingsData(configuredSetting, dark));
  } catch (Exception ex) {
   savedOk = false;
   saveError = Loc.LocalizeError(ex);
  }
  Loc.SetLanguage(configuredSetting);
  string activeName = Loc.T(Loc.IsChinese ? "lang.zh_cn" : "lang.en");
  status.Text = savedOk
   ? Loc.F("status.language_switched", activeName)
   : Loc.F("status.language_save_failed", saveError ?? "");
 }

 void ApplyTheme() {
  Background = dark ? Visuals.Brush("263548") : Visuals.Brush("F1F4F8");
  status.Foreground = dark ? Brushes.White : Visuals.Brush("202636");
 }

 void ToggleTheme() {
  dark = !dark;
  ApplyTheme();
  try {
   AppSettings.Save(new AppSettingsData(Loc.ConfiguredLanguage, dark));
  } catch { }
 }

 void OpenSettings() {
  var w = new Window {
   Owner = this,
   Title = Loc.T("settings.title"),
   Width = 480,
   SizeToContent = SizeToContent.Height,
   MinHeight = 260,
   FontFamily = FontFamily,
   WindowStartupLocation = WindowStartupLocation.CenterOwner,
   ResizeMode = ResizeMode.NoResize
  };
  var p = new StackPanel { Margin = new Thickness(18) };

  p.Children.Add(new TextBlock { Text = Loc.T("settings.language_label"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
  string detectedLabel = Loc.T(Loc.DetectSystemLanguage() == Loc.ZhCn ? "lang.zh_cn" : "lang.en");
  var langOptions = new (string Key, string Label)[] {
   (AppSettings.AutoLanguage, Loc.F("settings.language_auto", detectedLabel)),
   (Loc.ZhCn, Loc.T("settings.language_zh")),
   (Loc.En, Loc.T("settings.language_en"))
  };
  var langCombo = new ComboBox { Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 6) };
  int selectedLangIndex = 0;
  for (int i = 0; i < langOptions.Length; i++) {
   langCombo.Items.Add(new ComboBoxItem { Content = langOptions[i].Label, Tag = langOptions[i].Key });
   if (langOptions[i].Key.Equals(Loc.ConfiguredLanguage, StringComparison.OrdinalIgnoreCase)) selectedLangIndex = i;
  }
  langCombo.SelectedIndex = selectedLangIndex;
  p.Children.Add(langCombo);
  p.Children.Add(new TextBlock {
   Text = Loc.T("settings.language_hint"),
   TextWrapping = TextWrapping.Wrap,
   Foreground = Visuals.Brush("4C5B6E"),
   FontSize = 12,
   Margin = new Thickness(0, 0, 0, 14)
  });

  p.Children.Add(new TextBlock { Text = Loc.T("settings.appearance_label"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
  var darkBox = new CheckBox { Content = Loc.T("settings.dark_mode"), IsChecked = dark, Margin = new Thickness(0, 0, 0, 14) };
  p.Children.Add(darkBox);

  p.Children.Add(new TextBlock {
   Text = Loc.T("settings.privacy_note"),
   TextWrapping = TextWrapping.Wrap,
   Foreground = Visuals.Brush("4C5B6E"),
   FontSize = 12,
   Margin = new Thickness(0, 0, 0, 16)
  });

  var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
  var cancel = new Button { Content = Loc.T("dialog.cancel"), IsCancel = true, MinWidth = 84, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
  var ok = new Button { Content = Loc.T("dialog.ok"), IsDefault = true, MinWidth = 84, Padding = new Thickness(12, 5, 12, 5) };
  ok.Click += (_, _) => w.DialogResult = true;
  buttons.Children.Add(cancel);
  buttons.Children.Add(ok);
  p.Children.Add(buttons);

  w.Content = p;
  if (w.ShowDialog() == true) {
   dark = darkBox.IsChecked == true;
   ApplyTheme();
   string chosenLang = (langCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? AppSettings.AutoLanguage;
   SwitchLanguage(chosenLang);
  }
 }

 void Add(DocumentModel? d, Workbook? w, bool dirty = true, string? display = null, string? id = null) {
  if (entries.Count >= 60) throw new InvalidOperationException(Loc.T("error.max_open_files"));
  var e = new Entry {
   Name = d?.Name ?? w!.Name,
   Dirty = dirty,
   DisplayPath = display,
   Id = id ?? Guid.NewGuid().ToString("N")
  };
  if (d != null) {
   e.Doc = new(d);
   e.Doc.Changed += () => Mark(e);
  } else {
   e.Sheet = new(w!);
   e.Sheet.Changed += () => Mark(e);
  }
  e.Item = new TabItem { Content = (object?)e.Doc ?? e.Sheet, Header = e.Name + (e.Dirty ? " •" : "") };
  entries.Add(e);
  files.Items.Add(e.Item);
  files.SelectedItem = e.Item;
  Ribbon();
 }

 void Mark(Entry e) {
  e.Dirty = true;
  e.Item.Header = e.Name + " •";
  if (Current == e) status.Text = Status(e) + Loc.T("status.unsaved_suffix");
 }

 string Status(Entry e) => e.Doc != null
  ? Loc.F("status.doc_chars", new TextRange(e.Doc.Box.Document.ContentStart, e.Doc.Box.Document.ContentEnd).Text.Trim().Length)
  : Loc.F("status.sheet_grid", Address.Rows.ToString("N0", CultureInfo.InvariantCulture), Address.Columns);

 void NewDoc() => Add(new DocumentModel { Name = Loc.T("doc.default_name") }, null);

 void NewSheet() {
  var wb = new Workbook { Name = Loc.T("sheet.default_workbook_name") };
  wb.Sheet.Name = Loc.F("sheet.default_sheet_name", 1);
  Add(null, wb);
 }

 void OpenDialog() {
  var dlg = new OpenFileDialog {
   Filter = Loc.T("filter.office_files"),
   CheckFileExists = true,
   Multiselect = true
  };
  if (dlg.ShowDialog(this) == true) {
   foreach (var p in dlg.FileNames.Take(20)) TryOpen(p);
  }
 }

 void TryOpen(string path) {
  try {
   string ext = Path.GetExtension(path).ToLowerInvariant();
   string name = Path.GetFileNameWithoutExtension(path);
   if (ext == ".pdf") {
    new PdfReader(path) { Owner = this }.Show();
    return;
   }
   byte[] raw = SafeFiles.Read(path);
   if (ext == ".docx") {
    var d = Docx.Read(raw, name);
    MessageBox.Show(Loc.T("dialog.notice_docx"), Loc.T("dialog.format_notice_title"));
    Add(d, null, true, path);
   } else if (ext == ".xlsx") {
    var w = Xlsx.Read(raw, name);
    MessageBox.Show(Loc.T("dialog.notice_xlsx"), Loc.T("dialog.format_notice_title"));
    Add(null, w, true, path);
   } else if (ext == ".doc") {
    var d = Legacy.ReadDoc(raw, name);
    MessageBox.Show(Loc.T("dialog.notice_doc"), Loc.T("dialog.legacy_notice_title"));
    Add(d, null, true, path);
   } else if (ext == ".xls") {
    var w = Legacy.ReadXls(raw, name);
    MessageBox.Show(Loc.T("dialog.notice_xls"), Loc.T("dialog.legacy_notice_title"));
    Add(null, w, true, path);
   } else if (ext == ".txt") {
    var d = new DocumentModel {
     Name = name,
     Blocks = Encoding.UTF8.GetString(raw).Replace("\r\n", "\n").Split('\n').Select(t => new DocBlock { Runs = [new() { Text = t }] }).ToList()
    };
    Add(d, null, true, path);
   } else if (ext is ".csv" or ".tsv") {
    var w = Csv.Read(Encoding.UTF8.GetString(raw), ext == ".csv" ? ',' : '\t', name);
    Add(null, w, true, path);
   } else if (ext is ".ckdoc" or ".cksheet") {
    using var json = JsonDocument.Parse(raw);
    if (json.RootElement.TryGetProperty("nativeVersion", out var ver) && ver.GetInt32() == 3) {
     if (ext == ".ckdoc") Add(json.RootElement.GetProperty("document").Deserialize<DocumentModel>(Serial.Options)!, null, true, path);
     else Add(null, json.RootElement.GetProperty("workbook").Deserialize<Workbook>(Serial.Options)!, true, path);
    } else {
     throw new InvalidDataException(Loc.T("error.legacy_rc1_backup"));
    }
   } else {
    throw new InvalidDataException(Loc.T("error.unsupported_ext"));
   }
  } catch (Exception ex) {
   MessageBox.Show(Loc.LocalizeError(ex), Loc.T("dialog.open_error_title"), MessageBoxButton.OK, MessageBoxImage.Warning);
  }
 }

 void Save(bool saveAs) {
  var e = Current;
  if (e == null) return;
  try {
   string ext = e.Doc != null ? ".docx" : ".xlsx";
   string path;
   bool confirm = false;
   var old = !saveAs ? e.Stamp : null;
   if (old != null) {
    path = old.Path;
   } else {
    var dlg = new SaveFileDialog {
     Filter = e.Doc != null ? Loc.T("filter.docx") : Loc.T("filter.xlsx"),
     FileName = e.Name + ext,
     DefaultExt = ext,
     AddExtension = true,
     OverwritePrompt = true
    };
    if (dlg.ShowDialog(this) != true) return;
    path = dlg.FileName;
    if (!Path.GetExtension(path).Equals(ext, StringComparison.OrdinalIgnoreCase)) {
     throw new InvalidDataException(Loc.F("error.wrong_ext", ext));
    }
    if (e.DisplayPath != null
     && Path.GetFullPath(e.DisplayPath).Equals(Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)
     && e.Stamp == null
     && MessageBox.Show(Loc.T("dialog.overwrite_original_confirm"), Loc.T("dialog.overwrite_original_title"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) {
     return;
    }
    old = File.Exists(path) ? DiskStamp.Read(path) : null;
    confirm = false;
   }
   byte[] data = e.Doc != null ? Docx.Write(e.Doc.Snapshot()) : Xlsx.Write(e.Sheet!.Book);
   using (var check = new SafePackage(data)) check.Xml(e.Doc != null ? "word/document.xml" : "xl/workbook.xml");
   e.Stamp = SafeFiles.Write(path, data, old, confirm);
   e.Name = Path.GetFileNameWithoutExtension(path);
   e.DisplayPath = path;
   if (e.Doc != null) e.Doc.Model.Name = e.Name;
   else e.Sheet!.Book.Name = e.Name;
   e.Dirty = false;
   e.Item.Header = e.Name;
   status.Text = Loc.F("status.saved_direct", Path.GetFileName(path));
   RecoverWrite();
  } catch (Exception ex) {
   status.Text = Loc.T("status.save_incomplete");
   MessageBox.Show(Loc.LocalizeError(ex), Loc.T("dialog.save_error_title"), MessageBoxButton.OK, MessageBoxImage.Warning);
  }
 }

 void CloseCurrent() {
  var e = Current;
  if (e == null) return;
  if (e.Dirty) {
   var result = MessageBox.Show(Loc.T("dialog.close_tab_confirm"), Loc.T("dialog.close_title"), MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
   if (result == MessageBoxResult.Cancel) return;
   if (result == MessageBoxResult.Yes) {
    Save(false);
    if (e.Dirty) return;
   }
  }
  entries.Remove(e);
  files.Items.Remove(e.Item);
  RecoverWrite();
 }

 void RecoverWrite() {
  if (restoring) return;
  var states = entries.Select(e => new Draft(e.Id, e.Name, e.Dirty, e.Doc?.Snapshot(), e.Sheet?.Book)).ToArray();
  byte[] b = JsonSerializer.SerializeToUtf8Bytes(states, Serial.Options);
  if (b.Length > 64 * 1024 * 1024) throw new IOException(Loc.T("error.recovery_too_large"));
  Directory.CreateDirectory(Path.GetDirectoryName(recovery)!);
  if (File.Exists(recovery)) {
   var old = SafeFiles.Read(recovery, 64 * 1024 * 1024);
   if (old.AsSpan().SequenceEqual(b)) return;
   try {
    JsonSerializer.Deserialize<Draft[]>(old, Serial.Options);
    SafeFiles.Write(recovery + ".previous", old, confirmedOverwrite: true);
   } catch (JsonException) { }
  }
  SafeFiles.Write(recovery, b, confirmedOverwrite: true);
 }

 void RecoverRead() {
  restoring = true;
  try {
   foreach (string p in new[] { recovery, recovery + ".previous" }) {
    try {
     if (!File.Exists(p)) continue;
     var drafts = JsonSerializer.Deserialize<Draft[]>(SafeFiles.Read(p, 64 * 1024 * 1024), Serial.Options) ?? [];
     if (drafts.Length > 60) throw new InvalidDataException(Loc.T("error.recovery_too_many"));
     foreach (var s in drafts) if ((s.Doc != null) != (s.Sheet != null)) Add(s.Doc, s.Sheet, s.Dirty, id: s.Id);
     return;
    } catch {
     foreach (var e in entries.ToArray()) files.Items.Remove(e.Item);
     entries.Clear();
    }
   }
  } finally {
   restoring = false;
  }
 }

 void Print() {
  var e = Current;
  if (e == null) return;
  var dlg = new PrintDialog();
  if (dlg.ShowDialog() != true) return;
  if (e.Doc != null) {
   var doc = e.Doc.Box.Document;
   dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, e.Name);
  } else {
   var r = e.Sheet!.SelectionRange();
   var b = r.Bounds();
   var table = new Table();
   for (int c = b.c1; c <= b.c2; c++) table.Columns.Add(new TableColumn());
   var rg = new TableRowGroup();
   table.RowGroups.Add(rg);
   var engine = new FormulaEngine(e.Sheet.Book);
   foreach (int i in Enumerable.Range(b.r1, Math.Min(200, b.r2 - b.r1 + 1))) {
    var row = new TableRow();
    rg.Rows.Add(row);
    foreach (int j in Enumerable.Range(b.c1, Math.Min(30, b.c2 - b.c1 + 1))) {
     string a = Address.Make(i, j);
     row.Cells.Add(new TableCell(new Paragraph(new Run(engine.Display(engine.Calculate(a), "general")))) {
      BorderBrush = Brushes.Gray,
      BorderThickness = new Thickness(0.5)
     });
    }
   }
   var f = new FlowDocument(table) { PageWidth = dlg.PrintableAreaWidth, PageHeight = dlg.PrintableAreaHeight };
   dlg.PrintDocument(((IDocumentPaginatorSource)f).DocumentPaginator, e.Name);
  }
 }

 void Backup() {
  var e = Current;
  if (e == null) return;
  string ext = e.Doc != null ? ".ckdoc" : ".cksheet";
  var dlg = new SaveFileDialog {
   Filter = Loc.F("filter.backup", ext),
   FileName = e.Name + ext,
   DefaultExt = ext,
   OverwritePrompt = true
  };
  if (dlg.ShowDialog(this) == true) {
   byte[] b = e.Doc != null
    ? JsonSerializer.SerializeToUtf8Bytes(new { nativeVersion = 3, document = e.Doc.Snapshot() }, Serial.Options)
    : JsonSerializer.SerializeToUtf8Bytes(new { nativeVersion = 3, workbook = e.Sheet!.Book }, Serial.Options);
   SafeFiles.Write(dlg.FileName, b, confirmedOverwrite: true);
   status.Text = Loc.T("status.backup_saved");
  }
 }

 void ExportCsv() {
  var e = Current;
  if (e?.Sheet == null) return;
  var dlg = new SaveFileDialog {
   Filter = Loc.T("filter.csv"),
   FileName = e.Name + ".csv",
   DefaultExt = ".csv",
   OverwritePrompt = true
  };
  if (dlg.ShowDialog(this) == true) {
   SafeFiles.Write(dlg.FileName, Encoding.UTF8.GetBytes(Csv.Write(e.Sheet.Book)), confirmedOverwrite: true);
   status.Text = Loc.F("status.csv_exported", Path.GetFileName(dlg.FileName));
  }
 }

 void Templates() {
  var w = new Window {
   Owner = this,
   Title = Loc.T("templates.title"),
   Width = 440,
   Height = 560,
   FontFamily = FontFamily,
   WindowStartupLocation = WindowStartupLocation.CenterOwner
  };
  var p = new StackPanel { Margin = new Thickness(14) };

  void AddGroup(string sectionKey, IEnumerable<TemplateSpec> items) {
   p.Children.Add(new TextBlock {
    Text = Loc.T(sectionKey),
    FontWeight = FontWeights.SemiBold,
    Margin = new Thickness(2, 8, 2, 6)
   });
   foreach (var spec in items) {
    string templateId = spec.Id;
    p.Children.Add(Visuals.Button(Loc.T(spec.NameKey), () => {
     var t = TemplatesCatalog.Create(templateId);
     Add(t.Doc, t.Book);
     w.Close();
    }));
   }
  }

  AddGroup("templates.section_docs", TemplatesCatalog.All.Where(x => x.IsDocument));
  AddGroup("templates.section_sheets", TemplatesCatalog.All.Where(x => !x.IsDocument));

  w.Content = new ScrollViewer { Content = p };
  w.ShowDialog();
 }

 bool PageSetupDialog(DocumentModel m) {
  var w = new Window {
   Owner = this,
   Title = Loc.T("dialog.page_title"),
   Width = 420,
   SizeToContent = SizeToContent.Height,
   MinHeight = 230,
   FontFamily = FontFamily,
   WindowStartupLocation = WindowStartupLocation.CenterOwner,
   ResizeMode = ResizeMode.NoResize
  };
  var p = new StackPanel { Margin = new Thickness(18) };
  p.Children.Add(new TextBlock { Text = Loc.T("dialog.page_paper_label"), Margin = new Thickness(0, 0, 0, 4) });
  var paperCombo = new ComboBox { Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 10) };
  int selectedPaper = 0;
  for (int i = 0; i < TemplatesCatalog.PaperSizes.Count; i++) {
   var opt = TemplatesCatalog.PaperSizes[i];
   paperCombo.Items.Add(new ComboBoxItem { Content = Loc.T(opt.LabelKey), Tag = opt.Key });
   if (opt.Key.Equals(m.Paper, StringComparison.OrdinalIgnoreCase)) selectedPaper = i;
  }
  paperCombo.SelectedIndex = selectedPaper;
  p.Children.Add(paperCombo);

  var landscapeBox = new CheckBox { Content = Loc.T("dialog.page_landscape"), IsChecked = m.Landscape, Margin = new Thickness(0, 0, 0, 10) };
  p.Children.Add(landscapeBox);

  p.Children.Add(new TextBlock { Text = Loc.T("dialog.page_margin_label"), Margin = new Thickness(0, 0, 0, 4) });
  var marginBox = new TextBox { Text = m.Margin.ToString(CultureInfo.InvariantCulture), Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 14) };
  p.Children.Add(marginBox);

  var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
  var cancel = new Button { Content = Loc.T("dialog.cancel"), IsCancel = true, MinWidth = 84, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
  var ok = new Button { Content = Loc.T("dialog.ok"), IsDefault = true, MinWidth = 84, Padding = new Thickness(12, 5, 12, 5) };
  ok.Click += (_, _) => w.DialogResult = true;
  buttons.Children.Add(cancel);
  buttons.Children.Add(ok);
  p.Children.Add(buttons);

  w.Content = p;
  if (w.ShowDialog() != true) return false;
  string paper = (paperCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "A4";
  if (paper is not ("A4" or "A5" or "Letter")) throw new FormatException(Loc.T("error.invalid_page_setup"));
  if (!double.TryParse(marginBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double margin) || !double.IsFinite(margin)) {
   throw new FormatException(Loc.T("error.invalid_page_setup"));
  }
  m.Paper = paper;
  m.Landscape = landscapeBox.IsChecked == true;
  m.Margin = Math.Clamp(margin, 18, 144);
  return true;
 }

 void Ribbon() {
  ribbon.Children.Clear();
  var e = Current;
  if (e == null) return;
  void B(string key, Action action) => ribbon.Children.Add(Visuals.Button(Loc.T(key), action));
  string? Ask(string titleKey, string promptKey, string initial = "") => Visuals.Ask(this, Loc.T(titleKey), Loc.T(promptKey), initial);

  if (e.Doc is DocumentEditor d) {
   B("ribbon.undo", () => d.Box.Undo());
   B("ribbon.redo", () => d.Box.Redo());
   B("ribbon.cut", () => d.Box.Cut());
   B("ribbon.copy", () => d.Box.Copy());
   B("ribbon.paste", () => d.Box.Paste());
   B("ribbon.font", () => {
    var f = Ask("dialog.font_title", "dialog.font_prompt", Loc.T("dialog.font_default"));
    if (!string.IsNullOrWhiteSpace(f)) d.Apply(TextElement.FontFamilyProperty, new FontFamily(f.Trim()));
   });
   B("ribbon.font_size", () => {
    var raw = Ask("dialog.font_size_title", "dialog.font_size_prompt", "11");
    if (raw == null) return;
    if (!double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) || !double.IsFinite(n)) {
     throw new FormatException(Loc.T("error.invalid_number"));
    }
    d.Apply(TextElement.FontSizeProperty, Visuals.Dip(Math.Clamp(n, 4, 144)));
   });
   B("ribbon.bold", () => EditingCommands.ToggleBold.Execute(null, d.Box));
   B("ribbon.italic", () => EditingCommands.ToggleItalic.Execute(null, d.Box));
   B("ribbon.underline", () => EditingCommands.ToggleUnderline.Execute(null, d.Box));
   B("ribbon.strike", () => d.Apply(Inline.TextDecorationsProperty, TextDecorations.Strikethrough));
   B("ribbon.superscript", () => d.Apply(Inline.BaselineAlignmentProperty, BaselineAlignment.Superscript));
   B("ribbon.subscript", () => d.Apply(Inline.BaselineAlignmentProperty, BaselineAlignment.Subscript));
   B("ribbon.color", () => {
    var c = Ask("dialog.text_color_title", "dialog.text_color_prompt", "315AC9");
    if (c != null) d.Apply(TextElement.ForegroundProperty, Visuals.Brush(c.Trim()));
   });
   B("ribbon.heading1", () => d.Heading(1));
   B("ribbon.heading2", () => d.Heading(2));
   B("ribbon.body", () => d.Heading(0));
   B("ribbon.align_left", () => EditingCommands.AlignLeft.Execute(null, d.Box));
   B("ribbon.align_center", () => EditingCommands.AlignCenter.Execute(null, d.Box));
   B("ribbon.align_right", () => EditingCommands.AlignRight.Execute(null, d.Box));
   B("ribbon.align_justify", () => EditingCommands.AlignJustify.Execute(null, d.Box));
   B("ribbon.numbering", () => EditingCommands.ToggleNumbering.Execute(null, d.Box));
   B("ribbon.bullets", () => EditingCommands.ToggleBullets.Execute(null, d.Box));
   B("ribbon.paragraph", () => {
    var p = d.Box.Selection.Start.Paragraph;
    if (p == null) return;
    var s = Ask("dialog.paragraph_title", "dialog.paragraph_prompt", "24,0,0,6,6,1.5");
    if (s == null) return;
    var parts = s.Split(',');
    if (parts.Length != 6) throw new FormatException(Loc.T("error.paragraph_six_numbers"));
    var a = new double[6];
    for (int i = 0; i < 6; i++) {
     if (!double.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out a[i]) || !double.IsFinite(a[i])) {
      throw new FormatException(Loc.T("error.paragraph_six_numbers"));
     }
    }
    p.TextIndent = Visuals.Dip(Math.Clamp(a[0], 0, 160));
    p.Margin = new Thickness(Visuals.Dip(Math.Clamp(a[1], 0, 160)), Visuals.Dip(Math.Clamp(a[3], 0, 100)), Visuals.Dip(Math.Clamp(a[2], 0, 160)), Visuals.Dip(Math.Clamp(a[4], 0, 100)));
    p.LineHeight = Visuals.Dip(Math.Clamp(a[5], 0.5, 4) * 13.75);
    Mark(e);
   });
   B("ribbon.find", () => {
    var s = Ask("dialog.find_title", "dialog.find_prompt");
    if (s != null && !d.Find(s)) status.Text = Loc.T("status.not_found");
   });
   B("ribbon.replace", () => {
    var s = Ask("dialog.find_title", "dialog.find_replace_prompt");
    if (s == null) return;
    if (d.Find(s)) {
     var r = Ask("dialog.replace_title", "dialog.replace_prompt");
     if (r != null) d.Box.Selection.Text = r;
    } else {
     status.Text = Loc.T("status.not_found");
    }
   });
   B("ribbon.insert_table", () => {
    var s = Ask("dialog.table_title", "dialog.table_prompt", "3,3");
    if (s == null) return;
    var parts = s.Split(',');
    if (parts.Length != 2
     || !int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int rows)
     || !int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int cols)) {
     throw new FormatException(Loc.T("error.table_rows_cols"));
    }
    d.InsertTable(rows, cols);
   });
   B("ribbon.image", () => {
    var f = new OpenFileDialog { Filter = Loc.T("filter.image") };
    if (f.ShowDialog(this) == true) d.InsertImage(f.FileName);
   });
   B("ribbon.page_setup", () => {
    var m = d.Snapshot();
    if (PageSetupDialog(m)) {
     d.LoadModel(m);
     Mark(e);
    }
   });
   B("ribbon.header_footer", () => {
    var m = d.Model;
    var h = Ask("dialog.header_title", "dialog.header_prompt", m.Header);
    if (h == null) return;
    var f = Ask("dialog.footer_title", "dialog.footer_prompt", m.Footer);
    if (f == null) return;
    m.Header = h;
    m.Footer = f;
    m.PageNumbers = MessageBox.Show(Loc.T("dialog.page_numbers_confirm"), Loc.T("dialog.page_numbers_title"), MessageBoxButton.YesNo) == MessageBoxResult.Yes;
    Mark(e);
   });
   B("ribbon.page_break", () => {
    d.Box.Document.Blocks.Add(new Paragraph { BreakPageBefore = true, Tag = "page" });
    Mark(e);
   });
  } else if (e.Sheet is SheetEditor s) {
   B("ribbon.undo", s.Undo);
   B("ribbon.redo", s.Redo);
   B("ribbon.copy", s.Copy);
   B("ribbon.paste", s.Paste);
   B("ribbon.clear", s.ClearRange);
   B("ribbon.new_sheet", s.NewSheet);
   B("ribbon.rename_sheet", () => {
    var n = Ask("dialog.sheet_name_title", "dialog.sheet_name_prompt", s.Book.Sheet.Name);
    if (n != null) s.Rename(n);
   });
   B("ribbon.delete_sheet", () => {
    if (MessageBox.Show(Loc.T("dialog.delete_sheet_confirm"), Loc.T("dialog.confirm_title"), MessageBoxButton.YesNo) == MessageBoxResult.Yes) {
     s.DeleteSheet();
    }
   });
   B("ribbon.bold", () => s.ApplyCellStyle(x => x with { Bold = !x.Bold }));
   B("ribbon.italic", () => s.ApplyCellStyle(x => x with { Italic = !x.Italic }));
   B("ribbon.fill_color", () => {
    var c = Ask("dialog.fill_color_title", "dialog.fill_color_prompt", "DDEFE9");
    if (c != null) s.ApplyCellStyle(x => x with { Fill = c.Trim().TrimStart('#') });
   });
   B("ribbon.text_color", () => {
    var c = Ask("dialog.text_color_title", "dialog.text_color_prompt", "202636");
    if (c != null) s.ApplyCellStyle(x => x with { Color = c.Trim().TrimStart('#') });
   });
   B("ribbon.align_center", () => s.ApplyCellStyle(x => x with { Align = "center" }));
   B("ribbon.border", () => s.ApplyCellStyle(x => x with { Border = x.Border == "" ? "9AA8BE" : "" }));
   B("ribbon.number_format", () => {
    var options = TemplatesCatalog.NumberFormats.Select(opt => (opt.Key, Label: Loc.T(opt.LabelKey))).ToList();
    string currentFmt = s.Book.Sheet.Styles.GetValueOrDefault(s.Selected, new()).Format;
    var n = Visuals.Choose(this, Loc.T("dialog.number_format_title"), Loc.T("dialog.number_format_prompt"), options, currentFmt);
    if (n != null) s.ApplyCellStyle(x => x with { Format = n });
   });
   B("ribbon.freeze_row", () => s.Freeze(!s.Book.Sheet.FreezeRow, s.Book.Sheet.FreezeColumn));
   B("ribbon.freeze_col", () => s.Freeze(s.Book.Sheet.FreezeRow, !s.Book.Sheet.FreezeColumn));
   B("ribbon.cond_format", () => {
    var raw = Ask("dialog.cond_format_title", "dialog.cond_format_prompt", "100");
    if (raw == null) return;
    if (!double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || !double.IsFinite(v)) {
     throw new FormatException(Loc.T("error.invalid_number"));
    }
    s.Condition(v, "FFE099");
   });
   B("ribbon.list_validation", () => {
    var x = Ask("dialog.validation_list_title", "dialog.validation_list_prompt", Loc.T("dialog.validation_list_default"));
    if (x != null) s.Validation(x.Split(','));
   });
   B("ribbon.num_validation", () => {
    var x = Ask("dialog.validation_num_title", "dialog.validation_num_prompt", "0,100");
    if (x == null) return;
    var parts = x.Split(',');
    if (parts.Length != 2
     || !double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double min)
     || !double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double max)
     || !double.IsFinite(min)
     || !double.IsFinite(max)) {
     throw new FormatException(Loc.T("error.numeric_validation_range"));
    }
    s.NumericValidation(min, max);
   });
   B("ribbon.sort", s.SortSelected);
   B("ribbon.chart_preview", () => s.Chart(Loc.T("sheet.chart_default_title")));
   B("ribbon.export_csv", ExportCsv);
  }
  B("ribbon.backup", Backup);
  status.Text = Status(e) + (e.Dirty ? Loc.T("status.unsaved_suffix") : Loc.T("status.saved_suffix"));
 }
}
