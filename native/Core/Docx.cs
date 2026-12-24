using System.Globalization;
using System.Xml.Linq;
namespace CHiiKUN.Office.Core;
public static class Docx {
 static readonly XNamespace W="http://schemas.openxmlformats.org/wordprocessingml/2006/main",R="http://schemas.openxmlformats.org/officeDocument/2006/relationships",PRS="http://schemas.openxmlformats.org/package/2006/relationships",CT="http://schemas.openxmlformats.org/package/2006/content-types",A="http://schemas.openxmlformats.org/drawingml/2006/main",WP="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing",PIC="http://schemas.openxmlformats.org/drawingml/2006/picture";
 static XAttribute At(string key,object value)=>new(W+key,value);
 static string? V(XElement? e,string key="val")=>(string?)e?.Attribute(W+key);
 static double Num(string? s,double d=0)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out double v)&&double.IsFinite(v)?v:d;
 static int Tw(double p)=> (int)Math.Round(Math.Clamp(p,-1000,1000)*20);static int Half(double p)=>(int)Math.Round(Math.Clamp(p,4,144)*2);
 static string HexOrEmpty(string? s){s=s?.TrimStart('#');return s is {Length:6}&&s.All(Uri.IsHexDigit)?s.ToUpperInvariant():"";}
 static string Hex(string? s){string h=HexOrEmpty(s);return h!=""?h:"202636";}
 static bool On(XElement? e)=>e!=null&&V(e) is not ("0" or "false" or "False" or "FALSE");
 static XElement E(string name,params object?[] parts)=>new(W+name,parts);
 static XElement Val(string name,object v)=>E(name,At("val",v));
 static XElement Rel(string id,string type,string target)=>new(PRS+"Relationship",new XAttribute("Id",id),new XAttribute("Type",R.NamespaceName+"/"+type),new XAttribute("Target",target));
 static XElement Override(string name,string type)=>new(CT+"Override",new XAttribute("PartName","/"+name),new XAttribute("ContentType",type));
 static XElement Def(string ext,string type)=>new(CT+"Default",new XAttribute("Extension",ext),new XAttribute("ContentType",type));
 public static byte[] Write(DocumentModel doc) {
  var files=new Dictionary<string,byte[]>();var rels=new List<XElement>();var types=new List<XElement>{Def("rels","application/vnd.openxmlformats-package.relationships+xml"),Def("xml","application/xml"),Def("png","image/png"),Def("jpg","image/jpeg"),Def("gif","image/gif"),Override("word/document.xml","application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"),Override("word/numbering.xml","application/vnd.openxmlformats-officedocument.wordprocessingml.numbering+xml")};int imageId=0;
  XElement Run(DocRun r) {
   if(r.Image is {Length:>0} bytes){
    if(bytes.Length>8*1024*1024)throw new InvalidDataException("图片过大");
    string ext=r.ImageType is "jpg" or "gif"?r.ImageType:"png",id="rImg"+(++imageId),name="media/image"+imageId+"."+ext;
    files["word/"+name]=bytes;rels.Add(Rel(id,"image",name));
    long cx=(long)(Math.Clamp(r.Width,1,720)*12700),cy=(long)(Math.Clamp(r.Height,1,720)*12700);
    var picture=new XElement(PIC+"pic",
     new XElement(PIC+"nvPicPr",new XElement(PIC+"cNvPr",new XAttribute("id",0),new XAttribute("name",name)),new XElement(PIC+"cNvPicPr")),
     new XElement(PIC+"blipFill",new XElement(A+"blip",new XAttribute(R+"embed",id)),new XElement(A+"stretch",new XElement(A+"fillRect"))),
     new XElement(PIC+"spPr",new XElement(A+"xfrm",new XElement(A+"off",new XAttribute("x",0),new XAttribute("y",0)),new XElement(A+"ext",new XAttribute("cx",cx),new XAttribute("cy",cy))),new XElement(A+"prstGeom",new XAttribute("prst","rect"),new XElement(A+"avLst"))));
    var graphic=new XElement(A+"graphic",new XElement(A+"graphicData",new XAttribute("uri",PIC.NamespaceName),picture));
    return E("r",E("drawing",new XElement(WP+"inline",new XElement(WP+"extent",new XAttribute("cx",cx),new XAttribute("cy",cy)),new XElement(WP+"docPr",new XAttribute("id",imageId),new XAttribute("name","Image "+imageId)),graphic)));
   }
   string font=SafeFiles.SanitizeXmlText(string.IsNullOrWhiteSpace(r.Font)?"Microsoft YaHei":r.Font),bg=HexOrEmpty(r.Background);
   var rp=E("rPr",E("rFonts",At("ascii",font),At("hAnsi",font),At("eastAsia",font)),r.Bold?E("b"):null,r.Italic?E("i"):null,r.Underline?Val("u","single"):null,r.Strike?E("strike"):null,Val("color",Hex(r.Color)),Val("sz",Half(r.Size)),bg!=""?E("shd",At("fill",bg),At("val","clear")):null,r.Vert is "superscript" or "subscript"?Val("vertAlign",r.Vert):null);
   var result=E("r",rp);var lines=SafeFiles.SanitizeXmlText(r.Text).Replace("\r\n","\n").Replace('\r','\n').Split('\n');for(int i=0;i<lines.Length;i++){if(i>0)result.Add(E("br"));result.Add(E("t",new XAttribute(XNamespace.Xml+"space","preserve"),lines[i]));}return result;
  }
  XElement Block(DocBlock b){
   if(b.Kind=="page")return E("p",E("r",E("br",At("type","page"))));
   if(b.Kind=="table"){
    var safeRows=b.Rows.Where(row=>row.Count>0).ToList();if(safeRows.Count==0)safeRows.Add([new()]);
    int cols=Math.Max(1,safeRows.Select(row=>row.Sum(c=>Math.Clamp(c.Span,1,100))).DefaultIfEmpty(1).Max());
    return E("tbl",E("tblPr",E("tblW",At("w",0),At("type","auto")),E("tblBorders",new[]{"top","left","bottom","right","insideH","insideV"}.Select(k=>E(k,At("val","single"),At("sz",4),At("color","C6D0DC"))))),E("tblGrid",Enumerable.Range(0,cols).Select(_=>E("gridCol",At("w",1500)))),safeRows.Select(row=>E("tr",row.Select(c=>{string fill=HexOrEmpty(c.Fill);var cellBlocks=c.Blocks.Where(x=>x.Kind!="table").Select(Block).ToList();if(cellBlocks.Count==0)cellBlocks.Add(E("p"));return E("tc",E("tcPr",c.Span>1?E("gridSpan",At("val",Math.Clamp(c.Span,1,100))):null,fill!=""?E("shd",At("fill",fill),At("val","clear")):null),cellBlocks);}))));
   }
   var pr=E("pPr",b.Kind is "h1" or "h2" or "h3"?E("outlineLvl",At("val",int.Parse(b.Kind[1..])-1)):null,b.Kind is "ol" or "ul"?E("numPr",Val("ilvl",0),Val("numId",b.Kind=="ol"?1:2)):null,E("spacing",At("before",Math.Max(0,Tw(b.Before))),At("after",Math.Max(0,Tw(b.After))),At("line",(int)(Math.Clamp(b.Line,0.5,4)*240)),At("lineRule","auto")),E("ind",At("left",Math.Max(0,Tw(b.Left))),At("right",Math.Max(0,Tw(b.Right))),At("firstLine",Math.Max(0,Tw(b.FirstLine)))),Val("jc",b.Align=="justify"?"both":b.Align is "center" or "right"?b.Align:"left"));
   return E("p",pr,b.Runs.Select(Run));
  }
  var body=E("body",doc.Blocks.Select(Block));
  var size=doc.Paper switch{"A5"=>(8391,11906),"Letter"=>(12240,15840),_=>(11906,16838)};if(doc.Landscape)size=(size.Item2,size.Item1);
  var sect=E("sectPr");
  void HeaderFooter(bool header,string text,bool numbered){
   text=SafeFiles.SanitizeXmlText(text);
   if(text==""&&!numbered)return;string kind=header?"header":"footer",id=header?"rHeader":"rFooter",path="word/"+kind+"1.xml";
   var p=E("p",E("r",E("t",new XAttribute(XNamespace.Xml+"space","preserve"),text)));if(numbered)p.Add(E("fldSimple",At("instr"," PAGE "),E("r",E("t","1"))));
   files[path]=SafePackage.Data(E(header?"hdr":"ftr",p));rels.Add(Rel(id,kind,kind+"1.xml"));types.Add(Override(path,"application/vnd.openxmlformats-officedocument.wordprocessingml."+kind+"+xml"));sect.Add(E(kind+"Reference",At("type","default"),new XAttribute(R+"id",id)));
  }
  HeaderFooter(true,doc.Header,false);HeaderFooter(false,doc.Footer,doc.PageNumbers);
  sect.Add(E("pgSz",At("w",size.Item1),At("h",size.Item2),doc.Landscape?At("orient","landscape"):null),E("pgMar",At("top",Tw(doc.Margin)),At("bottom",Tw(doc.Margin)),At("left",Tw(doc.Margin)),At("right",Tw(doc.Margin)),At("header",720),At("footer",720),At("gutter",0)));body.Add(sect);
  XElement Abstract(int id,bool ordered)=>E("abstractNum",At("abstractNumId",id),Val("multiLevelType","singleLevel"),E("lvl",At("ilvl",0),Val("start",1),Val("numFmt",ordered?"decimal":"bullet"),Val("lvlText",ordered?"%1.":"•"),Val("lvlJc","left")));
  files["word/numbering.xml"]=SafePackage.Data(E("numbering",Abstract(1,true),Abstract(2,false),E("num",At("numId",1),Val("abstractNumId",1)),E("num",At("numId",2),Val("abstractNumId",2))));
  rels.Add(Rel("rNumbering","numbering","numbering.xml"));
  files["word/document.xml"]=SafePackage.Data(E("document",new XAttribute(XNamespace.Xmlns+"r",R),body));
  files["word/_rels/document.xml.rels"]=SafePackage.Data(new XElement(PRS+"Relationships",rels));
  files["_rels/.rels"]=SafePackage.Data(new XElement(PRS+"Relationships",Rel("rId1","officeDocument","word/document.xml")));
  files["[Content_Types].xml"]=SafePackage.Data(new XElement(CT+"Types",types));return SafePackage.Build(files);
 }
 public static DocumentModel Read(byte[] bytes,string name){
  using var pack=new SafePackage(bytes);var main=pack.Xml("word/document.xml");var doc=new DocumentModel{Name=name,Blocks=[]};
  var rels=pack.Xml("word/_rels/document.xml.rels",false).Root!.Elements(PRS+"Relationship").Where(x=>(string?)x.Attribute("TargetMode")!="External").GroupBy(x=>(string?)x.Attribute("Id")??"").ToDictionary(x=>x.Key,x=>SafePackage.Resolve("word/document.xml",(string?)x.First().Attribute("Target")));
  var numbering=pack.Xml("word/numbering.xml",false);var abstractKinds=numbering.Descendants(W+"abstractNum").GroupBy(e=>V(e,"abstractNumId")??"").ToDictionary(g=>g.Key,g=>V(g.First().Descendants(W+"numFmt").FirstOrDefault())=="bullet"?"ul":"ol");var nums=numbering.Descendants(W+"num").GroupBy(e=>V(e,"numId")??"").ToDictionary(g=>g.Key,g=>abstractKinds.GetValueOrDefault(V(g.First().Element(W+"abstractNumId"))??"","ol"));
  DocRun ReadRun(XElement r){
   var p=r.Element(W+"rPr");var f=p?.Element(W+"rFonts");var uu=p?.Element(W+"u");var run=new DocRun{Text=string.Concat(r.Elements().Select(e=>e.Name==W+"t"?e.Value:e.Name==W+"tab"?"\t":e.Name==W+"br"?"\n":"")),Font=V(f,"eastAsia")??V(f,"ascii")??"Microsoft YaHei",Size=Math.Clamp(Num(V(p?.Element(W+"sz")),22)/2,4,144),Bold=On(p?.Element(W+"b")),Italic=On(p?.Element(W+"i")),Underline=uu!=null&&!string.Equals(V(uu),"none",StringComparison.OrdinalIgnoreCase)&&On(uu),Strike=On(p?.Element(W+"strike")),Color=Hex(V(p?.Element(W+"color"))),Background=HexOrEmpty(V(p?.Element(W+"shd"),"fill")),Vert=V(p?.Element(W+"vertAlign"))??""};
   var blip=r.Descendants(A+"blip").FirstOrDefault();if(blip!=null&&rels.TryGetValue((string?)blip.Attribute(R+"embed")??"",out string? target)&&target!=null&&target.StartsWith("word/media/")){var ext=Path.GetExtension(target).ToLowerInvariant();if(ext is ".png" or ".jpg" or ".jpeg" or ".gif"){run.Image=pack.Bytes(target);if(run.Image?.Length>8*1024*1024)throw new InvalidDataException("图片过大");run.ImageType=ext==".jpeg"?"jpg":ext.TrimStart('.');var e=r.Descendants(WP+"extent").FirstOrDefault();run.Width=Math.Clamp(Num((string?)e?.Attribute("cx"),1828800)/12700,1,720);run.Height=Math.Clamp(Num((string?)e?.Attribute("cy"),1270000)/12700,1,720);}}
   return run;
  }
  DocBlock ReadBlock(XElement x){
   if(x.Name==W+"tbl"){var b=new DocBlock{Kind="table"};foreach(var row in x.Elements(W+"tr"))b.Rows.Add(row.Elements(W+"tc").Select(c=>new DocCell{Span=(int)Math.Clamp(Num(V(c.Element(W+"tcPr")?.Element(W+"gridSpan")),1),1,100),Fill=HexOrEmpty(V(c.Element(W+"tcPr")?.Element(W+"shd"),"fill")),Blocks=c.Elements(W+"p").Select(ReadBlock).ToList()}).ToList());return b;}
   var pr=x.Element(W+"pPr");var sp=pr?.Element(W+"spacing");var ind=pr?.Element(W+"ind");string kind="p";var num=V(pr?.Element(W+"numPr")?.Element(W+"numId"));if(num!=null)kind=nums.GetValueOrDefault(num,"ol");else if(V(pr?.Element(W+"outlineLvl")) is string lvl&&int.TryParse(lvl,out int i)&&i>=0&&i<3)kind="h"+(i+1);else if(V(pr?.Element(W+"pStyle")) is string st&&st.StartsWith("Heading",StringComparison.OrdinalIgnoreCase)&&st.Length==8&&st[^1] is '1' or '2' or '3')kind="h"+st[^1];
   var b2=new DocBlock{Kind=kind,Align=V(pr?.Element(W+"jc"))=="both"?"justify":V(pr?.Element(W+"jc"))??"left",Before=Num(V(sp,"before"))/20,After=Num(V(sp,"after"),120)/20,Line=Math.Clamp(Num(V(sp,"line"),276)/240,0.5,4),Left=Num(V(ind,"left"))/20,Right=Num(V(ind,"right"))/20,FirstLine=Num(V(ind,"firstLine"))/20,Runs=x.Descendants(W+"r").Select(ReadRun).ToList()};
   if(x.Descendants(W+"br").Any(e=>V(e,"type")=="page")&&b2.Runs.All(r=>string.IsNullOrWhiteSpace(r.Text)&&r.Image==null))b2.Kind="page";return b2;
  }
  var body=main.Root?.Element(W+"body")??throw new InvalidDataException("缺少文档正文");doc.Blocks=body.Elements().Where(x=>x.Name==W+"p"||x.Name==W+"tbl").Select(ReadBlock).ToList();
  var sect=body.Element(W+"sectPr");var sz=sect?.Element(W+"pgSz");doc.Landscape=V(sz,"orient")=="landscape";var w=Num(V(sz,doc.Landscape?"h":"w"),11906);doc.Paper=w<10000?"A5":Math.Abs(w-12240)<100?"Letter":"A4";doc.Margin=Math.Clamp(Num(V(sect?.Element(W+"pgMar"),"left"),1440)/20,18,144);
  foreach(var type in new[]{"header","footer"}){var id=(string?)sect?.Element(W+(type+"Reference"))?.Attribute(R+"id");if(id!=null&&rels.TryGetValue(id,out string? target)&&target!=null&&pack.Has(target)){var content=pack.Xml(target);string text=string.Concat(content.Descendants(W+"t").Where(n=>!n.Ancestors(W+"fldSimple").Any()).Select(n=>n.Value));if(type=="header")doc.Header=text;else{doc.Footer=text;doc.PageNumbers=content.Descendants(W+"fldSimple").Any(n=>(V(n,"instr")??"").Contains("PAGE"));}}}
  if(doc.Blocks.Count==0)doc.Blocks.Add(new());return doc;
 }
}
