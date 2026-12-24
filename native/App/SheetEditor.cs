using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using CHiiKUN.Office.Core;

namespace CHiiKUN.Office;

internal sealed class SheetEditor : UserControl {
 public Workbook Book { get; private set; }
 public event Action? Changed;

 readonly DataGrid grid = new() {
  AutoGenerateColumns = false,
  CanUserAddRows = false,
  CanUserDeleteRows = false,
  CanUserSortColumns = false,
  EnableRowVirtualization = true,
  EnableColumnVirtualization = true,
  SelectionUnit = DataGridSelectionUnit.Cell,
  SelectionMode = DataGridSelectionMode.Extended,
  GridLinesVisibility = DataGridGridLinesVisibility.All,
  HeadersVisibility = DataGridHeadersVisibility.All,
  RowHeight = 24
 };
 readonly DataGrid frozen = new() {
  AutoGenerateColumns = false,
  CanUserAddRows = false,
  CanUserDeleteRows = false,
  CanUserSortColumns = false,
  EnableColumnVirtualization = true,
  IsReadOnly = false,
  SelectionUnit = DataGridSelectionUnit.Cell,
  HeadersVisibility = DataGridHeadersVisibility.Column,
  RowHeight = 24,
  Height = 51,
  Visibility = Visibility.Collapsed
 };
 readonly TabControl tabs = new() { Height = 35, TabStripPlacement = Dock.Bottom };
 readonly TextBox bar = new() { Margin = new Thickness(6, 3, 6, 3), MinHeight = 29 };
 readonly TextBlock coordinate = new() { Width = 85, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };

 FormulaEngine engine;
 readonly Stack<Workbook> undo = new(), redo = new();
 bool switching;
 int activeRow, activeCol;
 bool updating;

