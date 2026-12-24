using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using CHiiKUN.Office.Core;
using WList = System.Windows.Documents.List;

namespace CHiiKUN.Office;

internal static class Visuals {
 public static Brush Brush(string s, string fallback = "#202636") {
  try {
   return (Brush)new BrushConverter().ConvertFromString(s.StartsWith('#') ? s : "#" + s)!;
  } catch {
   return (Brush)new BrushConverter().ConvertFromString(fallback)!;
  }
 }

 public static string Hex(Brush? b, string fallback = "202636") =>
  b is SolidColorBrush sb ? $"{sb.Color.R:X2}{sb.Color.G:X2}{sb.Color.B:X2}" : fallback;

 public static double Dip(double pt) => pt * 4 / 3;
 public static double Pt(double dip) => dip * 3 / 4;

 public static Button Button(string text, Action action) {
  var b = new Button { Content = text, Padding = new Thickness(11, 6, 11, 6), Margin = new Thickness(2), MinHeight = 31 };
  b.Click += (_, _) => {
   try {
    action();
   } catch (Exception ex) {
    MessageBox.Show(Loc.LocalizeError(ex), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
   }
  };
  return b;
 }

 public static string? Ask(Window owner, string caption, string prompt, string initial = "") {
  var w = new Window {
   Owner = owner,
   Title = caption,
   Width = 460,
   SizeToContent = SizeToContent.Height,
   MinHeight = 175,
   FontFamily = owner.FontFamily,
   WindowStartupLocation = WindowStartupLocation.CenterOwner,
   ResizeMode = ResizeMode.NoResize
  };
  var p = new StackPanel { Margin = new Thickness(18) };
  p.Children.Add(new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap });
  var input = new TextBox { Text = initial, Margin = new Thickness(0, 10, 0, 12), Padding = new Thickness(6, 4, 6, 4) };
  p.Children.Add(input);
  var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
  var cancel = new Button { Content = Loc.T("dialog.cancel"), IsCancel = true, MinWidth = 84, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
  var ok = new Button { Content = Loc.T("dialog.ok"), IsDefault = true, MinWidth = 84, Padding = new Thickness(12, 5, 12, 5) };
  ok.Click += (_, _) => w.DialogResult = true;
  buttons.Children.Add(cancel);
  buttons.Children.Add(ok);
  p.Children.Add(buttons);
  w.Content = p;
  w.Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
  return w.ShowDialog() == true ? input.Text : null;
 }

 public static string? Choose(Window owner, string caption, string prompt, IReadOnlyList<(string Key, string Label)> options, string? selectedKey = null) {
  var w = new Window {
   Owner = owner,
   Title = caption,
   Width = 440,
   SizeToContent = SizeToContent.Height,
   MinHeight = 175,
   FontFamily = owner.FontFamily,
   WindowStartupLocation = WindowStartupLocation.CenterOwner,
   ResizeMode = ResizeMode.NoResize
  };
  var p = new StackPanel { Margin = new Thickness(18) };
  p.Children.Add(new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap });
  var combo = new ComboBox { Margin = new Thickness(0, 10, 0, 12), Padding = new Thickness(6, 4, 6, 4) };
  int selectedIndex = 0;
  for (int i = 0; i < options.Count; i++) {
   combo.Items.Add(new ComboBoxItem { Content = options[i].Label, Tag = options[i].Key });
   if (selectedKey != null && options[i].Key.Equals(selectedKey, StringComparison.OrdinalIgnoreCase)) selectedIndex = i;
  }
  if (combo.Items.Count > 0) combo.SelectedIndex = selectedIndex;
  p.Children.Add(combo);
  var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
  var cancel = new Button { Content = Loc.T("dialog.cancel"), IsCancel = true, MinWidth = 84, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
  var ok = new Button { Content = Loc.T("dialog.ok"), IsDefault = true, MinWidth = 84, Padding = new Thickness(12, 5, 12, 5) };
  ok.Click += (_, _) => w.DialogResult = true;
  buttons.Children.Add(cancel);
  buttons.Children.Add(ok);
  p.Children.Add(buttons);
  w.Content = p;
  w.Loaded += (_, _) => combo.Focus();
  return w.ShowDialog() == true && combo.SelectedItem is ComboBoxItem item ? item.Tag as string : null;
 }
}

internal sealed class DocumentEditor : UserControl {
 public RichTextBox Box { get; } = new() {
  AcceptsReturn = true,
  AcceptsTab = true,
  VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
  HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
  BorderThickness = new Thickness(0),
  IsUndoEnabled = true
 };
 public DocumentModel Model { get; private set; }
 public event Action? Changed;
 private bool loading;

