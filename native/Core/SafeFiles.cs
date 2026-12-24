using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
namespace CHiiKUN.Office.Core;
public sealed record DiskStamp(string Path,long Length,long Ticks,string Digest) {
 public static DiskStamp Read(string path) {
  var f=new FileInfo(path);if(!f.Exists||f.Length>64*1024*1024||f.LinkTarget!=null||f.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("不是受支持的普通本地文件");
  using var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);if(s.Length>64*1024*1024)throw new IOException("不是受支持的普通本地文件");return new(f.FullName,s.Length,f.LastWriteTimeUtc.Ticks,Convert.ToHexString(SHA256.HashData(s)));
 }
 public bool Matches(){try{return this==Read(Path);}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}}
}
public static class SafeFiles {
 public const int Limit=32*1024*1024;
 static bool IsLink(string path){try{var f=new FileInfo(path);return f.LinkTarget!=null||(f.Exists&&f.Attributes.HasFlag(FileAttributes.ReparsePoint));}catch{return false;}}
 internal static string SanitizeXmlText(string? value){
  if(string.IsNullOrEmpty(value))return "";
  bool clean=true;
  for(int i=0;i<value.Length;i++){
   char c=value[i];
   if(c=='\t'||c=='\n'||c=='\r'||(c>=0x20&&c<=0xD7FF)||(c>=0xE000&&c<=0xFFFD))continue;
   if(char.IsHighSurrogate(c)&&i+1<value.Length&&char.IsLowSurrogate(value[i+1])){i++;continue;}
   clean=false;break;
  }
  if(clean)return value;
  var sb=new System.Text.StringBuilder(value.Length);
  for(int i=0;i<value.Length;i++){
   char c=value[i];
   if(c=='\t'||c=='\n'||c=='\r'||(c>=0x20&&c<=0xD7FF)||(c>=0xE000&&c<=0xFFFD)){sb.Append(c);continue;}
   if(char.IsHighSurrogate(c)&&i+1<value.Length&&char.IsLowSurrogate(value[i+1])){sb.Append(c);sb.Append(value[++i]);}
  }
  return sb.ToString();
 }
 public static byte[] Read(string path,int limit=Limit){
  if(limit<=0)throw new ArgumentOutOfRangeException(nameof(limit));
  var f=new FileInfo(path);if(!f.Exists||f.Length>limit||IsLink(path))throw new IOException("文件不存在、不支持链接或超过限制");
  using var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
  using var m=new MemoryStream((int)Math.Min(Math.Max(f.Length,0),limit));
  byte[] buf=new byte[65536];int read;
  while((read=s.Read(buf,0,buf.Length))>0){if(m.Length+read>limit)throw new IOException("文件超过大小限制");m.Write(buf,0,read);}
  return m.ToArray();
 }
 public static DiskStamp Write(string path,byte[] data,DiskStamp? expected=null,bool confirmedOverwrite=false) {
  if(data.Length>64*1024*1024)throw new IOException("文件过大");path=Path.GetFullPath(path);var dir=Path.GetDirectoryName(path);
  if(string.IsNullOrEmpty(dir)||!Directory.Exists(dir))throw new IOException("目标目录不存在");
  if(IsLink(path))throw new IOException("不能覆盖链接文件");
  var cmp=OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
  if(expected is not null&&(!string.Equals(Path.GetFullPath(expected.Path),path,cmp)||!expected.Matches()))throw new IOException("磁盘文件已修改，请另存为");
  if(expected is null&&!confirmedOverwrite&&File.Exists(path))throw new IOException("需要确认覆盖");
  string tmp=Path.Combine(dir,".chiikun-"+Guid.NewGuid().ToString("N")+".tmp");
  try{using(var s=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){s.Write(data);s.Flush(true);}
   if(expected is not null&&!expected.Matches())throw new IOException("文件已在保存过程中发生变化");
   if(IsLink(path))throw new IOException("目标已被替换为链接");
   File.Move(tmp,path,expected is not null||confirmedOverwrite);return DiskStamp.Read(path);
  }finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
 }
}
public sealed class SafePackage:IDisposable {
 private readonly MemoryStream stream;private readonly ZipArchive zip;private readonly Dictionary<string,ZipArchiveEntry> entries=new(StringComparer.OrdinalIgnoreCase);
 public const long UnpackedLimit=64L*1024*1024;
 public IEnumerable<string> Names=>zip.Entries.Select(x=>x.FullName);
 public SafePackage(byte[] bytes){
  if(bytes.Length>SafeFiles.Limit)throw new InvalidDataException("ZIP 包过大");
  stream=new MemoryStream(bytes,false);zip=new ZipArchive(stream,ZipArchiveMode.Read);
  try{long total=0;if(zip.Entries.Count>1500)throw new InvalidDataException("ZIP 条目过多");
   foreach(var e in zip.Entries){string n=e.FullName;if(n.StartsWith('/')||n.Contains('\\')||n.Contains(':')||n.Split('/').Contains("..")||!entries.TryAdd(n,e))throw new InvalidDataException("ZIP 路径或重复条目无效");if(e.Length<0)throw new InvalidDataException("ZIP 解压限制");total+=e.Length;if(total>UnpackedLimit||e.Length>SafeFiles.Limit||(e.Length>1024*1024&&e.Length>Math.Max(e.CompressedLength,1)*250))throw new InvalidDataException("ZIP 解压限制");}
  }catch{zip.Dispose();stream.Dispose();throw;}
 }
 ZipArchiveEntry? Entry(string n)=>zip.GetEntry(n)??entries.GetValueOrDefault(n);
 public bool Has(string n)=>Entry(n)!=null;
 public byte[]? Bytes(string n){var e=Entry(n);if(e==null)return null;using var s=e.Open();using var m=new MemoryStream();byte[] b=new byte[65536];int read;while((read=s.Read(b))>0){if(m.Length+read>SafeFiles.Limit)throw new InvalidDataException("ZIP 解压限制");m.Write(b,0,read);}if(m.Length!=e.Length)throw new InvalidDataException("ZIP 长度不符");return m.ToArray();}
 public XDocument Xml(string n,bool required=true){var b=Bytes(n);if(b==null){if(required)throw new InvalidDataException("缺少 "+n);return new XDocument(new XElement("empty"));}using var stream=new MemoryStream(b);using var r=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=SafeFiles.Limit,MaxCharactersFromEntities=1024,IgnoreComments=true});return XDocument.Load(r,LoadOptions.PreserveWhitespace);}
 public void Dispose(){zip.Dispose();stream.Dispose();}
 public static byte[] Build(Dictionary<string,byte[]> files){using var m=new MemoryStream();using(var z=new ZipArchive(m,ZipArchiveMode.Create,true)){foreach(var (n,b) in files){using var s=z.CreateEntry(n,CompressionLevel.Fastest).Open();s.Write(b);}}var raw=m.ToArray();using var check=new SafePackage(raw);foreach(var n in files.Keys)if(n.EndsWith(".xml")||n.EndsWith(".rels"))check.Xml(n);return raw;}
 public static byte[] Data(XElement e)=>System.Text.Encoding.UTF8.GetBytes(new XDocument(new XDeclaration("1.0","utf-8","yes"),e).ToString(SaveOptions.DisableFormatting));
 public static string? Resolve(string basePart,string? target){if(string.IsNullOrEmpty(target)||target.Contains(':')||target.Contains('\\')||target.StartsWith("//"))return null;var parts=new List<string>();if(!target.StartsWith('/'))parts.AddRange(basePart.Split('/').SkipLast(1));foreach(var p in target.TrimStart('/').Split('/')){if(p==".."&&parts.Count>0)parts.RemoveAt(parts.Count-1);else if(p=="..")return null;else if(p!="."&&p!="")parts.Add(p);}return string.Join('/',parts);}
}
