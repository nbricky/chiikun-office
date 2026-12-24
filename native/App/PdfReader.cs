using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace CHiiKUN.Office;

internal sealed class PdfReader : Window {
 readonly string filePath;
 readonly StackPanel tools = new() { Orientation = Orientation.Horizontal };
 readonly Image image = new() { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Center };
 readonly TextBlock status = new() { Margin = new Thickness(12), VerticalAlignment = VerticalAlignment.Center };

 PdfDocument? pdf;
 uint page;
 double scale = 1;
 bool running;
 string? lastErrorKey;
 string? lastRawError;

 public PdfReader(string path) {
  filePath = path;
  Width = 1050;
  Height = 850;
  MinWidth = 550;
  MinHeight = 450;

  var dock = new DockPanel();
  DockPanel.SetDock(tools, Dock.Top);
  dock.Children.Add(tools);
  dock.Children.Add(new ScrollViewer {
   Content = image,
   VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
   Background = Brushes.Gainsboro
  });
  Content = dock;

  ApplyLocalization();
  Loc.LanguageChanged += OnLanguageChanged;
  Closed += (_, _) => Loc.LanguageChanged -= OnLanguageChanged;

  Loaded += async (_, _) => {
   try {
    var f = new FileInfo(filePath);
    if (f.Length > 100 * 1024 * 1024) {
     lastErrorKey = "pdf.err_too_large";
     throw new IOException(Loc.T("pdf.err_too_large"));
    }
    pdf = await PdfDocument.LoadFromFileAsync(await StorageFile.GetFileFromPathAsync(Path.GetFullPath(filePath)));
    lastErrorKey = null;
    lastRawError = null;
    await Render();
   } catch (Exception e) {
    if (lastErrorKey == null) lastRawError = e.Message;
    UpdateStatus();
   }
  };
 }

 void OnLanguageChanged() {
  if (!Dispatcher.CheckAccess()) {
   Dispatcher.BeginInvoke(new Action(ApplyLocalization));
   return;
  }
  ApplyLocalization();
 }

 void ApplyLocalization() {
  Title = Loc.F("pdf.window_title", Path.GetFileName(filePath));
  FontFamily = new FontFamily(Loc.UiFontFamilyName);
  tools.Children.Clear();
  var actions = new (string Key, Action Handler)[] {
   ("pdf.prev_page", () => { if (page > 0) { page--; _ = Render(); } }),
   ("pdf.next_page", () => { if (pdf != null && page + 1 < pdf.PageCount) { page++; _ = Render(); } }),
   ("pdf.zoom_in", () => { scale = Math.Min(3, scale + 0.25); _ = Render(); }),
   ("pdf.zoom_out", () => { scale = Math.Max(0.5, scale - 0.25); _ = Render(); }),
   ("pdf.fit_window", () => { scale = 1; _ = Render(); }),
   ("pdf.print_current", PrintCurrentPage)
  };
  foreach (var item in actions) tools.Children.Add(Visuals.Button(Loc.T(item.Key), item.Handler));
  tools.Children.Add(status);
  UpdateStatus();
 }

 void PrintCurrentPage() {
  if (image.Source == null) return;
  var p = new PrintDialog();
  if (p.ShowDialog() == true) {
   var printImage = new Image {
    Source = image.Source,
    Width = p.PrintableAreaWidth,
    Height = p.PrintableAreaHeight,
    Stretch = Stretch.Uniform
   };
   printImage.Measure(new Size(p.PrintableAreaWidth, p.PrintableAreaHeight));
   printImage.Arrange(new Rect(0, 0, p.PrintableAreaWidth, p.PrintableAreaHeight));
   p.PrintVisual(printImage, Loc.T("pdf.print_job"));
  }
 }

 void UpdateStatus() {
  if (pdf != null && lastErrorKey == null && lastRawError == null) {
   status.Text = Loc.F("pdf.status", page + 1, pdf.PageCount);
  } else if (lastErrorKey != null) {
   status.Text = Loc.T(lastErrorKey);
  } else if (lastRawError != null) {
   status.Text = Loc.LocalizeMessage(lastRawError);
  }
 }

 async Task Render() {
  if (pdf == null || running) return;
  running = true;
  try {
   using var p = pdf.GetPage(page);
   using var stream = new InMemoryRandomAccessStream();
   uint width = (uint)Math.Clamp((ActualWidth - 85) * scale, 400, 2800);
   await p.RenderToStreamAsync(stream, new PdfPageRenderOptions { DestinationWidth = width });
   if (stream.Size > 35 * 1024 * 1024) {
    lastErrorKey = "pdf.err_page_too_large";
    throw new IOException(Loc.T("pdf.err_page_too_large"));
   }
   using var reader = new DataReader(stream.GetInputStreamAt(0));
   await reader.LoadAsync((uint)stream.Size);
   byte[] data = new byte[(int)stream.Size];
   reader.ReadBytes(data);
   var bm = new BitmapImage();
   bm.BeginInit();
   bm.CacheOption = BitmapCacheOption.OnLoad;
   bm.StreamSource = new MemoryStream(data);
   bm.EndInit();
   bm.Freeze();
   image.Source = bm;
   lastErrorKey = null;
   lastRawError = null;
   UpdateStatus();
  } catch (Exception e) {
   if (lastErrorKey == null) lastRawError = e.Message;
   UpdateStatus();
  } finally {
   running = false;
  }
 }
}
