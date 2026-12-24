using System.Buffers.Binary;
using System.Globalization;
using System.Text;
namespace CHiiKUN.Office.Core;

// Bounded, read-only Compound File Binary and Word 97 / BIFF8 subset.
// Unsupported and encrypted inputs are rejected; never executes macros/objects.
public sealed class CompoundFile {
 const uint End=0xFFFFFFFE,Free=0xFFFFFFFF;readonly byte[] data;readonly int sector,mini,cutoff;
 readonly List<uint> fat=[],minifat=[];readonly byte[] ministream;readonly Dictionary<string,(byte type,uint start,long size)> directory=new(StringComparer.OrdinalIgnoreCase);
 static ushort U16(byte[] b,int i)=>BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(i,2));static uint U32(byte[] b,int i)=>BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i,4));static ulong U64(byte[] b,int i)=>BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(i,8));
 byte[] Sector(uint index){long p=((long)index+1)*sector;if(p<0||p+sector>data.Length)throw new InvalidDataException("OLE 扇区越界");return data.AsSpan((int)p,sector).ToArray();}
 public CompoundFile(byte[] bytes){
  data=bytes;if(bytes.Length<512||bytes.Length>SafeFiles.Limit||!bytes.AsSpan(0,8).SequenceEqual(new byte[]{0xD0,0xCF,0x11,0xE0,0xA1,0xB1,0x1A,0xE1}))throw new InvalidDataException("不是 OLE CFB 文件");
  int major=U16(bytes,26),shift=U16(bytes,30),mshift=U16(bytes,32);if(U16(bytes,28)!=0xfffe||major is not(3 or 4)||shift!=(major==3?9:12)||mshift!=6)throw new InvalidDataException("不支持 CFB 版本");sector=1<<shift;mini=1<<mshift;cutoff=(int)U32(bytes,56);if(cutoff!=4096)throw new InvalidDataException("无效 mini stream cutoff");
  uint count=U32(bytes,44),dirStart=U32(bytes,48),miniStart=U32(bytes,60),miniCount=U32(bytes,64),di=U32(bytes,68),diCount=U32(bytes,72);if(count>bytes.Length/sector||diCount>bytes.Length/sector||miniCount>bytes.Length/sector)throw new InvalidDataException("OLE 扇区数异常");
  var indices=new List<uint>();for(int i=0;i<109;i++){uint id=U32(bytes,76+i*4);if(id!=Free)indices.Add(id);}
  var visited=new HashSet<uint>();for(int i=0;i<diCount;i++){if(!visited.Add(di))throw new InvalidDataException("DIFAT 循环");var block=Sector(di);for(int j=0;j<sector-4;j+=4){var v=U32(block,j);if(v!=Free)indices.Add(v);}di=U32(block,sector-4);}
  if(indices.Count<count)throw new InvalidDataException("FAT 缺失");foreach(var id in indices.Take((int)count)){var block=Sector(id);for(int j=0;j<sector;j+=4)fat.Add(U32(block,j));}
  var dirs=Chain(dirStart,fat,Sector,null,sector);(byte type,uint start,long size) root=default;
  for(int i=0;i+128<=dirs.Length;i+=128){int len=U16(dirs,i+64);byte type=dirs[i+66];if(type==0)continue;if(len<2||len>64||len%2!=0)throw new InvalidDataException("目录损坏");string nm=Encoding.Unicode.GetString(dirs,i,len-2);uint start=U32(dirs,i+116);ulong size=major==3?U32(dirs,i+120):U64(dirs,i+120);if(size>SafeFiles.Limit)throw new InvalidDataException("OLE 流过大");var e=(type,start,(long)size);if(type==5)root=e;else if(type==2&&!directory.TryAdd(nm,e))directory.Remove(nm);}
  if(root.type!=5)throw new InvalidDataException("OLE Root Entry 缺失");
  if(miniCount>0){var b=Chain(miniStart,fat,Sector,(long)miniCount*sector,sector);for(int i=0;i+4<=b.Length;i+=4)minifat.Add(U32(b,i));}
  ministream=Chain(root.start,fat,Sector,root.size,sector);
 }
 static byte[] Chain(uint start,List<uint> links,Func<uint,byte[]> get,long? size,int stride){
  if(size==0)return [];if(size>SafeFiles.Limit)throw new InvalidDataException("OLE 流超过限制");var seen=new HashSet<uint>();using var m=new MemoryStream();uint cur=start;
  while(cur!=End){if(cur>=links.Count||!seen.Add(cur)||m.Length+stride>SafeFiles.Limit)throw new InvalidDataException("OLE 链损坏或循环");m.Write(get(cur));cur=links[(int)cur];if(size.HasValue&&m.Length>=size.Value){if(cur!=End)throw new InvalidDataException("OLE 链长度异常");break;}}
  if(size.HasValue&&m.Length<size.Value)throw new InvalidDataException("OLE 流提前结束");return m.ToArray().AsSpan(0,size.HasValue?(int)size.Value:(int)m.Length).ToArray();
 }
 public byte[]? Stream(string name){if(!directory.TryGetValue(name,out var e))return null;if(e.size<cutoff)return Chain(e.start,minifat,id=>{long off=(long)id*mini;if(off+mini>ministream.Length)throw new InvalidDataException("mini stream 越界");return ministream.AsSpan((int)off,mini).ToArray();},e.size,mini);return Chain(e.start,fat,Sector,e.size,sector);}
}
public static class Legacy {
 static ushort U16(byte[] b,int i)=>BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(i,2));static uint U32(byte[] b,int i)=>BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i,4));static int I32(byte[] b,int i)=>BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(i,4));static double Double(byte[] b,int i)=>BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(b.AsSpan(i,8)));
 static readonly char[] Ansi=['€','\u0081','‚','ƒ','„','…','†','‡','ˆ','‰','Š','‹','Œ','\u008D','Ž','\u008F','\u0090','‘','’','“','”','•','–','—','˜','™','š','›','œ','\u009D','ž','Ÿ'];
 static string Compressed(byte[] b,int start,int n)=>new(b.AsSpan(start,n).ToArray().Select(c=>c is >=128 and <=159?Ansi[c-128]:(char)c).ToArray());
 public static DocumentModel ReadDoc(byte[] bytes,string name){
  var cf=new CompoundFile(bytes);var word=cf.Stream("WordDocument")??throw new InvalidDataException("WordDocument 流缺失");if(word.Length<430||U16(word,0)!=0xA5EC)throw new InvalidDataException("不支持该 Word 二进制格式");
  uint flags=U16(word,10);if((flags&0x8100)!=0)throw new InvalidDataException("不支持加密或混淆 DOC");if(U16(word,2)<0xC1)throw new InvalidDataException("仅支持 Word 97-2003 DOC");
  var table=cf.Stream((flags&0x0200)!=0?"1Table":"0Table")??throw new InvalidDataException("Word table 流缺失");
  int csw=U16(word,32),lw=34+csw*2;if(lw+2>word.Length)throw new InvalidDataException("Word FIB 不完整");
  int cslw=U16(word,lw),rg=lw+2+cslw*4;if(cslw<4||lw+2+4*4>word.Length||rg+2>word.Length)throw new InvalidDataException("Word FIB 不完整");
  int fields=U16(word,rg),fc=rg+2+33*8;if(fields<34||fc+8>word.Length)throw new InvalidDataException("Word FIB 不完整");
  uint offset=U32(word,fc),len=U32(word,fc+4);int charCount=I32(word,lw+2+3*4);if(charCount<0||charCount>8*1024*1024||offset>(uint)table.Length||len>(uint)table.Length-offset)throw new InvalidDataException("Word CLX 范围无效");
  int p=(int)offset,end=(int)(offset+len);while(p<end&&table[p]==1){if(p+3>end)throw new InvalidDataException("CLX PRC 损坏");p+=3+U16(table,p+1);}if(p+5>end||table[p]!=2)throw new InvalidDataException("缺少 Word piece table");int plc=I32(table,p+1);p+=5;if(plc<4||p+(long)plc>end||(plc-4)%12!=0)throw new InvalidDataException("Word piece table 损坏");
  int pieces=(plc-4)/12;var text=new StringBuilder();for(int i=0;i<pieces;i++){int cp=I32(table,p+4*i),next=I32(table,p+4*(i+1));if(cp<0||next<cp||cp>charCount)break;int n=Math.Min(next,charCount)-cp;if(n<0)throw new InvalidDataException("CP 无效");uint raw=U32(table,p+4*(pieces+1)+i*8+2);bool compressed=(raw&0x40000000)!=0;long start=raw&0x3FFFFFFF;if(compressed)start/=2;long required=(long)n*(compressed?1:2);if(start+required>word.Length)throw new InvalidDataException("Word 文本 piece 越界");text.Append(compressed?Compressed(word,(int)start,n):Encoding.Unicode.GetString(word,(int)start,n*2));}
  var d=new DocumentModel{Name=name,Blocks=[]};foreach(string para in text.ToString().Replace('\u0007','\t').Replace('\v','\n').Split('\r')){string clean=SafeFiles.SanitizeXmlText(new(para.Where(c=>c=='\t'||c=='\n'||c=='\f'||!char.IsControl(c)).ToArray()));d.Blocks.Add(new(){Runs=[new(){Text=clean.Replace("\f","\n")} ]});}if(d.Blocks.Count==0)d.Blocks.Add(new());return d;
 }
 sealed record Rec(ushort Id,byte[] Data,int Next);
 static Rec Record(byte[] data,int pos){if(pos<0||pos+4>data.Length)throw new InvalidDataException("BIFF 记录越界");int len=U16(data,pos+2);if(pos+4+len>data.Length)throw new InvalidDataException("BIFF 记录长度无效");return new(U16(data,pos),data.AsSpan(pos+4,len).ToArray(),pos+4+len);}
 sealed class SstReader(List<byte[]> parts){
  int part,pos;byte Byte(){while(part<parts.Count&&pos==parts[part].Length){part++;pos=0;}if(part>=parts.Count)throw new InvalidDataException("SST 截断");return parts[part][pos++];}
  int Word()=>Byte()|Byte()<<8;uint Dword()=>(uint)(Word()|(Word()<<16));void Skip(long n){if(n<0||n>SafeFiles.Limit)throw new InvalidDataException("SST 数据过大");while(n-->0)Byte();}
  public List<string> Read(){uint total=Dword(),unique=Dword();if(unique>200000||total<unique)throw new InvalidDataException("SST 数量过大");var output=new List<string>();for(int k=0;k<unique;k++){int n=Word();int flags=Byte(),runs=(flags&8)!=0?Word():0;uint extra=(flags&4)!=0?Dword():0;bool wide=(flags&1)!=0;var s=new StringBuilder(n);for(int i=0;i<n;i++){if(part<parts.Count&&pos==parts[part].Length){part++;pos=0;wide=(Byte()&1)!=0;}if(part>=parts.Count)throw new InvalidDataException("SST 截断");if(wide&&pos+2>parts[part].Length)throw new InvalidDataException("SST Unicode 字符被拆开");s.Append((char)(wide?Word():Byte()));}Skip(runs*4L+extra);output.Add(s.ToString());}return output;}
 }
 static double RK(uint v){double d=(v&2)!=0?((int)v>>2):BitConverter.Int64BitsToDouble((long)(v&0xFFFFFFFC)<<32);return (v&1)!=0?d/100:d;}
 static string Number(double v)=>double.IsFinite(v)?v.ToString("G17",CultureInfo.InvariantCulture):"#NUM!";
 static string BiffError(byte code)=>code switch{0x00=>"#NULL!",0x07=>"#DIV/0!",0x0F=>"#VALUE!",0x17=>"#REF!",0x1D=>"#NAME?",0x24=>"#NUM!",0x2A=>"#N/A",_=>"#VALUE!"};
 static string EscapeText(string s)=>s.StartsWith('=')||s.StartsWith('\'')?"'"+s:s;

 // Translate a conservative subset of BIFF8 RPN formula tokens; unknown
 // tokens (external links, array/shared formulas, macros, name refs) use cached values.
 static string? FormulaText(byte[] record){
  try{
   if(record.Length<22)return null;int length=U16(record,20),p=22,end=p+length;
   if(length==0||end>record.Length)return null;
   var stack=new Stack<string>();
   string Pop()=>stack.Count>0?stack.Pop():throw new FormatException();
   string Ref(int row,int column){
    int c=column&0xFF;if(row>=Address.Rows||c>=Address.Columns)throw new FormatException();
    return ((column&0x4000)!=0?"":"$")+Address.Column(c)+((column&0x8000)!=0?"":"$")+(row+1).ToString(CultureInfo.InvariantCulture);
   }
   string? Fn(int id)=>id switch{0=>"COUNT",1=>"IF",4=>"SUM",5=>"AVERAGE",6=>"MIN",7=>"MAX",20=>"SQRT",24=>"ABS",25=>"INT",27=>"ROUND",36=>"AND",37=>"OR",38=>"NOT",65=>"DATE",67=>"DAY",68=>"MONTH",69=>"YEAR",_=>null};
   void Func(int id,int n){string name=Fn(id)??throw new FormatException();if(n<1||n>255||stack.Count<n)throw new FormatException();var a=new string[n];for(int i=n-1;i>=0;i--)a[i]=Pop();stack.Push(name+"("+string.Join(",",a)+")");}
   while(p<end){int token=record[p++];int kind=token>=0x20?(token&0x1F)|0x20:token;switch(kind){
    case >=0x03 and <=0x0E:{string[] ops=["+","-","*","/","^","&","<","<=","=",">=",">","<>"];string b=Pop(),a=Pop();stack.Push("("+a+ops[kind-3]+b+")");break;}
    case 0x12:stack.Push("+"+Pop());break;case 0x13:stack.Push("-"+Pop());break;case 0x14:stack.Push("("+Pop()+")%");break;case 0x15:stack.Push("("+Pop()+")");break;
    case 0x1D:if(p>=end)return null;stack.Push(record[p++]!=0?"TRUE":"FALSE");break;
    case 0x1E:if(p+2>end)return null;stack.Push(U16(record,p).ToString(CultureInfo.InvariantCulture));p+=2;break;
    case 0x1F:if(p+8>end)return null;stack.Push(Number(Double(record,p)));p+=8;break;
    case 0x24:if(p+4>end)return null;stack.Push(Ref(U16(record,p),U16(record,p+2)));p+=4;break;
    case 0x25:if(p+8>end)return null;stack.Push(Ref(U16(record,p),U16(record,p+4))+":"+Ref(U16(record,p+2),U16(record,p+6)));p+=8;break;
    case 0x21:if(p+2>end)return null;int id=U16(record,p);p+=2;int n=id switch{20 or 24 or 25 or 38 or 67 or 68 or 69=>1,27=>2,65=>3,_=>0};Func(id,n);break;
    case 0x22:if(p+3>end)return null;int argc=record[p++];int function=U16(record,p);p+=2;Func(function,argc);break;
    case 0x19:if(p+3>end||record[p]!=0x10)return null;p+=3;Func(4,1);break;
    default:return null;
   }}
   return p==end&&stack.Count==1?"="+stack.Pop():null;
  }catch{return null;}
 }
 public static Workbook ReadXls(byte[] bytes,string name){
  var cf=new CompoundFile(bytes);var data=cf.Stream("Workbook")??cf.Stream("Book")??throw new InvalidDataException("Workbook 流缺失");var bof=Record(data,0);if(bof.Id!=0x0809||bof.Data.Length<4||U16(bof.Data,0)!=0x0600)throw new InvalidDataException("仅支持 Excel 97-2003 BIFF8 XLS");
  var bounds=new List<(int Offset,string Name)>();var strings=new List<string>();var xfs=new List<int>();bool date1904=false;int pos=0;
  while(pos<data.Length){var r=Record(data,pos);pos=r.Next;var b=r.Data;if(r.Id==0x000A)break;if(r.Id==0x002F)throw new InvalidDataException("不支持加密 XLS");
   if(r.Id==0x0085&&b.Length>=8){int n=b[6],width=(b[7]&1)!=0?2:1;if(b[5]!=0)continue;if(8+n*width>b.Length)throw new InvalidDataException("工作表名称损坏");bounds.Add((I32(b,0),width==2?Encoding.Unicode.GetString(b,8,n*2):Encoding.Latin1.GetString(b,8,n)));}
   if(r.Id==0x00E0&&b.Length>=4)xfs.Add(U16(b,2));if(r.Id==0x0022&&b.Length>=2)date1904=U16(b,0)!=0;
   if(r.Id==0x00FC){var parts=new List<byte[]>{b};while(pos+4<=data.Length&&U16(data,pos)==0x003C){var c=Record(data,pos);parts.Add(c.Data);pos=c.Next;}strings=new SstReader(parts).Read();}
  }
  if(bounds.Count is <1 or >100)throw new InvalidDataException("XLS 工作表数量无效");var wb=new Workbook{Name=name,Date1904=date1904,Sheets=[]};int cells=0;
  foreach(var sh in bounds){string shName=SafeFiles.SanitizeXmlText(sh.Name);if(string.IsNullOrWhiteSpace(shName))shName="工作表"+(wb.Sheets.Count+1);var s=new Worksheet{Name=shName};wb.Sheets.Add(s);if(sh.Offset<0||sh.Offset+4>data.Length||U16(data,sh.Offset)!=0x0809)throw new InvalidDataException("XLS 工作表偏移无效");pos=sh.Offset;bool formulaString=false;string? previous=null;
   void Put(int row,int col,int xf,string value){if(row>=Address.Rows||col>=Address.Columns)throw new InvalidDataException("XLS 超出 A1:IV20000");value=SafeFiles.SanitizeXmlText(value);if(value.Length>32767)throw new InvalidDataException("XLS 单元格文本过长");if(++cells>200000)throw new InvalidDataException("XLS 数据过多");string a=Address.Make(row,col);if(value!="")s.Cells[a]=value;int fmt=xf<xfs.Count?xfs[xf]:0;string kind=fmt switch{14 or 15 or 16 or 17 or 22=>"date",9 or 10=>"percent",1=>"integer",2=>"number",3 or 4=>"thousands",11=>"scientific",_=>"general"};if(kind!="general")s.Styles[a]=new(){Format=kind};previous=a;}
   while(pos<data.Length){var r=Record(data,pos);pos=r.Next;var b=r.Data;if(r.Id==0x000A)break;if(r.Id==0x0207&&formulaString&&previous!=null&&b.Length>=3){int n=U16(b,0),flags=b[2],width=(flags&1)!=0?2:1,start=3+((flags&8)!=0?2:0)+((flags&4)!=0?4:0);if(start+n*width<=b.Length){string str=SafeFiles.SanitizeXmlText(width==2?Encoding.Unicode.GetString(b,start,n*2):Encoding.Latin1.GetString(b,start,n));if(str.Length>32767)throw new InvalidDataException("XLS 单元格文本过长");s.Cells[previous]="'"+str;}formulaString=false;continue;}if(b.Length<6)continue;int row=U16(b,0),col=U16(b,2),xf=U16(b,4);switch(r.Id){
    case 0x0203 when b.Length>=14:Put(row,col,xf,Number(Double(b,6)));break;
    case 0x027E when b.Length>=10:Put(row,col,xf,Number(RK(U32(b,6))));break;
    case 0x00BD when b.Length>=12:for(int j=4,k=col;j+6<=b.Length-2;j+=6,k++)Put(row,k,U16(b,j),Number(RK(U32(b,j+2))));break;
    case 0x00FD when b.Length>=10:var si=U32(b,6);if(si>=strings.Count)throw new InvalidDataException("SST 索引越界");string txt=strings[(int)si];Put(row,col,xf,EscapeText(txt));break;
    case 0x0205 when b.Length>=8:Put(row,col,xf,b[7]==0?(b[6]!=0?"TRUE":"FALSE"):BiffError(b[6]));break;
    case 0x0006 when b.Length>=14: // Recognized pure formula tokens only; never execute macros.
     string? safe=FormulaText(b);if(safe!=null){Put(row,col,xf,safe);formulaString=false;break;}
     if(b[12]==0xFF&&b[13]==0xFF){formulaString=b[6]==0;Put(row,col,xf,b[6]==1?(b[8]!=0?"TRUE":"FALSE"):b[6]==2?BiffError(b[8]):"");}
     else Put(row,col,xf,Number(Double(b,6)));break;
    case 0x0204 when b.Length>=9:int n=U16(b,6),w=(b[8]&1)!=0?2:1;if(9+n*w<=b.Length){string a=w==2?Encoding.Unicode.GetString(b,9,n*2):Encoding.Latin1.GetString(b,9,n);Put(row,col,xf,EscapeText(a));}break;
   }}
  }return wb;
 }
}
