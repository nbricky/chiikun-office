using System.Xml.Linq;
namespace CHiiKUN.Office.Core;
// Limited local native charts: a category column and a numeric series column.
internal static class ChartParts {
 static readonly XNamespace D="http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing",C="http://schemas.openxmlformats.org/drawingml/2006/chart",A="http://schemas.openxmlformats.org/drawingml/2006/main",R="http://schemas.openxmlformats.org/officeDocument/2006/relationships",P="http://schemas.openxmlformats.org/package/2006/relationships",CT="http://schemas.openxmlformats.org/package/2006/content-types",S="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
 static XElement Ce(string name,params object?[] x)=>new(C+name,x);static XElement De(string name,params object?[] x)=>new(D+name,x);static XAttribute Attr(string name,object val)=>new(name,val);static XElement Val(string e,object v)=>Ce(e,Attr("val",v));
 static XElement Rel(string id,string type,string target)=>new(P+"Relationship",Attr("Id",id),Attr("Type",R.NamespaceName+"/"+type),Attr("Target",target));
 static XElement Ov(string path,string type)=>new(CT+"Override",Attr("PartName","/"+path),Attr("ContentType",type));
 static XElement Pos(string name,int col,int row)=>De(name,De("col",col),De("colOff",0),De("row",row),De("rowOff",0));
 public static void Write(Worksheet sheet,int number,XElement root,Dictionary<string,byte[]> files,List<XElement> types){
  if(sheet.Charts.Count==0)return;if(sheet.Charts.Count>25)throw new InvalidDataException("每张工作表图表最多25个");
  var anchors=new List<XElement>();var chartRels=new List<XElement>();string drawing="xl/drawings/drawing"+number+".xml";
  for(int i=0;i<sheet.Charts.Count;i++){var chart=sheet.Charts[i];var b=chart.Range.Bounds();int chartNum=number*100+i+1;string chartId="rChart"+(i+1),path="xl/charts/chart"+chartNum+".xml";
   string q="'"+sheet.Name.Replace("'","''")+"'!";string Abs(int row,int col)=>"$"+Address.Column(col)+"$"+(row+1);string cat=q+Abs(b.r1,b.c1)+":"+Abs(b.r2,b.c1),values=q+Abs(b.r1,b.c2)+":"+Abs(b.r2,b.c2);
   var ser=Ce("ser",Val("idx",0),Val("order",0),Ce("cat",Ce("strRef",Ce("f",cat))),Ce("val",Ce("numRef",Ce("f",values))));
   var category=Ce("catAx",Val("axId",123),Ce("scaling",Val("orientation","minMax")),Val("delete",0),Val("axPos","b"),Val("tickLblPos","nextTo"),Val("crossAx",456),Val("crosses","autoZero"),Val("auto",1),Val("lblAlgn","ctr"),Val("lblOffset",100));
   var value=Ce("valAx",Val("axId",456),Ce("scaling",Val("orientation","minMax")),Val("delete",0),Val("axPos","l"),Ce("majorGridlines"),Val("tickLblPos","nextTo"),Val("crossAx",123),Val("crosses","autoZero"),Val("crossBetween","between"));
   var plot=Ce("plotArea",Ce("layout"),Ce("barChart",Val("barDir","col"),Val("grouping","clustered"),Val("varyColors",0),ser,Val("axId",123),Val("axId",456)),category,value);
   string chartTitle=SafeFiles.SanitizeXmlText(chart.Title);
   var title=Ce("title",Ce("tx",Ce("rich",new XElement(A+"bodyPr"),new XElement(A+"lstStyle"),new XElement(A+"p",new XElement(A+"r",new XElement(A+"t",chartTitle))))));
   files[path]=SafePackage.Data(Ce("chartSpace",new XAttribute(XNamespace.Xmlns+"a",A),Ce("chart",title,plot,Val("plotVisOnly",1))));
   types.Add(Ov(path,"application/vnd.openxmlformats-officedocument.drawingml.chart+xml"));chartRels.Add(Rel(chartId,"chart","../charts/chart"+chartNum+".xml"));
   var graphic=new XElement(A+"graphic",new XElement(A+"graphicData",Attr("uri",C.NamespaceName),Ce("chart",new XAttribute(R+"id",chartId))));
   var frame=De("graphicFrame",Attr("macro",""),De("nvGraphicFramePr",De("cNvPr",Attr("id",i+1),Attr("name",chartTitle)),De("cNvGraphicFramePr")),De("xfrm",new XElement(A+"off",Attr("x",0),Attr("y",0)),new XElement(A+"ext",Attr("cx",0),Attr("cy",0))),graphic);
   int fromRow=Math.Min(Address.Rows-2,b.r1+i*16),toRow=Math.Min(Address.Rows-1,fromRow+15);
   anchors.Add(De("twoCellAnchor",Pos("from",Math.Min(b.c2+2,248),fromRow),Pos("to",Math.Min(b.c2+8,255),toRow),frame,De("clientData")));
  }
  files[drawing]=SafePackage.Data(De("wsDr",new XAttribute(XNamespace.Xmlns+"a",A),new XAttribute(XNamespace.Xmlns+"r",R),anchors));
  files["xl/drawings/_rels/drawing"+number+".xml.rels"]=SafePackage.Data(new XElement(P+"Relationships",chartRels));
  types.Add(Ov(drawing,"application/vnd.openxmlformats-officedocument.drawing+xml"));
  files["xl/worksheets/_rels/sheet"+number+".xml.rels"]=SafePackage.Data(new XElement(P+"Relationships",Rel("rDrawing","drawing","../drawings/drawing"+number+".xml")));root.Add(new XElement(S+"drawing",new XAttribute(R+"id","rDrawing")));
 }
 // Recover a supported chart's category/value ranges. Unknown graphs remain a compatibility warning.
 public static void Read(SafePackage pack,string sheetPart,XElement root,Worksheet sheet){
  string RelPart(string p)=>string.Join('/',p.Split('/').SkipLast(1))+"/_rels/"+p.Split('/').Last()+".rels";
  Dictionary<string,string?> Rels(string p)=>pack.Xml(RelPart(p),false).Root!.Elements(P+"Relationship").Where(x=>(string?)x.Attribute("TargetMode")!="External").GroupBy(x=>(string?)x.Attribute("Id")??"").ToDictionary(x=>x.Key,x=>SafePackage.Resolve(p,(string?)x.First().Attribute("Target")));
  var id=(string?)root.Element(S+"drawing")?.Attribute(R+"id");if(id==null||!Rels(sheetPart).TryGetValue(id,out var drawing)||drawing==null||!pack.Has(drawing))return;
  var rels=Rels(drawing);foreach(var link in pack.Xml(drawing).Descendants(C+"chart").Take(25)){var cid=(string?)link.Attribute(R+"id");if(cid==null||!rels.TryGetValue(cid,out var chart)||chart==null||!pack.Has(chart))continue;var xml=pack.Xml(chart);var ser=xml.Descendants(C+"ser").FirstOrDefault();if(ser==null)continue;string? cat=ser.Element(C+"cat")?.Descendants(C+"f").FirstOrDefault()?.Value,val=ser.Element(C+"val")?.Descendants(C+"f").FirstOrDefault()?.Value;if(cat==null||val==null)continue;
   try{var cr=CellRange.Parse(cat[(cat.LastIndexOf('!')+1)..]);var vr=CellRange.Parse(val[(val.LastIndexOf('!')+1)..]);var a=cr.Bounds();var b=vr.Bounds();var range=new CellRange(Address.Make(Math.Min(a.r1,b.r1),Math.Min(a.c1,b.c1)),Address.Make(Math.Max(a.r2,b.r2),Math.Max(a.c2,b.c2)));var title=string.Concat(xml.Descendants(C+"title").FirstOrDefault()?.Descendants(A+"t").Select(x=>x.Value)??[]);sheet.Charts.Add(new(title==""?"图表":title,"bar",range));}catch(FormatException){}
  }
 }
}