 public DocumentEditor(DocumentModel model) {
  Model = model;
  Content = Box;
  LoadModel(model);
  DataObject.AddPastingHandler(Box, (_, e) => {
   if (e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText)) e.FormatToApply = DataFormats.UnicodeText;
   else e.CancelCommand();
  });
  Box.TextChanged += (_, _) => { if (!loading) Changed?.Invoke(); };
 }

 public void LoadModel(DocumentModel model) {
  loading = true;
  try {
   Model = model;
   var f = new FlowDocument {
    FontFamily = new FontFamily("Microsoft YaHei"),
    FontSize = Visuals.Dip(11),
    Foreground = Visuals.Brush("202636"),
    Background = Brushes.White,
    PagePadding = new Thickness(Visuals.Dip(model.Margin)),
    ColumnWidth = double.PositiveInfinity
   };
   var size = model.Paper switch { "A5" => (420d, 595d), "Letter" => (612d, 792d), _ => (595d, 842d) };
   f.PageWidth = Visuals.Dip(model.Landscape ? size.Item2 : size.Item1);
   f.PageHeight = Visuals.Dip(model.Landscape ? size.Item1 : size.Item2);
   WList? last = null;
   string kind = "";
   foreach (var b in model.Blocks) {
    if (b.Kind is "ol" or "ul") {
     if (last == null || kind != b.Kind) {
      last = new WList {
       MarkerStyle = b.Kind == "ol" ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
       Margin = new Thickness(24, 0, 0, 0)
      };
      f.Blocks.Add(last);
      kind = b.Kind;
     }
     last.ListItems.Add(new ListItem(Paragraph(b)));
    } else {
     last = null;
     f.Blocks.Add(Block(b));
    }
   }
   if (f.Blocks.Count == 0) f.Blocks.Add(new Paragraph());
   Box.Document = f;
   Box.Background = Brushes.White;
  } finally {
   loading = false;
  }
 }

 static Paragraph Paragraph(DocBlock b) {
  var p = new Paragraph {
   Tag = b.Kind,
   TextAlignment = b.Align switch {
    "center" => TextAlignment.Center,
    "right" => TextAlignment.Right,
    "justify" => TextAlignment.Justify,
    _ => TextAlignment.Left
   },
   Margin = new Thickness(Visuals.Dip(b.Left), Visuals.Dip(b.Before), Visuals.Dip(b.Right), Visuals.Dip(b.After)),
   TextIndent = Visuals.Dip(b.FirstLine),
   LineHeight = Visuals.Dip(11 * b.Line * 1.25),
   LineStackingStrategy = LineStackingStrategy.MaxHeight
  };
  if (b.Kind == "page") {
   p.BreakPageBefore = true;
   return p;
  }
  foreach (var run in b.Runs) {
   if (run.Image is { Length: > 0 } data) {
    try {
     var bitmap = new BitmapImage();
     bitmap.BeginInit();
     bitmap.CacheOption = BitmapCacheOption.OnLoad;
     bitmap.StreamSource = new MemoryStream(data);
     bitmap.EndInit();
     bitmap.Freeze();
     p.Inlines.Add(new InlineUIContainer(new Image {
      Source = bitmap,
      Width = Visuals.Dip(run.Width),
      Height = Visuals.Dip(run.Height),
      Stretch = Stretch.Uniform,
      Tag = run
     }));
     continue;
    } catch { }
   }
   var r = new Run(run.Text) {
    FontFamily = new FontFamily(run.Font),
    FontSize = Visuals.Dip(run.Size),
    FontWeight = run.Bold ? FontWeights.Bold : FontWeights.Normal,
    FontStyle = run.Italic ? FontStyles.Italic : FontStyles.Normal,
    Foreground = Visuals.Brush(run.Color),
    BaselineAlignment = run.Vert == "superscript" ? BaselineAlignment.Superscript : run.Vert == "subscript" ? BaselineAlignment.Subscript : BaselineAlignment.Baseline
   };
   if (run.Background != "") r.Background = Visuals.Brush(run.Background, "#FFFFFF");
   var decorations = new TextDecorationCollection();
   if (run.Underline) decorations.Add(TextDecorations.Underline[0]);
   if (run.Strike) decorations.Add(TextDecorations.Strikethrough[0]);
   r.TextDecorations = decorations;
   p.Inlines.Add(r);
  }
  return p;
 }

