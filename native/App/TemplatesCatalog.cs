using CHiiKUN.Office.Core;

namespace CHiiKUN.Office;

internal sealed record TemplateSpec(string Id, bool IsDocument, string NameKey);

internal static class TemplatesCatalog {
 public static readonly IReadOnlyList<TemplateSpec> All = [
  new("meeting_minutes", true, "template.meeting_minutes.name"),
  new("weekly_report", true, "template.weekly_report.name"),
  new("work_plan", true, "template.work_plan.name"),
  new("resume", true, "template.resume.name"),
  new("purchase_request", true, "template.purchase_request.name"),
  new("expense_budget", false, "template.expense_budget.name"),
  new("inventory_ledger", false, "template.inventory_ledger.name"),
  new("sales_quote", false, "template.sales_quote.name"),
  new("project_progress", false, "template.project_progress.name"),
  new("attendance_summary", false, "template.attendance_summary.name")
 ];

 public static readonly IReadOnlyList<(string Key, string LabelKey)> NumberFormats = [
  ("general", "numfmt.general"),
  ("number", "numfmt.number"),
  ("integer", "numfmt.integer"),
  ("percent", "numfmt.percent"),
  ("currency", "numfmt.currency"),
  ("date", "numfmt.date"),
  ("thousands", "numfmt.thousands"),
  ("scientific", "numfmt.scientific")
 ];

 public static readonly IReadOnlyList<(string Key, string LabelKey)> PaperSizes = [
  ("A4", "dialog.page_paper_a4"),
  ("A5", "dialog.page_paper_a5"),
  ("Letter", "dialog.page_paper_letter")
 ];

 public static (DocumentModel? Doc, Workbook? Book) Create(string templateId, string? language = null) {
  string lang = language ?? Loc.CurrentLanguage;
  string S(string key) => Loc.T(key, lang);
  string nameKey = "template." + templateId + ".name";

  string[]? docBody = templateId switch {
   "meeting_minutes" => [S("template.meeting_minutes.p1"), S("template.meeting_minutes.p2"), S("template.meeting_minutes.p3"), S("template.meeting_minutes.p4")],
   "weekly_report" => [S("template.weekly_report.p1"), S("template.weekly_report.p2"), S("template.weekly_report.p3"), S("template.weekly_report.p4")],
   "work_plan" => [S("template.work_plan.p1"), S("template.work_plan.p2"), S("template.work_plan.p3")],
   "resume" => [S("template.resume.p1"), S("template.resume.p2"), S("template.resume.p3"), S("template.resume.p4"), S("template.resume.p5")],
   "purchase_request" => [S("template.purchase_request.p1"), S("template.purchase_request.p2"), S("template.purchase_request.p3")],
   _ => null
  };

  if (docBody != null) {
   string title = S(nameKey);
   var d = new DocumentModel {
    Name = title,
    Blocks = [new() { Kind = "h1", Runs = [new() { Text = title, Bold = true, Size = 24 }] }]
   };
   foreach (string text in docBody) {
    d.Blocks.Add(new() { Runs = [new() { Text = text }] });
   }
   return (d, null);
  }

  string[][] rows = templateId switch {
   "expense_budget" => [
    [S("template.expense_budget.c1"), S("template.expense_budget.c2"), S("template.expense_budget.c3"), S("template.expense_budget.c4")],
    [S("template.expense_budget.r1"), "3000", "0", "=B2-C2"],
    [S("template.expense_budget.r2"), "1000", "0", "=B3-C3"],
    [S("template.expense_budget.r3"), "500", "0", "=B4-C4"],
    [S("template.expense_budget.r4"), "=SUM(B2:B4)", "=SUM(C2:C4)", "=B5-C5"]
   ],
   "inventory_ledger" => [
    [S("template.inventory_ledger.c1"), S("template.inventory_ledger.c2"), S("template.inventory_ledger.c3"), S("template.inventory_ledger.c4"), S("template.inventory_ledger.c5")],
    [S("template.inventory_ledger.r1"), "20", "10", "5", "=B2+C2-D2"]
   ],
   "sales_quote" => [
    [S("template.sales_quote.c1"), S("template.sales_quote.c2"), S("template.sales_quote.c3"), S("template.sales_quote.c4")],
    [S("template.sales_quote.r1"), "1", "0", "=B2*C2"]
   ],
   "project_progress" => [
    [S("template.project_progress.c1"), S("template.project_progress.c2"), S("template.project_progress.c3"), S("template.project_progress.c4")],
    [S("template.project_progress.r1"), "", S("template.project_progress.s1"), "0"]
   ],
   "attendance_summary" => [
    [S("template.attendance_summary.c1"), S("template.attendance_summary.c2"), S("template.attendance_summary.c3"), S("template.attendance_summary.c4")],
    [S("template.attendance_summary.r1"), "22", "22", "=B2-C2"]
   ],
   _ => throw new ArgumentException(Loc.T("error.unknown_template", lang))
  };

  string wbName = S(nameKey);
  var w = new Workbook { Name = wbName };
  w.Sheet.Name = wbName;
  w.Sheet.FreezeRow = true;
  for (int r = 0; r < rows.Length; r++) {
   for (int c = 0; c < rows[r].Length; c++) {
    string a = Address.Make(r, c);
    w.Sheet.Set(a, rows[r][c]);
    if (r == 0) w.Sheet.Styles[a] = new() { Bold = true, Fill = "DDEFE9", Align = "center" };
   }
  }
  return (null, w);
 }
}
