using System.Globalization;
using System.Text.RegularExpressions;
using System.Text.Json;
namespace CHiiKUN.Office.Core;
public sealed class DocumentModel {
 public string Name {get;set;}="未命名文档";
 public string Paper {get;set;}="A4"; public bool Landscape {get;set;} public double Margin {get;set;}=72;
 public string Header {get;set;}=""; public string Footer {get;set;}=""; public bool PageNumbers {get;set;}
 public List<DocBlock> Blocks {get;set;}=[new()];
 public string PlainText()=>string.Join("\n",Blocks.Select(b=>b.Kind=="table"?string.Join("\n",b.Rows.Select(r=>string.Join("\t",r.Select(c=>c.PlainText())))):string.Concat(b.Runs.Select(r=>r.Text))));
}
public sealed class DocBlock {
 public string Kind {get;set;}="p"; // p, h1, h2, h3, ol, ul, page, table
 public string Align {get;set;}="left"; public double Before {get;set;} public double After {get;set;}=6;
 public double Left {get;set;} public double Right {get;set;} public double FirstLine {get;set;} public double Line {get;set;}=1.15;
 public List<DocRun> Runs {get;set;}=[]; public List<List<DocCell>> Rows {get;set;}=[];
}
public sealed class DocRun {
 public string Text {get;set;}=""; public string Font {get;set;}="Microsoft YaHei"; public double Size {get;set;}=11;
 public bool Bold {get;set;} public bool Italic {get;set;} public bool Underline {get;set;} public bool Strike {get;set;} public string Vert {get;set;}="";
 public string Color {get;set;}="202636"; public string Background {get;set;}="";
 public byte[]? Image {get;set;} public double Width {get;set;}=144;public double Height {get;set;}=100;public string ImageType {get;set;}="png";
}
public sealed class DocCell {
 public int Span {get;set;}=1; public string Fill {get;set;}=""; public string Border {get;set;}="C6D0DC";
 public List<DocBlock> Blocks {get;set;}=[new()];
 public string PlainText()=>string.Join("\n",Blocks.Select(b=>string.Concat(b.Runs.Select(r=>r.Text))));
}
public sealed class Workbook {
 public string Name {get;set;}="未命名工作簿"; public bool Date1904 {get;set;} public int Active {get;set;}
 public List<Worksheet> Sheets {get;set;}=[new()];
 [System.Text.Json.Serialization.JsonIgnore] public Worksheet Sheet=>Sheets[Math.Clamp(Active,0,Sheets.Count-1)];
}
public sealed class Worksheet {
 public string Name {get;set;}="工作表1";
 public Dictionary<string,string> Cells {get;set;}=new(StringComparer.OrdinalIgnoreCase);
 public Dictionary<string,CellStyle> Styles {get;set;}=new(StringComparer.OrdinalIgnoreCase);
 public Dictionary<int,double> Widths {get;set;}=[];public Dictionary<int,double> Heights {get;set;}=[];
 public List<CellRange> Merges {get;set;}=[];public bool FreezeRow {get;set;} public bool FreezeColumn {get;set;}
 public List<ValidationRule> Validations {get;set;}=[]; public List<ConditionalRule> Rules {get;set;}=[];public List<ChartDefinition> Charts {get;set;}=[];
 public string Get(string address)=>Cells.GetValueOrDefault(address.Replace("$",""),"");
 public void Set(string address,string value) {value??="";if(!Address.TryParse(address,out _,out _))throw new ArgumentOutOfRangeException(nameof(address));address=address.Replace("$","").ToUpperInvariant();if(value.Length>32767)throw new InvalidDataException("单元格文本超过 32767 字符");if(value.Length==0){Cells.Remove(address);return;}if(!Cells.ContainsKey(address)&&Cells.Count>=200000)throw new InvalidDataException("非空单元格达到 200,000 限制");foreach(var rule in Validations.Where(r=>r.Range.Contains(address)))if(!rule.Allows(value))throw new InvalidDataException("不符合数据验证规则");Cells[address]=value;}
}
public sealed record CellStyle {
 public bool Bold {get;init;} public bool Italic {get;init;} public bool Underline {get;init;} public string Font {get;init;}="Microsoft YaHei";
 public double Size {get;init;}=11;public string Color {get;init;}="202636";public string Fill {get;init;}="";public string Format {get;init;}="general";
 public string Align {get;init;}="left";public bool Wrap {get;init;} public string Border {get;init;}="";
}
public sealed record CellRange(string First,string Last) {
 public (int r1,int c1,int r2,int c2) Bounds(){var (r,c)=Address.Parse(First);var (rr,cc)=Address.Parse(Last);return(Math.Min(r,rr),Math.Min(c,cc),Math.Max(r,rr),Math.Max(c,cc));}
 public bool Contains(string a){if(!Address.TryParse(a,out int r,out int c))return false;var b=Bounds();return r>=b.r1&&r<=b.r2&&c>=b.c1&&c<=b.c2;}
 [System.Text.Json.Serialization.JsonIgnore] public string Reference=>First==Last?First:First+":"+Last;
 public IEnumerable<string> Addresses(){var b=Bounds();if((long)(b.r2-b.r1+1)*(b.c2-b.c1+1)>50000)throw new InvalidDataException("单次范围超过 50,000 个单元格");for(int r=b.r1;r<=b.r2;r++)for(int c=b.c1;c<=b.c2;c++)yield return Address.Make(r,c);}
 public static CellRange Parse(string s){var p=s.Replace("$","").Trim().Split(':');if(p.Length is <1 or >2)throw new FormatException("无效范围");return new(p[0].Trim(),(p.Length==1?p[0]:p[1]).Trim());}
}
public sealed record ValidationRule(CellRange Range,string Type,double Min=0,double Max=0,string[]? Items=null) {
 public bool Allows(string v)=>v==""||(Type=="list"?(Items??[]).Contains(v,StringComparer.OrdinalIgnoreCase):!v.StartsWith('=')&&double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out double n)&&double.IsFinite(n)&&n>=Min&&n<=Max);
}
public sealed record ConditionalRule(CellRange Range,string Operator,double Value,string Fill) {
 public bool Matches(double v)=>Operator switch {"greaterThan"=>v>Value,"lessThan"=>v<Value,"equal"=>v==Value,"notEqual"=>v!=Value,"greaterThanOrEqual"=>v>=Value,"lessThanOrEqual"=>v<=Value,_=>false};
}
public sealed record ChartDefinition(string Title,string Type,CellRange Range);
public static partial class Address {
 public const int Rows=20000,Columns=256;
 [GeneratedRegex(@"^\$?([A-Za-z]{1,3})\$?([1-9][0-9]{0,4})$",RegexOptions.CultureInvariant)]private static partial Regex Rx();
 public static bool TryParse(string s,out int r,out int c){r=c=-1;if(string.IsNullOrEmpty(s))return false;var m=Rx().Match(s);if(!m.Success)return false;c=0;foreach(char x in m.Groups[1].Value.ToUpperInvariant())c=c*26+x-'A'+1;c--;r=int.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture)-1;return r>=0&&r<Rows&&c>=0&&c<Columns;}
 public static (int r,int c) Parse(string s)=>TryParse(s,out int r,out int c)?(r,c):throw new FormatException("超出 A1:IV20000 范围");
 public static string Column(int c){if(c<0||c>=Columns)throw new ArgumentOutOfRangeException(nameof(c));string s="";for(c++;c>0;c=(c-1)/26)s=(char)('A'+(c-1)%26)+s;return s;}
 public static string Make(int r,int c){if(r<0||r>=Rows)throw new ArgumentOutOfRangeException(nameof(r));return Column(c)+(r+1).ToString(CultureInfo.InvariantCulture);}
}
public static class Serial { public static readonly JsonSerializerOptions Options=new(){WriteIndented=false,PropertyNameCaseInsensitive=true,MaxDepth=64};public static T Clone<T>(T x)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(x,Options),Options)!; }