 static Block Block(DocBlock b) {
  if (b.Kind != "table") return Paragraph(b);
  var table = new Table { CellSpacing = 0 };
  int n = Math.Clamp(b.Rows.Select(r => r.Sum(c => c.Span)).DefaultIfEmpty(1).Max(), 1, 100);
  for (int c = 0; c < n; c++) table.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
  var group = new TableRowGroup();
  table.RowGroups.Add(group);
  foreach (var row in b.Rows) {
   var r = new TableRow();
   group.Rows.Add(r);
   foreach (var c in row) {
    var tc = new TableCell {
     ColumnSpan = Math.Clamp(c.Span, 1, 100),
     BorderBrush = Visuals.Brush(c.Border),
     BorderThickness = new Thickness(0.5),
     Padding = new Thickness(4)
    };
    if (c.Fill != "") tc.Background = Visuals.Brush(c.Fill);
    foreach (var child in c.Blocks.Where(x => x.Kind != "table")) tc.Blocks.Add(Paragraph(child));
    if (tc.Blocks.Count == 0) tc.Blocks.Add(new Paragraph());
    r.Cells.Add(tc);
   }
  }
  return table;
 }

 public DocumentModel Snapshot() {
  Model.Blocks = Capture(Box.Document.Blocks).ToList();
  if (Model.Blocks.Count == 0) Model.Blocks.Add(new());
  return Model;
 }

 static IEnumerable<DocBlock> Capture(BlockCollection blocks) {
  foreach (var block in blocks) {
   if (block is Paragraph p) yield return CaptureParagraph(p);
   else if (block is WList list) {
    foreach (var item in list.ListItems) {
     foreach (var b in Capture(item.Blocks)) {
      b.Kind = list.MarkerStyle is TextMarkerStyle.Decimal or TextMarkerStyle.LowerLatin or TextMarkerStyle.UpperLatin ? "ol" : "ul";
      yield return b;
     }
    }
   } else if (block is Table table) {
    var b = new DocBlock { Kind = "table" };
    foreach (var g in table.RowGroups) {
     foreach (var r in g.Rows) {
      b.Rows.Add(r.Cells.Select(c => new DocCell {
       Span = c.ColumnSpan,
       Fill = Visuals.Hex(c.Background, ""),
       Border = Visuals.Hex(c.BorderBrush, "C6D0DC"),
       Blocks = Capture(c.Blocks).ToList()
      }).ToList());
     }
    }
    yield return b;
   } else if (block is Section sec) {
    foreach (var x in Capture(sec.Blocks)) yield return x;
   }
  }
 }

 static DocBlock CaptureParagraph(Paragraph p) {
  var kind = p.Tag as string ?? "p";
  return new DocBlock {
   Kind = p.BreakPageBefore ? "page" : kind,
   Align = p.TextAlignment.ToString().ToLowerInvariant(),
   Left = Visuals.Pt(p.Margin.Left),
   Right = Visuals.Pt(p.Margin.Right),
   Before = Visuals.Pt(p.Margin.Top),
   After = Visuals.Pt(p.Margin.Bottom),
   FirstLine = Visuals.Pt(p.TextIndent),
   Line = double.IsFinite(p.LineHeight) ? Math.Clamp(Visuals.Pt(p.LineHeight) / 13.75, 0.5, 4) : 1.15,
   Runs = CaptureInlines(p.Inlines).ToList()
  };
 }