 public SheetEditor(Workbook b) {
  Book = b;
  engine = new(b);
  var root = new DockPanel();
  var formula = new DockPanel { Background = Brushes.WhiteSmoke };
  DockPanel.SetDock(coordinate, Dock.Left);
  formula.Children.Add(coordinate);
  formula.Children.Add(bar);
  DockPanel.SetDock(formula, Dock.Top);
  root.Children.Add(formula);
  DockPanel.SetDock(tabs, Dock.Bottom);
  root.Children.Add(tabs);
  DockPanel.SetDock(frozen, Dock.Top);
  root.Children.Add(frozen);
  root.Children.Add(grid);
  Content = root;

  foreach (var g in new[] { grid, frozen }) {
   VirtualizingPanel.SetIsVirtualizing(g, true);
   VirtualizingPanel.SetVirtualizationMode(g, VirtualizationMode.Recycling);
   ScrollViewer.SetCanContentScroll(g, true);
   g.CurrentCellChanged += (_, _) => Selection(g);
   g.LoadingRow += (_, e) => {
    if (e.Row.Item is RowView r) {
     e.Row.Header = (r.Row + 1).ToString(CultureInfo.InvariantCulture);
     e.Row.Height = Book.Sheet.Heights.TryGetValue(r.Row, out double h) ? Math.Clamp(h * 4 / 3, 18, 300) : 24;
    }
   };
   g.PreviewKeyDown += SheetKey;
   g.CellEditEnding += (_, _) => Dispatcher.BeginInvoke(new Action(Refresh), System.Windows.Threading.DispatcherPriority.Background);
  }
  bar.KeyDown += (_, e) => {
   if (e.Key == Key.Enter) {
    try {
     Change(Address.Make(activeRow, activeCol), bar.Text);
     Refresh();
    } catch (Exception ex) {
     MessageBox.Show(Loc.LocalizeError(ex), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
    }
    e.Handled = true;
   }
  };
  tabs.SelectionChanged += (_, _) => {
   if (!switching && tabs.SelectedIndex >= 0 && tabs.SelectedIndex < Book.Sheets.Count) {
    Book.Active = tabs.SelectedIndex;
    Bind();
   }
  };
  BindTabs();
  Bind();
 }

 void BindTabs() {
  switching = true;
  tabs.Items.Clear();
  foreach (var s in Book.Sheets) tabs.Items.Add(new TabItem { Header = s.Name });
  tabs.SelectedIndex = Book.Active;
  switching = false;
 }

 void Bind() {
  engine = new(Book);
  foreach (var g in new[] { grid, frozen }) {
   g.ItemsSource = null;
   g.Columns.Clear();
   for (int c = 0; c < Address.Columns; c++) {
    int cc = c;
    var show = new FrameworkElementFactory(typeof(TextBlock));
    show.SetBinding(TextBlock.TextProperty, new Binding("[" + c + "].Display"));
    show.SetBinding(TextBlock.ForegroundProperty, new Binding("[" + c + "].Foreground"));
    show.SetBinding(TextBlock.BackgroundProperty, new Binding("[" + c + "].Background"));
    show.SetBinding(TextBlock.FontWeightProperty, new Binding("[" + c + "].Weight"));
    show.SetBinding(TextBlock.FontStyleProperty, new Binding("[" + c + "].Italic"));
    show.SetBinding(TextBlock.TextAlignmentProperty, new Binding("[" + c + "].Alignment"));
    show.SetValue(TextBlock.PaddingProperty, new Thickness(3, 2, 3, 2));
    var edit = new FrameworkElementFactory(typeof(TextBox));
    edit.SetBinding(TextBox.TextProperty, new Binding("[" + c + "].Raw") {
     Mode = BindingMode.TwoWay,
     UpdateSourceTrigger = UpdateSourceTrigger.LostFocus,
     ValidatesOnExceptions = true
    });
    var col = new DataGridTemplateColumn {
     Header = Address.Column(c),
     CellTemplate = new DataTemplate { VisualTree = show },
     CellEditingTemplate = new DataTemplate { VisualTree = edit },
     Width = new DataGridLength(Book.Sheet.Widths.TryGetValue(cc, out double w) ? w * 7 + 8 : 108)
    };
    g.Columns.Add(col);
   }
   g.FrozenColumnCount = Book.Sheet.FreezeColumn ? 1 : 0;
  }
  grid.HeadersVisibility = Book.Sheet.FreezeRow ? DataGridHeadersVisibility.Row : DataGridHeadersVisibility.All;
  frozen.Visibility = Book.Sheet.FreezeRow ? Visibility.Visible : Visibility.Collapsed;
  grid.ItemsSource = new Rows(this, Book.Sheet.FreezeRow ? 1 : 0, Address.Rows - (Book.Sheet.FreezeRow ? 1 : 0));
  frozen.ItemsSource = new Rows(this, 0, 1);
  activeRow = 0;
  activeCol = 0;
  UpdateBar();
 }

 void Selection(DataGrid d) {
  if (d.CurrentItem is RowView r && d.CurrentColumn != null) {
   activeRow = r.Row;
   activeCol = d.CurrentColumn.DisplayIndex;
   UpdateBar();
  }
 }

 void UpdateBar() {
  coordinate.Text = Address.Make(activeRow, activeCol);
  if (!bar.IsKeyboardFocusWithin) bar.Text = Book.Sheet.Get(coordinate.Text);
 }

 public void Refresh() {
  if (updating) return;
  updating = true;
  try {
   engine.Clear();
   grid.Items.Refresh();
   if (frozen.Visibility == Visibility.Visible) frozen.Items.Refresh();
   UpdateBar();
  } catch (InvalidOperationException) {
  } finally {
   updating = false;
  }
 }

 void Remember() {
  undo.Push(Serial.Clone(Book));
  if (undo.Count > 30) {
   var recent = undo.Take(30).Reverse().ToArray();
   undo.Clear();
   foreach (var x in recent) undo.Push(x);
  }
  redo.Clear();
 }

 public void Change(string addr, string text) {
  if (Book.Sheet.Get(addr) == text) return;
  var old = Serial.Clone(Book);
  Book.Sheet.Set(addr, text);
  undo.Push(old);
  redo.Clear();
  engine.Clear();
  Changed?.Invoke();
 }

 public void Undo() {
  if (undo.Count == 0) return;
  redo.Push(Book);
  Book = undo.Pop();
  BindTabs();
  Bind();
  Changed?.Invoke();
 }

 public void Redo() {
  if (redo.Count == 0) return;
  undo.Push(Book);
  Book = redo.Pop();
  BindTabs();
  Bind();
  Changed?.Invoke();
 }

 public string Selected => Address.Make(activeRow, activeCol);

 public CellRange SelectionRange() {
  var points = grid.SelectedCells
   .Where(c => c.Item is RowView && c.Column != null)
   .Select(c => (((RowView)c.Item).Row, c.Column.DisplayIndex))
   .ToList();
  if (points.Count == 0) return new(Selected, Selected);
  return new(Address.Make(points.Min(p => p.Item1), points.Min(p => p.Item2)), Address.Make(points.Max(p => p.Item1), points.Max(p => p.Item2)));
 }

 public void ApplyCellStyle(Func<CellStyle, CellStyle> apply) {
  var range = SelectionRange();
  var list = range.Addresses().ToArray();
  Remember();
  foreach (var a in list) Book.Sheet.Styles[a] = apply(Book.Sheet.Styles.GetValueOrDefault(a, new()));
  Refresh();
  Changed?.Invoke();
 }

 public void Freeze(bool row, bool column) {
  Remember();
  Book.Sheet.FreezeRow = row;
  Book.Sheet.FreezeColumn = column;
  Bind();
  Changed?.Invoke();
 }

 public void NewSheet() {
  Remember();
  if (Book.Sheets.Count >= 100) throw new InvalidOperationException(Loc.T("error.sheet_too_many"));
  int i = 1;
  string candidate;
  do {
   candidate = Loc.F("sheet.default_sheet_name", i++);
  } while (Book.Sheets.Any(s => s.Name.Equals(candidate, StringComparison.OrdinalIgnoreCase)));
  Book.Sheets.Add(new() { Name = candidate });
  Book.Active = Book.Sheets.Count - 1;
  BindTabs();
  Bind();
  Changed?.Invoke();
 }

 public void Rename(string n) {
  if (string.IsNullOrWhiteSpace(n) || n.Length > 31 || n.IndexOfAny("[]:*?/\\".ToCharArray()) >= 0 || Book.Sheets.Any(s => s != Book.Sheet && s.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) {
   throw new ArgumentException(Loc.T("error.sheet_invalid_name"));
  }
  if (Book.Sheets.SelectMany(s => s.Cells.Values).Any(v => v.StartsWith('=') && v.Contains(Book.Sheet.Name + "!", StringComparison.OrdinalIgnoreCase) || v.StartsWith('=') && v.Contains("'" + Book.Sheet.Name.Replace("'", "''") + "'!", StringComparison.OrdinalIgnoreCase))) {
   throw new InvalidOperationException(Loc.T("error.sheet_rename_cross_ref"));
  }
  Remember();
  Book.Sheet.Name = n;
  BindTabs();
  Changed?.Invoke();
 }

 public void DeleteSheet() {
  if (Book.Sheets.Count <= 1) throw new InvalidOperationException(Loc.T("error.sheet_keep_one"));
  if (Book.Sheets.SelectMany(s => s.Cells.Values).Any(v => v.StartsWith('=') && v.Contains('!'))) {
   throw new InvalidOperationException(Loc.T("error.sheet_delete_cross_ref"));
  }
  Remember();
  Book.Sheets.RemoveAt(Book.Active);
  Book.Active = Math.Max(0, Book.Active - 1);
  BindTabs();
  Bind();
  Changed?.Invoke();
 }

 public void Validation(string[] items) {
  var r = SelectionRange();
  if (items.Length == 0 || string.Join(",", items).Length > 255 || items.Any(x => x.Contains(',') || x.Contains('"'))) {
   throw new ArgumentException(Loc.T("error.validation_list_invalid"));
  }
  Remember();
  Book.Sheet.Validations.Add(new(r, "list", Items: items));
  Changed?.Invoke();
 }

 public void NumericValidation(double min, double max) {
  if (min > max) throw new ArgumentException(Loc.T("error.validation_range_invalid"));
  Remember();
  Book.Sheet.Validations.Add(new(SelectionRange(), "decimal", min, max));
  Changed?.Invoke();
 }

 public void Condition(double value, string fill) {
  Remember();
  Book.Sheet.Rules.Add(new(SelectionRange(), "greaterThan", value, fill.TrimStart('#')));
  Refresh();
  Changed?.Invoke();
 }

 public void Copy() {
  var r = SelectionRange().Bounds();
  if ((long)(r.r2 - r.r1 + 1) * (r.c2 - r.c1 + 1) > 50000) throw new InvalidOperationException(Loc.T("error.range_too_large"));
  var rows = new List<string>();
  for (int i = r.r1; i <= r.r2; i++) {
   rows.Add(string.Join('\t', Enumerable.Range(r.c1, r.c2 - r.c1 + 1).Select(c => Book.Sheet.Get(Address.Make(i, c)))));
  }
  Clipboard.SetText(string.Join("\r\n", rows));
 }

 public void Paste() {
  if (!Clipboard.ContainsText()) return;
  string text = Clipboard.GetText();
  if (text.Length > 4 * 1024 * 1024) throw new InvalidDataException(Loc.T("error.paste_too_large"));
  var rows = text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
  var copy = Serial.Clone(Book);
  int count = 0;
  for (int i = 0; i < rows.Length; i++) {
   var vals = rows[i].Split('\t');
   for (int j = 0; j < vals.Length; j++) {
    if (++count > 50000) throw new InvalidDataException(Loc.T("error.range_too_large"));
    copy.Sheet.Set(Address.Make(activeRow + i, activeCol + j), vals[j]);
   }
  }
  Remember();
  Book = copy;
  Bind();
  Changed?.Invoke();
 }

 public void ClearRange() {
  var copy = Serial.Clone(Book);
  foreach (var a in SelectionRange().Addresses()) copy.Sheet.Set(a, "");
  Remember();
  Book = copy;
  Bind();
  Changed?.Invoke();
 }

 public void SortSelected() {
  var r = SelectionRange().Bounds();
  if (Book.Sheet.Merges.Any() || Book.Sheet.Validations.Any() || Book.Sheet.Rules.Any() || Book.Sheet.Cells.Values.Any(v => v.StartsWith('='))) {
   throw new InvalidOperationException(Loc.T("error.sort_unsupported"));
  }
  var vals = Enumerable.Range(r.r1, r.r2 - r.r1 + 1)
   .Select(i => Enumerable.Range(r.c1, r.c2 - r.c1 + 1).Select(j => Book.Sheet.Get(Address.Make(i, j))).ToArray())
   .OrderBy(x => x[0], StringComparer.CurrentCultureIgnoreCase)
   .ToArray();
  Remember();
  for (int i = 0; i < vals.Length; i++) {
   for (int j = 0; j < vals[i].Length; j++) {
    Book.Sheet.Set(Address.Make(r.r1 + i, r.c1 + j), vals[i][j]);
   }
  }
  Refresh();
  Changed?.Invoke();
 }

 public void Chart(string title) {
  var r = SelectionRange();
  Remember();
  Book.Sheet.Charts.Add(new(title, "bar", r));
  Changed?.Invoke();
  var values = r.Addresses().Select(a => (a, v: engine.Calculate(a))).Where(x => x.v is double).Take(100).ToList();
  var panel = new StackPanel { Margin = new Thickness(15) };
  if (values.Count == 0) {
   panel.Children.Add(new TextBlock { Text = Loc.T("sheet.chart_empty"), TextWrapping = TextWrapping.Wrap });
  } else {
   double max = Math.Max(1, values.Select(v => Math.Abs((double)v.v!)).DefaultIfEmpty(1).Max());
   foreach (var (a, v) in values) {
    var row = new StackPanel { Orientation = Orientation.Horizontal };
    row.Children.Add(new TextBlock { Text = a, Width = 75 });
    row.Children.Add(new Border { Background = Visuals.Brush("237B73"), Width = Math.Abs((double)v!) / max * 300, Height = 18, Margin = new Thickness(2) });
    row.Children.Add(new TextBlock { Text = Convert.ToString(v, CultureInfo.InvariantCulture) ?? "", Margin = new Thickness(5, 0, 0, 0) });
    panel.Children.Add(row);
   }
  }
  new Window {
   Title = title,
   Width = 540,
   Height = 480,
   FontFamily = new FontFamily(Loc.UiFontFamilyName),
   Content = new ScrollViewer { Content = panel },
   Owner = Window.GetWindow(this),
   WindowStartupLocation = WindowStartupLocation.CenterOwner
  }.ShowDialog();
 }

 void SheetKey(object s, KeyEventArgs e) {
  if (Keyboard.FocusedElement is TextBox) return;
  if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) {
   if (e.Key == Key.C) {
    try { Copy(); } catch (Exception ex) { MessageBox.Show(Loc.LocalizeError(ex), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning); }
    e.Handled = true;
   } else if (e.Key == Key.V) {
    try { Paste(); } catch (Exception ex) { MessageBox.Show(Loc.LocalizeError(ex), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning); }
    e.Handled = true;
   } else if (e.Key == Key.Z) {
    Undo();
    e.Handled = true;
   } else if (e.Key == Key.Y) {
    Redo();
    e.Handled = true;
   }
  } else if (e.Key == Key.Delete) {
   ClearRange();
   e.Handled = true;
  }
 }

 sealed class Rows(SheetEditor owner, int first, int count) : IList {
  public int Count => count;
  public bool IsReadOnly => true;
  public bool IsFixedSize => true;
  public bool IsSynchronized => false;
  public object SyncRoot => this;
  readonly Dictionary<int, WeakReference<RowView>> rows = [];

  public object? this[int i] {
   get {
    if (i < 0 || i >= count) throw new ArgumentOutOfRangeException(nameof(i));
    if (rows.TryGetValue(i, out var w) && w.TryGetTarget(out var r)) return r;
    r = new(owner, first + i);
    rows[i] = new(r);
    return r;
   }
   set => throw new NotSupportedException();
  }

  public int Add(object? v) => throw new NotSupportedException();
  public void Clear() => throw new NotSupportedException();
  public bool Contains(object? v) => IndexOf(v) >= 0;
  public int IndexOf(object? v) => v is RowView r && r.Row >= first && r.Row < first + count ? r.Row - first : -1;
  public void Insert(int i, object? v) => throw new NotSupportedException();
  public void Remove(object? v) => throw new NotSupportedException();
  public void RemoveAt(int i) => throw new NotSupportedException();
  public void CopyTo(Array a, int i) { for (int n = 0; n < count; n++) a.SetValue(this[n], i + n); }
  public IEnumerator GetEnumerator() { for (int i = 0; i < count; i++) yield return this[i]!; }
 }

 public sealed class RowView(SheetEditor owner, int row) {
  public int Row => row;
  readonly Dictionary<int, CellView> cells = [];
  public CellView this[int col] => cells.TryGetValue(col, out var value) ? value : cells[col] = new(owner, Address.Make(row, col));
 }

 public sealed class CellView(SheetEditor owner, string address) : INotifyPropertyChanged {
  public event PropertyChangedEventHandler? PropertyChanged;
  CellStyle Style => owner.Book.Sheet.Styles.GetValueOrDefault(address, new());
  public string Raw {
   get => owner.Book.Sheet.Get(address);
   set {
    owner.Change(address, value);
    PropertyChanged?.Invoke(this, new(nameof(Display)));
   }
  }
  public string Display => owner.engine.Display(owner.engine.Calculate(address), Style.Format);
  public Brush Foreground => Visuals.Brush(Style.Color);
  public Brush Background {
   get {
    var val = owner.engine.Calculate(address);
    string fill = Style.Fill;
    if (val is double d) {
     foreach (var rule in owner.Book.Sheet.Rules.Where(r => r.Range.Contains(address) && r.Matches(d))) fill = rule.Fill;
    }
    return fill == "" ? Brushes.White : Visuals.Brush(fill, "#FFFFFF");
   }
  }
  public FontWeight Weight => Style.Bold ? FontWeights.Bold : FontWeights.Normal;
  public FontStyle Italic => Style.Italic ? FontStyles.Italic : FontStyles.Normal;
  public TextAlignment Alignment => Style.Align == "right" ? TextAlignment.Right : Style.Align == "center" ? TextAlignment.Center : TextAlignment.Left;
 }
}
