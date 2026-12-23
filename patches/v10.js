// V0.10: expanded calculations, sparse grid, interoperable worksheet rules.
const excelErrors=new Set(['#DIV/0!','#VALUE!','#REF!','#NAME?','#NUM!','#N/A','#NULL!','#CIRC!']);
function excelCriterion(value,criterion){
 if(typeof criterion!=='string')return value===criterion;
 let m=/^(<=|>=|<>|=|<|>)(.*)$/.exec(criterion),op=m?.[1]||'=',raw=m?.[2]??criterion;
 let numeric=raw.trim()!==''&&Number.isFinite(Number(raw)),a=numeric&&value!==''&&Number.isFinite(Number(value))?Number(value):typeof value==='string'?value.toLowerCase():value,b=numeric?Number(raw):raw.toLowerCase();
 if((op==='='||op==='<>')&&!numeric&&/[?*~]/.test(raw)){
  let re='^';for(let i=0;i<raw.length;i++){let ch=raw[i];if(ch==='~'&&i+1<raw.length)ch=raw[++i],re+=ch.replace(/[.*+?^${}()|[\]\\]/g,'\\$&');else if(ch==='*')re+='.*';else if(ch==='?')re+='.';else re+=ch.replace(/[.*+?^${}()|[\]\\]/g,'\\$&')}
  let same=new RegExp(re+'$','i').test(String(value??''));return op==='='?same:!same
 }
 return op==='='?a===b:op==='<>'?a!==b:op==='<'?a<b:op==='>'?a>b:op==='<='?a<=b:a>=b
}
function makeExcelDate(y,m,d,date1904=false){
 if(y>=0&&y<1900)y+=1900;if(y<1900||y>9999)throw '#NUM!';
 const t=Date.UTC(y,m-1,d),base=Date.UTC(date1904?1904:1899,date1904?0:11,date1904?1:31);
 let n=(t-base)/86400000;if(!date1904&&t>=Date.UTC(1900,2,1))n++;if(n<0||!Number.isFinite(n))throw '#NUM!';
 if(!date1904&&y===1900&&m===2&&d===29)return 60;return n
}
function excelDateParts(serial,date1904=false){
 let n=Math.floor(serial);if(n<0||n>2958465||!Number.isFinite(n))throw '#NUM!';
 if(!date1904&&n===60)return {y:1900,m:2,d:29};
 const base=Date.UTC(date1904?1904:1899,date1904?0:11,date1904?1:31);
 let t=new Date(base+(n-(!date1904&&n>60?1:0))*86400000);return {y:t.getUTCFullYear(),m:t.getUTCMonth()+1,d:t.getUTCDate()}
}
function formatExcelDate(v,date1904=false){try{let x=excelDateParts(v,date1904);return x.y+'-'+String(x.m).padStart(2,'0')+'-'+String(x.d).padStart(2,'0')}catch{return '#NUM!'}}
const baseFormat100=formatValue;
formatValue=function(v,st={}){
 if(typeof v==='number'){if(st.format==='date')return formatExcelDate(v,!!state.sheet.date1904);if(st.format==='integer')return v.toFixed(0);if(st.format==='thousands')return v.toLocaleString('zh-CN',{minimumFractionDigits:2,maximumFractionDigits:2});if(st.format==='scientific')return v.toExponential(2)}
 return baseFormat100(v,st)
}
function rangeRef(r){return address(r.r,r.c)+(r.r===r.r2&&r.c===r.c2?'':':'+address(r.r2,r.c2))}
function cleanRange(r){if(!r||![r.r,r.c,r.r2,r.c2].every(Number.isInteger)||!bounded(r.r,r.c)||!bounded(r.r2,r.c2)||r.r>r.r2||r.c>r.c2)return null;return {r:r.r,c:r.c,r2:r.r2,c2:r.c2}}
function parseRangeRef(s){if(typeof s!=='string'||/\s/.test(s))return null;let [a,b=a]=s.split(':').map(parseAddress);return a&&b?cleanRange({r:a.r,c:a.c,r2:b.r,c2:b.c}):null}
function inRange(k,r){let a=typeof k==='string'?parseAddress(k):k;return a&&a.r>=r.r&&a.r<=r.r2&&a.c>=r.c&&a.c<=r.c2}
function cleanRules(s){
 let rules=[],validations=[];
 for(let x of Array.isArray(s?.rules)?s.rules.slice(0,32):[]){let range=cleanRange(x?.range),v=Number(x?.value);if(range&&['greaterThan','greaterThanOrEqual','lessThan','lessThanOrEqual','equal','notEqual'].includes(x.op)&&Number.isFinite(v)&&/^#[0-9a-f]{6}$/i.test(x.bg||''))rules.push({range,op:x.op,value:v,bg:x.bg})}
 for(let x of Array.isArray(s?.validations)?s.validations.slice(0,32):[]){let range=cleanRange(x?.range);if(!range)continue;
  if(x.type==='list'&&Array.isArray(x.items)&&x.items.length&&x.items.every(i=>typeof i==='string'&&i.length&&i.length<=255&&!/[,,"\r\n]/.test(i))&&x.items.join(',').length<=253)validations.push({range,type:'list',items:x.items.slice(0,60)});
  if(x.type==='decimal'&&Number.isFinite(x.min)&&Number.isFinite(x.max)&&x.min<=x.max)validations.push({range,type:'decimal',min:x.min,max:x.max})
 }
 return {rules,validations,freeze:{row:!!s?.freeze?.row,col:!!s?.freeze?.col}}
}
const oldValidateWorkbook100=validateWorkbook;
validateWorkbook=function(w){
 if(!w||!Array.isArray(w.sheets)||w.sheets.length>100)throw Error('无效工作簿');
 let count=0;for(let s of w.sheets){count+=Object.keys(s?.cells||{}).length+Object.keys(s?.styles||{}).length;if(count>200000)throw Error('工作簿超出20万条已填/格式记录限制')}
 let result=oldValidateWorkbook100(w);result.date1904=!!w.date1904;
 result.sheets.forEach((s,i)=>{Object.assign(s,cleanRules(w.sheets[i]));for(let [k,v] of Object.entries(w.sheets[i].styles||{}))if(s.styles[k]&&['date','integer','thousands','scientific'].includes(v?.format))s.styles[k].format=v.format});
 return result
}
function conditionalStyle(s,key,v,base){
 if(typeof v!=='number')return base;let rule=(s.rules||[]).find(x=>inRange(key,x.range)&&({greaterThan:v>x.value,greaterThanOrEqual:v>=x.value,lessThan:v<x.value,lessThanOrEqual:v<=x.value,equal:v===x.value,notEqual:v!==x.value}[x.op]));
 return rule?{...base,bg:rule.bg}:base
}
function validationMessage(s,k,v){
 if(v==='')return '';
 for(let r of s.validations||[]){if(!inRange(k,r.range))continue;
  if(String(v).startsWith('='))return '该区域限制直接输入值，不允许公式';
  let a=String(v).startsWith("'")?String(v).slice(1):String(v);
  if(r.type==='list'&&!r.items.includes(a))return '只能输入：'+r.items.join(' / ');
  if(r.type==='decimal'&&(a.trim()===''||!Number.isFinite(Number(a))||Number(a)<r.min||Number(a)>r.max))return '请输入 '+r.min+' 至 '+r.max+' 的数字'
 }return ''
}
const oldUpdateCell100=updateCell;
updateCell=function(k,v){let e=validationMessage(tab(),k,v);if(e){notify(e);return false}return oldUpdateCell100(k,v)};
function pasteValues(text){
 if(text.length>4*1024*1024)return notify('一次粘贴文本不得超过4 MB');
 let rows=text.replace(/\r\n/g,'\n').replace(/\r/g,'\n').replace(/\n$/,'').split('\n').map(x=>x.split('\t')),ops=[];
 if(rows.reduce((n,x)=>n+x.length,0)>50000)return notify('一次最多粘贴50,000格');
 for(let [r,row] of rows.entries())for(let [c,v] of row.entries()){
  let rr=selection.r+r,cc=selection.c+c;if(!bounded(rr,cc))return notify('粘贴超出工作表边界，尚未修改');
  let k=address(rr,cc),err=validationMessage(tab(),k,v);if(err)return notify(k+'：'+err+'，粘贴已取消');ops.push([k,v])
 }
 snap();for(let [k,v] of ops){if(v==='')delete tab().cells[k];else tab().cells[k]=v}sheetUpdate();notify('已粘贴 '+ops.length+' 格')
}
function ruleDialog(){
 let b=bounds(),s=tab();
 modal('条件格式 · 数值规则','<p>选区 '+rangeRef(b)+'；适用于数值，可在 XLSX 中保存规则。</p><label>条件<select id="ruleOp"><option value="greaterThan">大于</option><option value="greaterThanOrEqual">大于等于</option><option value="lessThan">小于</option><option value="lessThanOrEqual">小于等于</option><option value="equal">等于</option><option value="notEqual">不等于</option></select></label><label>数值<input type="number" id="ruleValue" value="0"></label><label>填充色<input type="color" id="ruleColor" value="#fde3a7"></label><p>当前规则 '+(s.rules?.length||0)+' 条</p>',[{label:'取消',run:closeModal},{label:'清除选区相同规则',run:()=>{snap();s.rules=(s.rules||[]).filter(x=>rangeRef(x.range)!==rangeRef(b));closeModal();sheetUpdate()}},{label:'应用',primary:true,run:()=>{
  if(s.rules?.length>=32)return notify('每张表最多32条条件格式规则');let v=Number($('ruleValue').value);if($('ruleValue').value===''||!Number.isFinite(v))return notify('请输入数字');snap();(s.rules??=[]).push({range:{...b},op:$('ruleOp').value,value:v,bg:$('ruleColor').value});closeModal();sheetUpdate()
 }}])
}
function validationDialog(){
 let b=bounds(),s=tab();
 modal('数据验证','<p>选区 '+rangeRef(b)+'；留空允许。列表用英文逗号分隔，不含逗号或引号。</p><label>规则<select id="valType"><option value="list">指定列表</option><option value="decimal">数值范围</option></select></label><label>列表<input id="valList" value="待处理,进行中,完成"></label><label>最小值<input id="valMin" type="number" value="0"></label><label>最大值<input id="valMax" type="number" value="100"></label><p>现有 '+(s.validations?.length||0)+' 条规则，规则影响后续编辑，不删除原数据。</p>',[{label:'取消',run:closeModal},{label:'清除选区相同规则',run:()=>{snap();s.validations=(s.validations||[]).filter(x=>rangeRef(x.range)!==rangeRef(b));closeModal();sheetUpdate()}},{label:'应用',primary:true,run:()=>{
  if(s.validations?.length>=32)return notify('每张表最多32条验证规则');let x={range:{...b},type:$('valType').value};if(x.type==='list')x.items=$('valList').value.split(',').map(s=>s.trim());else{x.min=Number($('valMin').value);x.max=Number($('valMax').value);if(!$('valMin').value||!$('valMax').value)return notify('请输入数值范围')}
  let valid=cleanRules({validations:[x]}).validations[0];if(!valid)return notify('验证规则无效');snap();(s.validations??=[]).push(valid);closeModal();sheetUpdate()
 }}])
}
function freezeDialog(){let s=tab();modal('冻结窗格','<label><input type="checkbox" id="freezeRow"> 冻结首行</label><label><input type="checkbox" id="freezeCol"> 冻结首列</label>',[{label:'取消',run:closeModal},{label:'应用',primary:true,run:()=>{snap();s.freeze={row:$('freezeRow').checked,col:$('freezeCol').checked};closeModal();sheetUpdate()}}]);$('freezeRow').checked=!!s.freeze?.row;$('freezeCol').checked=!!s.freeze?.col}
function paneXml(s){let f=s.freeze;if(!f?.row&&!f?.col)return '';return '<sheetViews><sheetView workbookViewId="0"><pane'+(f.col?' xSplit="1"':'')+(f.row?' ySplit="1"':'')+' topLeftCell="'+(f.col?'B':'A')+(f.row?'2':'1')+'" activePane="'+(f.row&&f.col?'bottomRight':f.row?'bottomLeft':'topRight')+'" state="frozen"/></sheetView></sheetViews>'}
function worksheetRuleXml(s,wb){
 let all=wb.sheets.flatMap(x=>x.rules||[]),rules=(s.rules||[]).map((r,i)=>'<conditionalFormatting sqref="'+rangeRef(r.range)+'"><cfRule type="cellIs" dxfId="'+all.indexOf(r)+'" priority="'+(i+1)+'" operator="'+r.op+'"><formula>'+r.value+'</formula></cfRule></conditionalFormatting>').join('');
 let vv=s.validations||[];if(vv.length)rules+='<dataValidations count="'+vv.length+'">'+vv.map(r=>'<dataValidation type="'+r.type+'"'+(r.type==='decimal'?' operator="between"':'')+' allowBlank="1" showErrorMessage="1" errorTitle="Invalid value" error="Value outside allowed range" sqref="'+rangeRef(r.range)+'"><formula1>'+xml(r.type==='list'?'"'+r.items.join(',')+'"':String(r.min))+'</formula1>'+(r.type==='decimal'?'<formula2>'+r.max+'</formula2>':'')+'</dataValidation>').join('')+'</dataValidations>';
 return rules
}
function dxfXml(wb){let rules=wb.sheets.flatMap(x=>x.rules||[]);return rules.length?'<dxfs count="'+rules.length+'">'+rules.map(r=>'<dxf><fill><patternFill patternType="solid"><fgColor rgb="FF'+r.bg.slice(1)+'"/><bgColor indexed="64"/></patternFill></fill></dxf>').join('')+'</dxfs>':''}
function readWorksheetRules(data,path,s){
 const d=parseXML(data[path]),pane=elements(d,'pane')[0];
 s.freeze={row:pane?.getAttribute('state')==='frozen'&&Number(pane.getAttribute('ySplit'))===1,col:pane?.getAttribute('state')==='frozen'&&Number(pane.getAttribute('xSplit'))===1};
 let dxfs=data['xl/styles.xml']?elements(parseXML(data['xl/styles.xml']),'dxf'):[],rules=[],validations=[];
 for(let cf of elements(d,'conditionalFormatting'))for(let r of elements(cf,'cfRule')){let range=parseRangeRef(cf.getAttribute('sqref')),v=direct(r,'formula')?.textContent,rgb=elements(dxfs[Number(r.getAttribute('dxfId'))]||{getElementsByTagNameNS:()=>[]},'fgColor')[0]?.getAttribute('rgb');if(range&&r.getAttribute('type')==='cellIs'&&v!=null&&/^[0-9a-f]{8}$/i.test(rgb||''))rules.push({range,op:r.getAttribute('operator'),value:Number(v),bg:'#'+rgb.slice(2)})}
 for(let r of elements(d,'dataValidation')){let range=parseRangeRef(r.getAttribute('sqref')),type=r.getAttribute('type'),f=direct(r,'formula1')?.textContent??'';
  if(range&&type==='list'&&f.startsWith('"')&&f.endsWith('"'))validations.push({range,type,items:f.slice(1,-1).split(',')});
  if(range&&(type==='decimal'||type==='whole')&&(!r.getAttribute('operator')||r.getAttribute('operator')==='between'))validations.push({range,type:'decimal',min:Number(f),max:Number(direct(r,'formula2')?.textContent)})
 }Object.assign(s,cleanRules({rules,validations,freeze:s.freeze}))
}
function installSheetV10(){
 makeSheetTool('冻结',freezeDialog);makeSheetTool('条件格式',ruleDialog);makeSheetTool('数据验证',validationDialog);
 $('sheetHelp').onclick=()=>modal('函数与工作表帮助','<p>支持 SUM, AVERAGE, COUNT, IF, IFERROR, SUMIF/SUMIFS, COUNTIF/COUNTIFS, AVERAGEIFS, VLOOKUP, XLOOKUP(精确匹配), HLOOKUP, INDEX, MATCH, SUMPRODUCT, ROUND/ROUNDUP/ROUNDDOWN, DATE/TODAY/NOW, YEAR/MONTH/DAY, LEFT/RIGHT/MID, TRIM, SUBSTITUTE, FIND, TEXT(常用格式) 等。</p><p>范围引用、跨表引用、绝对引用；单次范围引用/批量编辑最多50,000格。复杂动态数组和 VBA 不支持。</p>',[{label:'关闭',run:closeModal}])
}
