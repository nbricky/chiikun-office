from pathlib import Path
import re
ROOT=Path(__file__).resolve().parent.parent
P=ROOT/'patches'
def read(n):return (P/n).read_text()
def rep(s,a,b):
 if a not in s:raise Exception('missing: '+a[:150])
 return s.replace(a,b,1)
def section(s,start,end,val):
 a=s.index(start);b=s.index(end,a+len(start))
 return s[:a]+val+'\n'+s[b:]
def stage(base,v):
 # common stage 0.8
 s=base.replace('V0.7.2',f'V{v}')
 s=section(s,'async function unzip(file)', 'const decl=',read('secure_unzip.js'))
 s=rep(s,"const xml=escapeHTML;",r"const xml=s=>escapeHTML(String(s??'').replace(/[\u0000-\u0008\u000B\u000C\u000E-\u001F\uD800-\uDFFF\uFFFE\uFFFF]/gu,''));")
 s=rep(s,"function parseXML(s){if(!s)","function parseXML(s){if(typeof s==='string'&&/<!DOCTYPE|<!ENTITY/i.test(s))throw Error('禁止 XML 外部实体');if(!s)")
 s=rep(s,"nativePending.delete(message.id);message.ok","nativePending.delete(message.id);clearTimeout(p.timer);message.ok")
 s=rep(s,"nativePending.set(id,{resolve,reject});try{","nativePending.set(id,{resolve,reject,timer:['workspaceGet','workspacePut','editorReady'].includes(action)?setTimeout(()=>{nativePending.delete(id);reject(Error('原生请求超时'))},20000):null});try{")
 s=rep(s,"restoreWorkspace();\nconst currentEntry", "// V0.8 recovery delayed until all validators are initialized.\nconst currentEntry")
 s=rep(s,"'SCRIPT','STYLE','IFRAME','OBJECT','EMBED','SVG','MATH','LINK','META'","'SCRIPT','STYLE','IFRAME','OBJECT','EMBED','SVG','MATH','LINK','META','BASE','FORM','INPUT','BUTTON','TEXTAREA','SELECT','TEMPLATE','VIDEO','AUDIO','SOURCE','TRACK'")
 s=rep(s,"else if(['color','face','size','align','colspan','rowspan','alt'].includes(n)){}","else if(['colspan','rowspan'].includes(n)){let x=Number(a.value);if(!Number.isInteger(x)||x<1||x>100)e.removeAttribute(a.name)}else if(['color','face','size','align','alt'].includes(n)){}")
 # Keep formula text safely escaped and clipboard functions bounded.
 s=rep(s,"let h=e.clipboardData.getData('text/html'),t=e.clipboardData.getData('text/plain');","let h=e.clipboardData.getData('text/html'),t=e.clipboardData.getData('text/plain');if(h.length+t.length>8*1024*1024){notify('粘贴数据过大');return}")
 # standard format menu now primary save, legacy originalExport retained for optional formats
 s=rep(s,"if(k==='s'){e.preventDefault();$('saveFile').click()}","if(k==='s'){e.preventDefault();e.shiftKey?saveStandard(true):$('saveFile').click()}")
 s=rep(s,"'保存 CHiiKUN 原生文件'","'保存当前办公文件'")
 s=rep(s,'导入内容将作为独立文件打开，原文件不会被覆盖。','将打开可编辑内容。首次保存时请选择 DOCX 或 XLSX 文件位置；建议保留原文件，避免覆盖其中不支持的格式。')
 code=read('v08.js')+'\nexportFile=originalExport;configureDirectSave();\n'
 if v!='0.8':
  # V0.9 doc styles/round trip.
  s=rep(s,"'padding-left','margin-left'","'padding-left','text-indent','margin-left'")
  s=rep(s,"(props.strike?'<w:strike/>':'')","(props.strike?'<w:strike/>':'')+(props.vert?'<w:vertAlign w:val=\"'+props.vert+'\"/>':'')")
  s=rep(s,"if(['B','STRONG','TH'].includes(t)","if(t==='SUP')p.vert='superscript';if(t==='SUB')p.vert='subscript';if(['B','STRONG','TH'].includes(t)")
  s=rep(s,"if(direct(pr,'strike'))v='<s>'+v+'</s>';return v","if(direct(pr,'strike'))v='<s>'+v+'</s>';let vert=attr(direct(pr,'vertAlign'),'val');if(vert==='superscript')v='<sup>'+v+'</sup>';if(vert==='subscript')v='<sub>'+v+'</sub>';return v")
  s=rep(s,"if(after>0)st.push('margin-bottom:'+Math.min(100,after/15)+'px');","if(after>0)st.push('margin-bottom:'+Math.min(100,after/15)+'px');let before=+attr(sp,'before'),ind=direct(pr||p,'ind');if(before>0)st.push('margin-top:'+Math.min(100,before/15)+'px');for(let [k,css] of [['left','margin-left'],['right','margin-right'],['firstLine','text-indent']]){let x=Number(attr(ind,k));if(x>0)st.push(css+':'+Math.min(160,x/15)+'px')}")
  a=s.index('function docxParagraphSpacing(el)');b=s.index('\n',a)
  s=s[:a]+'''function docxParagraphSpacing(el){let s=el.style||{},line=parseFloat(s.lineHeight),after=parseFloat(s.marginBottom),before=parseFloat(s.marginTop),attrs='',indent='';if(Number.isFinite(line)&&line>=.5&&line<=5&&!String(s.lineHeight).endsWith('px')&&!String(s.lineHeight).endsWith('pt'))attrs+=' w:line="'+Math.round(line*240)+'" w:lineRule="auto"';if(Number.isFinite(after)&&after>=0&&after<=100)attrs+=' w:after="'+Math.round(after*15)+'"';if(Number.isFinite(before)&&before>=0&&before<=100)attrs+=' w:before="'+Math.round(before*15)+'"';for(let [k,w] of [['marginLeft','left'],['marginRight','right'],['textIndent','firstLine']]){let n=parseFloat(s[k]);if(Number.isFinite(n)&&n>=0&&n<=160)indent+=' w:'+w+'="'+Math.round(n*15)+'"'}return (attrs?'<w:spacing'+attrs+'/>':'')+(indent?'<w:ind'+indent+'/>':'')}'''+s[b:]
  s=rep(s,"function prepareDocx(){docxMedia={};","function prepareDocx(){docxLists=[];docxMedia={};")
  s=rep(s,"function paragraph(el,prefix=''){","function paragraph(el,prefix='',numId=0){")
  s=rep(s,"+(heading?'<w:pStyle w:val=\"Heading'+Math.min(heading,3)+'\"/>':'')","+(heading?'<w:pStyle w:val=\"Heading'+Math.min(heading,3)+'\"/>':'')+(numId?'<w:numPr><w:ilvl w:val=\"0\"/><w:numId w:val=\"'+numId+'\"/></w:numPr>':'')")
  s=rep(s,"if(t==='UL'||t==='OL')return [...el.children].map((li,i)=>paragraph(li,t==='UL'?'• ':String(i+1)+'. ')).join('');","if(t==='UL'||t==='OL')return writeDocxList(el,paragraph);")
  s=rep(s,"function finishDocx(files){let p=","function finishDocx(files){let numbering=numberingPart();if(numbering){files['word/numbering.xml']=numbering;docxRel.push(['rIdNumbering','numbering','numbering.xml']);docxContent.push(['word/numbering.xml','wordprocessingml.numbering'])}let p=")
  s=rep(s,"html:sanitize([...body.children].map(block).join('')||'<p><br></p>')","html:sanitize(numberedBody(data,body,para,block)||'<p><br></p>')")
  code+=read('v09.js')+'\ninstallDocV09();\n'
 if v in ('0.10','0.11','1.0'):
  # Sparse larger range, robust formulas, freeze/render, format and rules in OOXML.
  s=s.replace('ROWS=5000,COLS=100','ROWS=20000,COLS=256').replace('A1:CV5000','A1:IV20000').replace('5,000 行 × 100 列（A 至 CV）','20,000 行 × 256 列（A 至 IV）').replace('5000 行 / 100 列','20000 行 / 256 列')
  s=rep(s,'<option value="percent">百分比</option></select>','<option value="percent">百分比</option><option value="date">日期</option><option value="integer">整数</option><option value="thousands">千分位</option><option value="scientific">科学计数</option></select>')
  i=s.index('// V0.5: lazy expressions')
  s=s[:i]+rep(s[i:],"default:throw '#NAME?'}\n }",""+read('formula_cases.js')+"\ndefault:throw '#NAME?'}\n }")
  # Existing SUMIF criteria use improved wildcard implementation.
  a=s.index(' function criteria(v,w)',s.index('// V0.5:'));b=s.index(' function fn(n,a)',a)
  s=s[:a]+" function criteria(v,w){return excelCriterion(v,w)}\n"+s[b:]
  s=rep(s,"if(n==='IFERROR'){if(a.length!==2)throw '#VALUE!';try{return a[0]()}catch{return a[1]()}}","if(n==='IFERROR'||n==='IFNA'){if(a.length!==2)throw '#VALUE!';try{return a[0]()}catch(e){if(n==='IFNA'&&e!=='#N/A')throw e;return a[1]()}}")
  # Error literal cells are errors unless explicitly text-escaped.
  s=rep(s,"if(String(raw).startsWith(\"'\"))return String(raw).slice(1);if(/^TRUE$/i.test(raw))","if(String(raw).startsWith(\"'\"))return String(raw).slice(1);if(['#DIV/0!','#VALUE!','#REF!','#NAME?','#NUM!','#N/A','#NULL!','#CIRC!'].includes(String(raw)))throw String(raw);if(/^TRUE$/i.test(raw))")
  s=section(s,'function drawVirtual(){','function paintSelection(',read('draw_virtual.js'))
  s=rep(s,"if(ri<virtualWindow.r||ri>=virtualWindow.r+rn)","if(!(tab().freeze?.row&&ri===0)&&(ri<virtualWindow.r||ri>=virtualWindow.r+rn))")
  s=rep(s,"if(c<virtualWindow.c||c>=virtualWindow.c+cn)","if(!(tab().freeze?.col&&c===0)&&(c<virtualWindow.c||c>=virtualWindow.c+cn))")
  # Prevent changing positions without transferring rule references; enforce validation on direct and bulk paste/fill.
  s=rep(s,"function structure(axis,insert){commitEdit();","function structure(axis,insert){commitEdit();if(tab().rules?.length||tab().validations?.length)return notify('此表包含条件格式/数据验证，请先清除相关规则后调整行列。');")
  s=rep(s,"sortRange=function(dir){if(state.sheet.sheets.some","sortRange=function(dir){if(tab().rules?.length||tab().validations?.length)return notify('请先清除条件格式/数据验证规则后排序');if(state.sheet.sheets.some")
  a=s.index("document.addEventListener('paste',e=>{if(view!=='sheet'")
  b=s.index('\n',a)
  s=s[:a]+"""document.addEventListener('paste',e=>{if(view!=='sheet'||editing||e.target.matches('input,textarea'))return;let t=e.clipboardData.getData('text/plain');if(!t)return;e.preventDefault();pasteValues(t)});"""+s[b:]
  a=s.index('async function pasteSheetContext()');b=s.index('\n',a)
  s=s[:a]+"""async function pasteSheetContext(){try{let t=await navigator.clipboard.readText();if(view==='sheet'&&t)pasteValues(t)}catch(e){notify('无法读取剪贴板：'+e.message)}}"""+s[b:]
  s=rep(s,"if(count>50000)return notify('单次填充最多 50,000 格');snap();","if(count>50000)return notify('单次填充最多 50,000 格');for(let r=b.r;r<=b.r2;r++)for(let c=b.c;c<=b.c2;c++){let sr=axis==='r'?b.r:r,sc=axis==='c'?b.c:c;if(sr===r&&sc===c)continue;let k=address(r,c),v=shiftedFormula(s.cells[address(sr,sc)]??'',r-sr,c-sc),err=validationMessage(s,k,v);if(err)return notify(k+'：'+err+'，填充已取消')}snap();")
  s=rep(s,"let b=bounds(),lines=[];for(let r=b.r","let b=bounds(),lines=[];if((b.r2-b.r+1)*(b.c2-b.c+1)>50000)return notify('复制范围过大');for(let r=b.r")
  s=s.replace('Math.max(0,...Object.keys(s.cells).map(k=>parseAddress(k).r))','Object.keys(s.cells).reduce((m,k)=>Math.max(m,parseAddress(k)?.r||0),0)')
  # prevent huge spread and dangerous CSV strings
  a=s.index('function csvExport()');b=s.index('\n',a)
  s=s[:a]+'''function csvExport(){let s=tab(),b=usedBounds(s);if((b.r2+1)*(b.c2+1)>300000)throw Error('CSV 矩形范围超过300,000格，请拆分表格');let quote=x=>{let value=String(x??'');if(typeof x==='string'&&/^[=+@\\-\\t\\r]/.test(value))value="'"+value;return '"'+value.replace(/"/g,'""')+'"'},rows=[],memo=new Map();for(let r=0;r<=b.r2;r++){let row=[];for(let c=0;c<=b.c2;c++)row.push(quote(safeCalc(address(r,c),memo)));rows.push(row.join(','))}return '\\ufeff'+rows.join('\\r\\n')}'''+s[b:]
  s=rep(s,"r2:Math.max(0,...ks.map(a=>a.r)),c2:Math.max(0,...ks.map(a=>a.c))","r2:ks.reduce((m,a)=>Math.max(m,a.r),0),c2:ks.reduce((m,a)=>Math.max(m,a.c),0)")
  s=rep(s,"let fmt={number:2,percent:10,currency:164}[st2.format]||0","let fmt={number:2,percent:10,currency:164,date:14,integer:1,thousands:4,scientific:11}[st2.format]||0")
  s=rep(s,"if(format===2||format===4)st.format='number';","if(format===2)st.format='number';if(format===4)st.format='thousands';if(format===1)st.format='integer';if(format===14)st.format='date';if(format===11)st.format='scientific';")
  s=rep(s,"'<worksheet xmlns=\"'+X+'\"><sheetData>'","'<worksheet xmlns=\"'+X+'\">'+paneXml(s)+'<sheetData>'")
  s=rep(s,"+'</sheetData></worksheet>'","+'</sheetData>'+worksheetRuleXml(s,wb)+'</worksheet>'")
  s=rep(s,"files['xl/styles.xml']=ss.xml;","files['xl/styles.xml']=ss.xml.replace('</styleSheet>',dxfXml(wb)+'</styleSheet>');")
  s=rep(s,"'<workbook xmlns=\"'+X+'\" xmlns:r=\"'+R+'\"><sheets>'","'<workbook xmlns=\"'+X+'\" xmlns:r=\"'+R+'\"><workbookPr date1904=\"'+(wb.date1904?'1':'0')+'\"/><bookViews><workbookView/></bookViews><sheets>'")
  s=rep(s,"loadXlsxCharts(data,path,out);sheets.push(out)","loadXlsxCharts(data,path,out);readWorksheetRules(data,path,out);sheets.push(out)")
  s=rep(s,"return {workbook:{name,active:0,sheets},cut}","return {workbook:{name,active:0,sheets,date1904:['1','true'].includes(elements(book,'workbookPr')[0]?.getAttribute('date1904'))},cut}")
  code+=read('v10.js')+'\ninstallSheetV10();\n'
 if v in ('0.11','1.0'):
  s=rep(s,'</style>\n</head>',read('v11.css')+'\n</style>\n</head>')
  code+=read('v11.js')+'\ninstallV11();\n'
 if v=='1.0':
  s=s.replace('V1.0 · 开发测试','V1.0 RC1 · 内测').replace('<title>CHiiKUN Office V1.0</title>','<title>CHiiKUN Office V1.0 RC1</title>')
  s=s.replace('Office · 轻量办公','Office · 本地办公')
  s=s.replace('独立、离线办公套件。原生格式支持多文件恢复；兼容文件导出为独立副本。便携程序依赖本机浏览器；原生桌面版本需在对应系统完成构建。','永久免费、无账户的本地办公项目。默认保存 DOCX/XLSX；应保留工作区备份和原件。便携版依赖系统浏览器，独立桌面宿主尚需真机构建。')
 # Startup restore at end, only after function overrides and declarations.
 s=rep(s,"setView(preferences.startup==='last'?restoredView:preferences.startup);persist(true);\n</script>",code+'\nstartV08();\n</script>')
 return s
root=ROOT
for version in ['0.8','0.9','0.10','0.11','1.0']:
 out=stage((root/'src/office-0.7.2.html').read_text(),version)
 (root/'regression/stages'/f'V{version}.html').write_text(out)
 if version=='1.0':
  (root/'src/office.html').write_text(out);(root/'windows/office.html').write_text(out);(root/'desktop/office.html').write_text(out);(root/'installer/CHiiKUN_Office_V1.0_RC1.html').write_text(out)
  mac=stage((root/'src/office-mac-0.7.2.html').read_text(),version);(root/'installer/NativeSource/source/office.html').write_text(mac)
print('Generated 0.8,0.9,0.10,0.11,1.0 RC1 browser and macOS sources.')
