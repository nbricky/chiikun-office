using System.Globalization;
using System.Text.RegularExpressions;
namespace CHiiKUN.Office.Core;
public sealed class FormulaEngine(Workbook book) {
 static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
 readonly Dictionary<(Worksheet,string),object?> cache=[];
 readonly HashSet<(Worksheet,string)> stack=[];
 static readonly HashSet<string> Errors=["#NULL!","#REF!","#VALUE!","#DIV/0!","#NAME?","#N/A","#NUM!","#CIRC!","#LIMIT!"];
 sealed record RangeValue(List<object?> Values,int Rows,int Cols);
 sealed class CalcException(string error):Exception(error) {}
 static CalcException Err(string e)=>new(e);
 static string Text(object? v)=>v switch {null=>"",bool b=>b?"TRUE":"FALSE",double d=>d.ToString("G15",Inv),_=>Convert.ToString(v,Inv)??""};
 static double Number(object? v){if(v is null||v is string s&&s=="")return 0;if(v is bool b)return b?1:0;if(v is double d)return d;if(v is RangeValue r)return Number(r.Values.FirstOrDefault());if(double.TryParse(Text(v),NumberStyles.Float,Inv,out double n)&&double.IsFinite(n))return n;throw Err("#VALUE!");}
 static bool Bool(object? v)=>v is bool b?b:v is string s&&s.Equals("TRUE",StringComparison.OrdinalIgnoreCase)||Number(v)!=0;
 static bool Numeric(object? v)=>v is double;
 static IEnumerable<object?> Flat(IEnumerable<object?> v)=>v.SelectMany(x=>x is RangeValue r?r.Values.AsEnumerable():new[]{x}.AsEnumerable());
 static object? Scalar(object? v)=>v is RangeValue r?r.Values.FirstOrDefault():v;
 static double Finite(double d)=>double.IsFinite(d)?d:throw Err("#NUM!");
 public void Clear(){cache.Clear();stack.Clear();}
 public object? Calculate(string address,Worksheet? sheet=null){try{return Cell(sheet??book.Sheet,address);}catch(CalcException e){return e.Message;}catch{return "#VALUE!";}}
 object? Cell(Worksheet s,string address) {
  address=address.Replace("$","").ToUpperInvariant();if(!Address.TryParse(address,out _,out _))throw Err("#REF!");
  var key=(s,address);if(cache.TryGetValue(key,out var v)){if(v is string e&&Errors.Contains(e))throw Err(e);return v;}
  if(stack.Count>=256)throw Err("#LIMIT!");if(!stack.Add(key))throw Err("#CIRC!");
  try{var raw=s.Get(address);object? result;if(raw.StartsWith('\''))result=raw[1..];else if(raw.StartsWith('=')){var p=new Parser(raw[1..],this,s);result=Scalar(p.Parse()());}else if(raw=="")result=null;else if(Errors.Contains(raw))throw Err(raw);else if(double.TryParse(raw,NumberStyles.Float,Inv,out double num)&&double.IsFinite(num))result=num;else if(bool.TryParse(raw,out bool b))result=b;else result=raw;cache[key]=result;return result;}
  catch(CalcException e){cache[key]=e.Message;throw;}finally{stack.Remove(key);}
 }
 Worksheet Find(string s)=>book.Sheets.FirstOrDefault(x=>x.Name.Equals(s,StringComparison.OrdinalIgnoreCase))??throw Err("#REF!");
 RangeValue Range(Worksheet s,string a,string b){try{var r=new CellRange(a,b);var bounds=r.Bounds();return new(r.Addresses().Select(x=>Cell(s,x)).ToList(),bounds.r2-bounds.r1+1,bounds.c2-bounds.c1+1);}catch(CalcException){throw;}catch{throw Err("#REF!");}}
 static int Compare(object? a,object? b){a=Scalar(a);b=Scalar(b);if(Numeric(a)&&Numeric(b))return Number(a).CompareTo(Number(b));return string.Compare(Text(a),Text(b),StringComparison.OrdinalIgnoreCase);}
 static bool Criterion(object? value,object? criterion){
  string s=Text(criterion);var m=Regex.Match(s,@"^(<=|>=|<>|=|<|>)(.*)$");string op=m.Success?m.Groups[1].Value:"=",rhs=m.Success?m.Groups[2].Value:s;
  if(double.TryParse(rhs,NumberStyles.Float,Inv,out double d)&&double.IsFinite(d)){
   if(double.TryParse(Text(value),NumberStyles.Float,Inv,out double v)&&double.IsFinite(v))return op switch{">"=>v>d,"<"=>v<d,">="=>v>=d,"<="=>v<=d,"<>"=>v!=d,_=>v==d};
   return op=="<>";
  }
  bool wild=rhs.Contains('*')||rhs.Contains('?');if(wild&&(op=="="||op=="<>")){bool match=Regex.IsMatch(Text(value),"^"+Regex.Escape(rhs).Replace(@"\*",".*").Replace(@"\?",".")+"$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));return op=="="?match:!match;}
  int cmp=string.Compare(Text(value),rhs,StringComparison.OrdinalIgnoreCase);return op switch{">"=>cmp>0,"<"=>cmp<0,">="=>cmp>=0,"<="=>cmp<=0,"<>"=>cmp!=0,_=>cmp==0};
 }
 double DateSerial(DateTime dt)=>book.Date1904?(dt-new DateTime(1904,1,1)).TotalDays:(dt-new DateTime(1899,12,31)).TotalDays+(dt>=new DateTime(1900,3,1)?1:0);
 DateTime Date(double serial){if(!double.IsFinite(serial)||serial<-657434||serial>2958465)throw Err("#NUM!");try{return book.Date1904?new DateTime(1904,1,1).AddDays(serial):new DateTime(1899,12,31).AddDays(serial>=60?serial-1:serial);}catch{throw Err("#NUM!");}}
 public string Display(object? x,string format){
  if(!Numeric(x))return Text(x);double d=Number(x);try{return format switch {"date"=>!book.Date1904&&d>=60&&d<61?"1900-02-29":Date(d).ToString("yyyy-MM-dd",Inv),"percent"=>d.ToString("0.00%",Inv),"currency"=>d.ToString("¥#,##0.00",Inv),"number"=>d.ToString("0.00",Inv),"integer"=>d.ToString("0",Inv),"thousands"=>d.ToString("#,##0.00",Inv),"scientific"=>d.ToString("0.00E+00",Inv),_=>Text(x)};}catch{return Text(x);}
 }
 object? Function(string name,List<Func<object?>> args){
  name=name.ToUpperInvariant().Replace("_XLFN.","");if(name=="IF"){if(args.Count<2||args.Count>3)throw Err("#VALUE!");return Bool(args[0]())?args[1]():args.Count>2?args[2]():false;}
  if(name=="IFERROR"){if(args.Count!=2)throw Err("#VALUE!");try{return args[0]();}catch(CalcException){return args[1]();}}
  var a=args.Select(f=>f()).ToArray();var flat=Flat(a).ToArray();var numeric=flat.Where(Numeric).Select(Number).ToArray();object? At(int i)=>i<a.Length?a[i]:null;double N(int i)=>Number(At(i));string S(int i)=>Text(Scalar(At(i)));int I(int i)=>(int)Math.Clamp(N(i),-200000,200000);
  RangeValue R(int i)=>At(i) as RangeValue??new([At(i)],1,1);double Avg(IEnumerable<double> vals){var v=vals.ToArray();return v.Length==0?throw Err("#DIV/0!"):v.Average();}
  switch(name){
   case "SUM":return numeric.Sum();case "AVERAGE":return Avg(numeric);case "MIN":return numeric.DefaultIfEmpty().Min();case "MAX":return numeric.DefaultIfEmpty().Max();case "COUNT":return (double)numeric.Length;case "COUNTA":return (double)flat.Count(v=>v!=null&&Text(v)!="");case "COUNTBLANK":return (double)flat.Count(v=>v==null||Text(v)=="");case "PRODUCT":return numeric.Length==0?0d:Finite(numeric.Aggregate(1d,(p,n)=>p*n));case "ABS":return Math.Abs(N(0));case "INT":return Math.Floor(N(0));case "PI":return Math.PI;case "SQRT":return Finite(Math.Sqrt(N(0)));case "POWER":return Finite(Math.Pow(N(0),N(1)));case "MOD":return N(1)==0?throw Err("#DIV/0!"):N(0)-N(1)*Math.Floor(N(0)/N(1));
   case "ROUND":case "ROUNDUP":case "ROUNDDOWN":{int places=Math.Clamp(I(1),-15,15);double f=Math.Pow(10,places),v=N(0)*f,scaled=Math.Abs(v),eps=Math.Max(1e-12*scaled,1e-15);double z=name=="ROUND"?Math.Round(v,MidpointRounding.AwayFromZero):name=="ROUNDUP"?(scaled==0?0d:Math.Sign(v)*Math.Ceiling(Math.Max(0d,scaled-eps))):Math.Sign(v)*Math.Floor(scaled+eps);return Finite(z/f);}
   case "AND":return flat.All(Bool);case "OR":return flat.Any(Bool);case "NOT":return !Bool(At(0));case "ISNUMBER":return Numeric(At(0));case "ISTEXT":return At(0)is string;case "ISBLANK":return At(0)==null;
   case "CONCAT":case "CONCATENATE":return string.Concat(flat.Select(Text));case "LEN":return (double)S(0).Length;case "LEFT":return S(0)[..Math.Clamp(a.Length>1?I(1):1,0,S(0).Length)];case "RIGHT":return S(0)[^Math.Clamp(a.Length>1?I(1):1,0,S(0).Length)..];case "MID":{int st=Math.Clamp(I(1)-1,0,S(0).Length);return S(0).Substring(st,Math.Clamp(I(2),0,S(0).Length-st));}
   case "UPPER":return S(0).ToUpperInvariant();case "LOWER":return S(0).ToLowerInvariant();case "TRIM":return Regex.Replace(S(0).Trim()," +"," ");case "EXACT":return S(0)==S(1);case "FIND":case "SEARCH":{int start=Math.Max(0,a.Length>2?I(2)-1:0);if(start>S(1).Length)throw Err("#VALUE!");int p=S(1).IndexOf(S(0),start,name=="FIND"?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase);return p<0?throw Err("#VALUE!"):(double)(p+1);}
   case "SUBSTITUTE":{if(S(1)=="")return S(0);if(a.Length<4)return S(0).Replace(S(1),S(2),StringComparison.Ordinal);int target=I(3),n=0;return Regex.Replace(S(0),Regex.Escape(S(1)),m=>++n==target?S(2):m.Value);}
   case "TODAY":return DateSerial(DateTime.Today);case "NOW":return DateSerial(DateTime.Now);case "DATE":{int y=I(0);if(y>=0&&y<1900)y+=1900;if(y<1900||y>9999)throw Err("#NUM!");if(!book.Date1904&&y==1900&&I(1)==2&&I(2)==29)return 60d;try{return DateSerial(new DateTime(y,1,1).AddMonths(I(1)-1).AddDays(I(2)-1));}catch{throw Err("#NUM!");}}
   case "YEAR":return (double)Date(N(0)).Year;case "MONTH":return (double)Date(N(0)).Month;case "DAY":return !book.Date1904&&Math.Floor(N(0))==60?29d:(double)Date(N(0)).Day;case "HOUR":return (double)Date(N(0)).Hour;case "MINUTE":return (double)Date(N(0)).Minute;case "SECOND":return (double)Date(N(0)).Second;
   case "TEXT":return S(1).ToLowerInvariant() switch {"yyyy-mm-dd"=>Display(At(0),"date"),"0"=>Math.Round(N(0),MidpointRounding.AwayFromZero).ToString("0",Inv),"0.00"=>Display(At(0),"number"),"#,##0.00"=>Display(At(0),"thousands"),"0%"=>N(0).ToString("0%",Inv),"0.00%"=>Display(At(0),"percent"),_=>Text(At(0))};
   case "COUNTIF":case "SUMIF":case "AVERAGEIF":{var r=R(0);var vals=a.Length>2?R(2):r;if(r.Values.Count!=vals.Values.Count)throw Err("#VALUE!");var matched=vals.Values.Where((x,i)=>Criterion(r.Values[i],At(1))).ToArray();return name=="COUNTIF"?(double)matched.Length:name=="SUMIF"?matched.Where(Numeric).Sum(Number):Avg(matched.Where(Numeric).Select(Number));}
   case "COUNTIFS":case "SUMIFS":case "AVERAGEIFS":{int off=name=="COUNTIFS"?0:1;if((a.Length-off)%2!=0||a.Length<=off)throw Err("#VALUE!");var v=R(0);var selected=new List<object?>();for(int i=0;i<v.Values.Count;i++){bool match=true;for(int j=off;j<a.Length;j+=2){var rr=R(j);if(rr.Values.Count!=v.Values.Count)throw Err("#VALUE!");match&=Criterion(rr.Values[i],At(j+1));}if(match)selected.Add(v.Values[i]);}return name=="COUNTIFS"?(double)selected.Count:name=="SUMIFS"?selected.Where(Numeric).Sum(Number):Avg(selected.Where(Numeric).Select(Number));}
   case "SUMPRODUCT":{var r=R(0);double sum=0;for(int i=0;i<r.Values.Count;i++){double p=1;for(int j=0;j<a.Length;j++){var n=R(j);if(n.Values.Count!=r.Values.Count)throw Err("#VALUE!");p*=Numeric(n.Values[i])?Number(n.Values[i]):0;}sum+=p;}return Finite(sum);}
   case "INDEX":{var r=R(0);int row=I(1)-1,col=a.Length>2?I(2)-1:0;if(row<0||row>=r.Rows||col<0||col>=r.Cols)throw Err("#REF!");return r.Values[row*r.Cols+col];}
   case "MATCH":{var r=R(1);int idx=r.Values.FindIndex(x=>Compare(x,At(0))==0);if(idx<0&&a.Length>2&&I(2)!=0){for(int i=0;i<r.Values.Count;i++)if(I(2)>0?Compare(r.Values[i],At(0))<=0:Compare(r.Values[i],At(0))>=0)idx=i;}return idx<0?throw Err("#N/A"):(double)(idx+1);}
   case "XLOOKUP":{var k=R(1);var v=R(2);if(k.Values.Count!=v.Values.Count)throw Err("#VALUE!");bool rev=a.Length>5&&I(5)==-1;int idx=rev?k.Values.FindLastIndex(x=>Compare(x,At(0))==0):k.Values.FindIndex(x=>Compare(x,At(0))==0);return idx<0?a.Length>3?At(3):throw Err("#N/A"):v.Values[idx];}
   case "VLOOKUP":case "HLOOKUP":{var r=R(1);bool vert=name=="VLOOKUP";int n=I(2)-1,limit=vert?r.Rows:r.Cols;if(n<0||n>=(vert?r.Cols:r.Rows))throw Err("#REF!");int idx=-1;for(int i=0;i<limit;i++){var value=r.Values[vert?i*r.Cols:i];int c=Compare(value,At(0));if(c==0){idx=i;break;}if((a.Length<4||Bool(At(3)))&&value!=null&&c<=0)idx=i;}return idx<0?throw Err("#N/A"):r.Values[vert?idx*r.Cols+n:n*r.Cols+idx];}
   default:throw Err("#NAME?");
  }
 }
 sealed class Parser(string input,FormulaEngine engine,Worksheet sheet){
  int pos,depth;char Ch=>pos<input.Length?input[pos]:'\0';void Space(){while(char.IsWhiteSpace(Ch))pos++;}bool Match(string s){Space();if(!input.AsSpan(pos).StartsWith(s.AsSpan(),StringComparison.Ordinal))return false;pos+=s.Length;return true;}void Need(string s){if(!Match(s))throw Err("#VALUE!");}
  string Identifier(){Space();int p=pos;while(char.IsLetterOrDigit(Ch)||Ch is '_' or '.' or '$'||Ch>127&&!char.IsWhiteSpace(Ch))pos++;if(p==pos)throw Err("#VALUE!");return input[p..pos];}
  string Quoted(char delimiter){Need(delimiter.ToString());var s=new System.Text.StringBuilder();while(Ch!='\0'){char c=Ch;pos++;if(c==delimiter){if(Ch==delimiter){s.Append(c);pos++;continue;}return s.ToString();}s.Append(c);}throw Err("#VALUE!");}
  public Func<object?> Parse(){if(input.Length>16384)throw Err("#LIMIT!");var f=Expr();Space();if(pos!=input.Length)throw Err("#VALUE!");return f;}
  Func<object?> Expr(int min=0){if(++depth>100)throw Err("#LIMIT!");try{var left=Primary();while(true){Space();string op=new[]{"<>",">=","<=","=","<",">","&","+","-","*","/","^"}.FirstOrDefault(x=>input.AsSpan(pos).StartsWith(x.AsSpan(),StringComparison.Ordinal))??"";int p=op switch{"=" or "<>" or "<" or ">" or "<=" or ">="=>1,"&"=>2,"+" or "-"=>3,"*" or "/"=>4,"^"=>5,_=>-1};if(p<min)break;pos+=op.Length;var l=left;var r=Expr(p+(op=="^"?0:1));left=()=>{var a=Scalar(l());var b=Scalar(r());return op switch{"="=>Compare(a,b)==0,"<>"=>Compare(a,b)!=0,"<"=>Compare(a,b)<0,">"=>Compare(a,b)>0,"<="=>Compare(a,b)<=0,">="=>Compare(a,b)>=0,"&"=>Text(a)+Text(b),"+"=>Finite(Number(a)+Number(b)),"-"=>Finite(Number(a)-Number(b)),"*"=>Finite(Number(a)*Number(b)),"/"=>Number(b)==0?throw Err("#DIV/0!"):Finite(Number(a)/Number(b)),"^"=>Finite(Math.Pow(Number(a),Number(b))),_=>throw Err("#VALUE!")};};}return left;}finally{depth--;}}
  Func<object?> Primary(){Space();if(Match("+"))return Expr(5);if(Match("-")){var f=Expr(5);return()=>-Number(f());}Func<object?> result;
   if(Match("(")){result=Expr();Need(")");}
   else if(Ch=='"'){var s=Quoted('"');result=()=>s;}
   else if(Ch=='#'){string? err=new[]{"#VALUE!","#DIV/0!","#LIMIT!","#NULL!","#NAME?","#CIRC!","#REF!","#NUM!","#N/A"}.FirstOrDefault(e=>input.AsSpan(pos).StartsWith(e.AsSpan(),StringComparison.OrdinalIgnoreCase));if(err==null)throw Err("#VALUE!");pos+=err.Length;string code=err.ToUpperInvariant();result=()=>throw Err(code);}
   else if(char.IsAsciiDigit(Ch)||Ch=='.'){var m=Regex.Match(input[pos..],@"^(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?");if(!m.Success)throw Err("#VALUE!");pos+=m.Length;double d=double.Parse(m.Value,Inv);result=()=>Finite(d);}
   else {bool quoted=Ch=='\'';string token=quoted?Quoted('\''):Identifier();if(!quoted&&Match("(")){var args=new List<Func<object?>>();if(!Match(")")){do{args.Add(Expr());}while(Match(",")||Match(";"));Need(")");}result=()=>engine.Function(token,args);}
    else if(!quoted&&(token.Equals("TRUE",StringComparison.OrdinalIgnoreCase)||token.Equals("FALSE",StringComparison.OrdinalIgnoreCase)))result=()=>token.Equals("TRUE",StringComparison.OrdinalIgnoreCase);
    else{Worksheet target=sheet;string addr=token;if(Match("!")){target=engine.Find(token);addr=Identifier();}if(!Address.TryParse(addr,out _,out _))throw Err("#NAME?");if(Match(":")){string end=Identifier();result=()=>engine.Range(target,addr,end);}else result=()=>engine.Cell(target,addr);}}
   while(Match("%")){var old=result;result=()=>Number(old())/100;}return result;
  }
 }
}
