using System.Globalization;
using System.Text;
namespace CHiiKUN.Office.Core;
public static class Csv {
 public static Workbook Read(string raw,char separator,string name){
  if(raw.Length>0&&raw[0]=='\uFEFF')raw=raw[1..];
  var w=new Workbook{Name=name};var b=new StringBuilder();bool quoted=false;int row=0,col=0;void Flush(){if(b.Length>0){if(row>=Address.Rows||col>=Address.Columns)throw new InvalidDataException("CSV 超出 A1:IV20000 范围");string s=b.ToString();w.Sheet.Set(Address.Make(row,col),s.StartsWith('=')||s.StartsWith('\'')?"'"+s:s);}b.Clear();col++;}
  for(int i=0;i<raw.Length;i++){char c=raw[i];if(c=='"'){if(quoted&&i+1<raw.Length&&raw[i+1]=='"'){b.Append('"');i++;}else quoted=!quoted;}else if(!quoted&&c==separator)Flush();else if(!quoted&&(c=='\n'||c=='\r')){Flush();if(c=='\r'&&i+1<raw.Length&&raw[i+1]=='\n')i++;row++;col=0;}else b.Append(c);}if(quoted)throw new InvalidDataException("CSV 引号未关闭");if(b.Length>0)Flush();return w;
 }
 public static string Write(Workbook w){var s=w.Sheet;var keys=s.Cells.Keys.Select(Address.Parse).ToArray();if(keys.Length==0)return "";int rows=keys.Max(k=>k.r)+1,cols=keys.Max(k=>k.c)+1;if((long)rows*cols>300000)throw new InvalidDataException("CSV 区域过大");var engine=new FormulaEngine(w);string Q(string x){bool plainNegative=x.Length>1&&x[0]=='-'&&double.TryParse(x,NumberStyles.Float,CultureInfo.InvariantCulture,out double num)&&double.IsFinite(num);if(x.Length>0&&!plainNegative&&"=+-@\t\r".Contains(x[0]))x="'"+x;return "\""+x.Replace("\"","\"\"")+"\"";}return string.Join("\r\n",Enumerable.Range(0,rows).Select(r=>string.Join(',',Enumerable.Range(0,cols).Select(c=>{string a=Address.Make(r,c);return Q(engine.Display(engine.Calculate(a),s.Styles.GetValueOrDefault(a,new()).Format));}))));}
}
public static class TemplateData{
 public static (DocumentModel?,Workbook?) Make(string name){
  string[]? body=name switch{"会议纪要"=>["会议日期：________","议题","决议与执行","下次会议"],"项目周报"=>["项目：________","本周完成","风险与问题","下周计划"],"工作计划"=>["负责人：________","目标","任务与截止日期"],"简历"=>["姓名／联系方式","个人简介","工作经历","教育经历","项目与技能"],"采购需求"=>["部门：________","物品规格与数量","交付与验收"],_=>null};
  if(body!=null){var d=new DocumentModel{Name=name,Blocks=[new(){Kind="h1",Runs=[new(){Text=name,Bold=true,Size=24}]}]};foreach(var text in body)d.Blocks.Add(new(){Runs=[new(){Text=text}]});return(d,null);}
  string[][] rows=name switch{"费用预算"=>[["项目","计划金额","实际金额","差额"],["材料","3000","0","=B2-C2"],["交通","1000","0","=B3-C3"],["其他","500","0","=B4-C4"],["合计","=SUM(B2:B4)","=SUM(C2:C4)","=B5-C5"]],"库存台账"=>[["物品","期初","入库","出库","现存"],["示例","20","10","5","=B2+C2-D2"]],"销售报价"=>[["项目","数量","单价","小计"],["项目一","1","0","=B2*C2"]],"项目进度"=>[["任务","负责人","状态","完成率"],["需求确认","","待处理","0"]],"考勤统计"=>[["姓名","应出勤","实出勤","缺勤"],["员工一","22","22","=B2-C2"]],_=>throw new ArgumentException("未知模板")};
  var w=new Workbook{Name=name};w.Sheet.Name=name;w.Sheet.FreezeRow=true;for(int r=0;r<rows.Length;r++)for(int c=0;c<rows[r].Length;c++){string a=Address.Make(r,c);w.Sheet.Set(a,rows[r][c]);if(r==0)w.Sheet.Styles[a]=new(){Bold=true,Fill="DDEFE9",Align="center"};}return(null,w);
 }
}