 static IEnumerable<DocRun> CaptureInlines(InlineCollection inlines) {
  foreach (var inline in inlines) {
   if (inline is Run run) {
    yield return new DocRun {
     Text = run.Text,
     Font = run.FontFamily.Source,
     Size = Visuals.Pt(run.FontSize),
     Bold = run.FontWeight.ToOpenTypeWeight() >= 600,
     Italic = run.FontStyle == FontStyles.Italic,
     Underline = run.TextDecorations.Any(d => d.Location == TextDecorationLocation.Underline),
     Strike = run.TextDecorations.Any(d => d.Location == TextDecorationLocation.Strikethrough),
     Color = Visuals.Hex(run.Foreground),
     Background = Visuals.Hex(run.Background, ""),
     Vert = run.BaselineAlignment == BaselineAlignment.Superscript ? "superscript" : run.BaselineAlignment == BaselineAlignment.Subscript ? "subscript" : ""
    };
   } else if (inline is LineBreak) yield return new DocRun { Text = "\n" };
   else if (inline is Span span) {
    foreach (var r in CaptureInlines(span.Inlines)) yield return r;
   } else if (inline is InlineUIContainer container && container.Child is Image img && img.Tag is DocRun r) yield return r;
  }
 }

 public void Apply(DependencyProperty p, object v) {
  Box.Selection.ApplyPropertyValue(p, v);
  Box.Focus();
  Changed?.Invoke();
 }

 public void Heading(int level) {
  if (Box.Selection.Start.Paragraph is Paragraph p) {
   p.Tag = level == 0 ? "p" : "h" + level;
   p.FontSize = Visuals.Dip(level == 0 ? 11 : level == 1 ? 24 : level == 2 ? 18 : 14);
   p.FontWeight = level == 0 ? FontWeights.Normal : FontWeights.Bold;
  }
  Changed?.Invoke();
 }

 public void InsertTable(int rows, int cols) {
  var b = new DocBlock {
   Kind = "table",
   Rows = Enumerable.Range(0, Math.Clamp(rows, 1, 30))
    .Select(_ => Enumerable.Range(0, Math.Clamp(cols, 1, 20)).Select(_ => new DocCell()).ToList())
    .ToList()
  };
  var p = Box.CaretPosition.Paragraph;
  if (p != null && Box.Document.Blocks.Contains(p)) Box.Document.Blocks.InsertAfter(p, Block(b));
  else Box.Document.Blocks.Add(Block(b));
  Changed?.Invoke();
 }

 public void InsertImage(string path) {
  byte[] data = SafeFiles.Read(path, 8 * 1024 * 1024);
  var bitmap = new BitmapImage();
  bitmap.BeginInit();
  bitmap.CacheOption = BitmapCacheOption.OnLoad;
  bitmap.StreamSource = new MemoryStream(data);
  bitmap.EndInit();
  bitmap.Freeze();
  var enc = new PngBitmapEncoder();
  enc.Frames.Add(BitmapFrame.Create(bitmap));
  using var ms = new MemoryStream();
  enc.Save(ms);
  if (ms.Length > 8 * 1024 * 1024) throw new InvalidDataException(Loc.T("error.image_too_large"));
  var w = Math.Min(360, bitmap.PixelWidth * 0.75);
  var h = w * bitmap.PixelHeight / Math.Max(1, bitmap.PixelWidth);
  var r = new DocRun { Image = ms.ToArray(), Width = w, Height = h, ImageType = "png" };
  var img = new Image { Source = bitmap, Width = Visuals.Dip(w), Height = Visuals.Dip(h), Tag = r };
  new InlineUIContainer(img, Box.CaretPosition);
  Changed?.Invoke();
 }

 public bool Find(string text) {
  if (text == "") return false;
  var from = Box.Selection.End;
  foreach (var start in new[] { from, Box.Document.ContentStart }) {
   TextPointer? p = start;
   while (p != null && p.CompareTo(Box.Document.ContentEnd) < 0) {
    if (p.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text) {
     string run = p.GetTextInRun(LogicalDirection.Forward);
     int idx = run.IndexOf(text, StringComparison.CurrentCultureIgnoreCase);
     if (idx >= 0) {
      var a = p.GetPositionAtOffset(idx);
      var b = a?.GetPositionAtOffset(text.Length);
      if (a != null && b != null) {
       Box.Selection.Select(a, b);
       Box.Focus();
       return true;
      }
     }
    }
    p = p.GetNextContextPosition(LogicalDirection.Forward);
   }
  }
  return false;
 }
}
