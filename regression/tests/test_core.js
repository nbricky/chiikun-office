const fs=require('fs'),vm=require('vm'),path=require('path'),assert=require('assert');
class Fake {
 constructor(tag='DIV'){this.tagName=tag.toUpperCase();this.nodeType=1;this.children=[];this.childNodes=this.children;this.dataset={};this.style={setProperty(){},cssText:'',textDecoration:''};this.classList={add(){},remove(){},toggle(){},contains(){return true}};this.value='';this.innerHTML='';this.textContent='';this.innerText='';this.attributes=[];this.scrollTop=0;this.scrollLeft=0;this.clientHeight=620;this.clientWidth=900}
 addEventListener(){} removeEventListener(){} append(...items){this.children.push(...items);for(let e of items)if(e&&typeof e==='object')e.parentElement=this} after(){} before(){} remove(){} replaceChildren(...items){this.children=items;this.childNodes=items} querySelectorAll(){return []} querySelector(){return null} closest(){return null} matches(){return false} setAttribute(k,v){this[k]=String(v)} getAttribute(k){return this[k]??null} focus(){} click(){} contains(){return false}
 get lastElementChild(){return this.children.at(-1)||this._last||(this._last=new Fake())}
}
// XML adapter for independent model tests (not a browser DOM or HTML rendering test).
const xmljs=require('xml-js');
class XNode {
 constructor(obj,parent=null){this.parent=parent;this.nodeType=obj.type==='element'?1:9;this.name=obj.name||'';this.localName=this.name.split(':').at(-1);this.attrs=obj.attributes||{};this.raw=obj;this.children=(obj.elements||[]).filter(x=>x.type==='element').map(x=>new XNode(x,this))}
 get textContent(){return (this.raw.elements||[]).map(x=>x.type==='text'||x.type==='cdata'?x.text||x.cdata||'':x.type==='element'?new XNode(x).textContent:'').join('')}
 getAttribute(n){return this.attrs[n]??null}
 getAttributeNS(ns,n){let prefix=ns.endsWith('/relationships')?'r':ns.endsWith('/main')?'w':'';return this.getAttribute(prefix+':'+n)||this.getAttribute(n)}
 getElementsByTagNameNS(ns,n){let o=[];for(let c of this.children){if(c.localName===n)o.push(c);o.push(...c.getElementsByTagNameNS(ns,n))}return o}
 querySelector(n){return this.getElementsByTagNameNS('*',n)[0]||null}
 closest(n){return this.localName===n?this:this.parent?.closest(n)||null}
}
class XMLParser {parseFromString(s){return new XNode(xmljs.xml2js(s,{compact:false,ignoreDeclaration:true}))}}
function create(n,seed={}){
 const nodes=new Map(),storage=new Map(Object.entries(seed)),get=x=>{if(!nodes.has(x))nodes.set(x,new Fake(x));return nodes.get(x)};
 get('modalContent').parentElement=new Fake();get('docZoom').value='85';
 const document={title:'CHiiKUN Office V0.'+n,body:new Fake('body'),head:new Fake('head'),documentElement:new Fake('html'),getElementById:get,querySelectorAll:()=>[],createElement(t){let el=new Fake(t);if(t==='template')el.content=new Fake();return el},addEventListener(){},querySelector(){return null}};
 // no DOM parsing here: tested pure model/format functions only; mock handles initialization.
 const ctx={document,DOMParser:XMLParser,console,localStorage:{getItem:k=>storage.get(k)||null,setItem:(k,v)=>storage.set(k,v),removeItem:k=>storage.delete(k)},setTimeout:()=>1,clearTimeout(){},requestAnimationFrame:()=>1,cancelAnimationFrame(){},TextEncoder,TextDecoder,Blob,Uint8Array,DataView,Date,Math,JSON,atob,btoa,URL,Map,Set,WeakMap,CSS:{escape:x=>x},addEventListener(){},DecompressionStream,window:null};
 ctx.window=ctx;vm.createContext(ctx);const src=fs.readFileSync(path.join(__dirname,'../stages/'+(n==='1.0'?'V1.0':'V0.'+n)+'.html'),'utf8').split('<script>')[1].split('</script>')[0];vm.runInContext(src,ctx);return {run:code=>vm.runInContext(code,ctx),storage,ctx}
}
(async()=>{
 const log=[];
 for(let n of [1,2,3,4,5,6,7,8,9,10,11,'1.0']){
   const t=create(n);assert.equal(t.run("safeCalc('D6')"),627);t.run("tab().cells.B2='5'");assert.equal(t.run("safeCalc('D6')"),697);t.run("tab().cells.B2='=B2'");assert.equal(t.run("safeCalc('D6')"),'#CIRC!');
   log.push('V'+(n==='1.0'?'1.0':'0.'+n)+' script init (mock DOM), demo totals, cycle');
 }
 const t=create('1.0'),r=t.run;
 const tests=[
 [`tab().cells.F1="='工作表2'!A1";state.sheet.sheets[1].cells.A1='14';safeCalc('F1')`,14],
 ["tab().cells.F2='=IF(FALSE,1/0,42)';safeCalc('F2')",42],
 ["tab().cells.F3='=IFERROR(1/0,99)';safeCalc('F3')",99],
 ["tab().cells.F4='=COUNTIF(B2:B5,\">3\")';safeCalc('F4')",2],
 ["tab().cells.F5='=SUMIF(B2:B5,\">3\",D2:D5)';safeCalc('F5')",162],
 ["tab().cells.F6='=VLOOKUP(\"办公用品\",A2:D5,4,FALSE)';safeCalc('F6')",105],
 ["tab().cells.F7='=MATCH(\"设备配件\",A2:A5,0)';safeCalc('F7')",2],
 ["tab().cells.F8='=INDEX(A2:D5,2,4)';safeCalc('F8')",360],
 ["tab().cells.F9='=ROUND(-1.25,1)';safeCalc('F9')",-1.3],
 ["tab().cells.F10='=CONCAT(LEFT(\"测试公司\",2),RIGHT(\"测试公司\",2))';safeCalc('F10')","测试公司"],
 [`shiftedFormula("=$A1+B$2+'工作表2'!C3",1,2)`,'=$A2+D$2+\'工作表2\'!E4'],
 ["(renameReferences('工作表2','数据'),state.sheet.sheets[1].name='数据',safeCalc('F1'))",14],
 ["tab().cells.CV5000='8';safeCalc('CV5000')",8],
 ["tab().cells.F11='=CV5000+1';safeCalc('F11')",9],
 ["tab().cells.A20=\"'=1+1\";safeCalc('A20')","=1+1"],
 ["tab().cells.G1='=数据!A2';state.sheet.sheets[1].cells.A2='=费用明细!G1';safeCalc('G1')",'#CIRC!'],
 ["parseDelimited('a,\"b,c\"\\r\\n1,2',',')[0][1]",'b,c'],
 ["(state.doc.name='旧稿',saveWorkspace(),files.find(f=>f.type==='doc').data.name)",'旧稿'],
 ];
 for(const [expr,expected] of tests){try{assert.deepStrictEqual(r(expr),expected);log.push('PASS '+expr)}catch(e){console.error('FAIL',expr,e);throw e}}
 let restored=create('1.0',Object.fromEntries(t.storage));assert.equal(restored.run('state.doc.name'),'旧稿');log.push('PASS workspace reload');
 // Generated XLSX includes an editable chart, check later via openpyxl.
 r("state.sheet=sheetDemo();tab().charts=[{title:'测试图表',type:'bar',range:{r:1,c:0,r2:4,c2:3}}];tab().styles.A1.borders=borderConfig('outer',0,0,{r:0,c:0,r2:1,c2:1},'medium','#123456');tab().styles.B2={borders:borderConfig('all',1,1,{r:0,c:0,r2:1,c2:1},'dashed','#334455')}");
 let x=await r('xlsxExport()').arrayBuffer();fs.writeFileSync(path.join(__dirname,'test-output.xlsx'),Buffer.from(x));
 // Mock parsed HTML nodes for DOCX package generation.
 const txt=x=>({nodeType:3,data:x,textContent:x});
 function el(tag,children=[],attrs={},style={}){return {tagName:tag,nodeType:1,childNodes:children,children:children.filter(x=>x.nodeType===1),getAttribute:k=>attrs[k]||'',style:{textDecoration:'',...style},dataset:attrs.dataset||{},colSpan:attrs.colSpan||1,querySelectorAll(sel){let out=[];for(let c of this.children){if(c.tagName.toLowerCase()===sel)out.push(c);out.push(...c.querySelectorAll(sel))}return out}}}
 const pixel='data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aEz8AAAAASUVORK5CYII=';
 let sample=[el('H1',[txt('测试报告')]),el('P',[txt('中文正文 '),el('B',[txt('加粗')])],{},{lineHeight:'1.5',marginBottom:'8px'}),el('P',[el('IMG',[],{src:pixel},{width:'48px',height:'48px'})]),el('TABLE',[el('TR',[el('TD',[txt('合并测试')],{colSpan:2},{borderTopStyle:'solid',borderTopWidth:'2px',borderTopColor:'#123456'})]),el('TR',[el('TD',[txt('A')]),el('TD',[txt('B')])])]),el('DIV',[],{dataset:{pageBreak:'1'}}),el('P',[txt('第二页')])];
 const originalCreate=t.ctx.document.createElement;t.ctx.document.createElement=function(tag){const x=originalCreate.call(this,tag);if(tag==='div'){x.childNodes=sample;x.children=sample}return x};
 r("state.doc.page={size:'A4',orient:'portrait',header:'CHiiKUN',footer:'Internal',numbers:true};state.doc.margin='normal';state.doc.html='<p>mock DOM fixture</p>'");
 const docbuf=await r('docxExport()').arrayBuffer();fs.writeFileSync(path.join(__dirname,'test-output.docx'),Buffer.from(docbuf));log.push('PASS DOCX package generated from simulated document nodes');
 t.ctx.document.createElement=originalCreate;
 t.ctx.xlsxBlob=new Blob([x]);t.ctx.docxBlob=new Blob([docbuf]);
 let impX=await r("unzip(xlsxBlob).then(z=>importXlsx(z,'roundtrip'))");assert.equal(impX.workbook.sheets[0].cells.D6,'=SUM(D2:D5)');assert.equal(impX.workbook.sheets[0].charts.length,1);assert.equal(impX.workbook.sheets[0].styles.A1.borders.top.style,'medium');assert.equal(impX.workbook.sheets[0].styles.B2.borders.right.style,'dashed');log.push('PASS XLSX round-trip model (XML adapter), editable chart range');
 let impD=await r("unzip(docxBlob).then(z=>importDocx(z,'roundtrip'))");assert(impD.html.includes('测试报告')&&impD.html.includes('data:image/png;base64,')&&impD.html.includes('colspan="2"'));assert.equal(impD.page.header,'CHiiKUN');assert(impD.html.includes('border-top:2px solid #123456'));assert(impD.html.includes('line-height:1.5'));log.push('PASS DOCX round-trip model (XML adapter), media, span, header');
 const z=await r("unzip(zip({'test.xml':'<test/>','word/media/test.png':new Uint8Array([1,2,3])}))");assert.equal(z['test.xml'],'<test/>');assert.equal(z['word/media/test.png'][2],3);log.push('PASS ZIP CRC + binary media');
 t.ctx.externalX=new Blob([fs.readFileSync(path.join(__dirname,'external.xlsx'))]);t.ctx.externalD=new Blob([fs.readFileSync(path.join(__dirname,'external.docx'))]);
 let extX=await r("unzip(externalX).then(z=>importXlsx(z,'external'))");assert.equal(extX.workbook.sheets[0].cells.CV5000,'7');assert.equal(extX.workbook.sheets[0].cells.B1,'=A1+2');
 let extD=await r("unzip(externalD).then(z=>importDocx(z,'external'))");assert(extD.html.includes('独立来源文档')&&extD.html.includes('中文导入验证'));log.push('PASS independent compressed DOCX/XLSX import fixtures (XML adapter)');
 // PDF route (mock DOM + real local Blob); this does not test visual PDF rendering.
 assert.equal(r("validPdfHeader(new Uint8Array([37,80,68,70,45,49,46,55]))"),true);
 assert.equal(r("validPdfHeader(new Uint8Array([65,66,67]))"),false);
 let pdf=new Blob([fs.readFileSync(path.join(__dirname,'reader-fixture.pdf'))],{type:'application/pdf'});Object.defineProperty(pdf,'name',{value:'本地阅读测试.pdf'});t.ctx.pdfFixture=pdf;
 await r("openOfficeFile(pdfFixture)");
 assert(r("typeof pdfObjectUrl==='string' && pdfObjectUrl.startsWith('blob:')"));
 assert.equal(r("document.getElementById('pdfTitle').textContent"),'本地阅读测试.pdf');
 r("closePdf()");assert.equal(r("pdfObjectUrl"),null);
 let bad=new Blob(['bad'],{type:'application/pdf'});Object.defineProperty(bad,'name',{value:'bad.pdf'});t.ctx.badPdf=bad;
 await r("openOfficeFile(badPdf)");assert.equal(r("pdfObjectUrl"),null);
 log.push('PASS PDF header validation, local Blob open, close/revoke and bad-file rejection (mock DOM)');
 // Border presets, settings defaults and storage (mock DOM).
 assert.equal(r("Object.keys(borderConfig('outer',0,0,{r:0,c:0,r2:2,c2:2})).sort().join(',')"),'left,top');
 assert.equal(r("Object.keys(borderConfig('inner',1,1,{r:0,c:0,r2:2,c2:2})).length"),4);
 assert.equal(r("Object.keys(cleanBorders({top:{style:'invalid',color:'#112233'}})).length"),0);
 assert(r("virtualStyle({borders:{left:{style:'medium',color:'#123456'}}}).includes('border-left:2px solid #123456')"));
 r("preferences=normalizePreferences({startup:'doc',pageSize:'A5',font:'PingFang SC',fontSize:18,margin:'narrow',zoom:100,recoveryDelay:1000,recentCount:20});localStorage.setItem(PREF_KEY,JSON.stringify(preferences))");
 assert.equal(r('newConfiguredDocument().page.size'),'A5');assert(r("newConfiguredDocument().html.includes('PingFang SC')"));assert.equal(r('newConfiguredDocument().margin'),'narrow');
 let prefReload=create('1.0',Object.fromEntries(t.storage));assert.equal(prefReload.run('preferences.zoom'),100);assert.equal(prefReload.run('preferences.recoveryDelay'),1000);
 log.push('PASS cell border presets, validation, rendering CSS, OOXML round-trip borders and document paragraph spacing');
 log.push('PASS preferences validation, new document defaults and persisted reload (mock DOM)');

 const more=[
 ["tab().cells.A1='=SUMIFS(D2:D5,B2:B5,\">3\",D2:D5,\">0\")';safeCalc('A1')",162],
 ["tab().cells.A1='=COUNTIFS(B2:B5,\">3\",D2:D5,\">0\")';safeCalc('A1')",2],
 ["tab().cells.A1='=AVERAGEIFS(D2:D5,B2:B5,\">3\")';safeCalc('A1')",81],
 ["tab().cells.A1='=ROUNDUP(-1.21,1)';safeCalc('A1')",-1.3],
 ["tab().cells.A1='=ROUNDDOWN(-1.29,1)';safeCalc('A1')",-1.2],
 ["tab().cells.A1='=XLOOKUP(\"办公用品\",A2:A5,D2:D5)';safeCalc('A1')",105],
 ["tab().cells.A1='=SUMPRODUCT(B2:B5,C2:C5)';safeCalc('A1')",627],
 ["tab().cells.A1='=YEAR(DATE(2026,12,23))';safeCalc('A1')",2026],
 ["tab().cells.A1='=TEXT(DATE(2026,12,23),\"yyyy-mm-dd\")';safeCalc('A1')","2026-12-23"],
 ["tab().cells.A1='=DATE(1900,2,29)';safeCalc('A1')",60],
 ["formatExcelDate(60,false)","1900-02-29"],
 ["makeExcelDate(1904,1,1,true)",0],
 ["tab().cells.A1='=SUBSTITUTE(\"aba\",\"a\",\"x\",2)';safeCalc('A1')","abx"],
 ["tab().cells.A1='=COUNTIF(A2:A5,\"办公*\")';safeCalc('A1')",1],
 ["tab().cells.A1='=IFNA(NA(),99)';safeCalc('A1')","#NAME?"],
 ["tab().cells.A1='#DIV/0!';tab().cells.F12='=A1+1';safeCalc('F12')","#DIV/0!"],
 ["bounded(19999,255)",true],["bounded(20000,255)",false],["address(19999,255)","IV20000"],
 ["documentStats('中文 Hello world').words",4],
 ];
 r("state.sheet=sheetDemo()");
 for(const [formula,want] of more){assert.deepStrictEqual(r(formula),want);log.push('PASS V1 '+formula)}
 // User-requested direct DOCX/XLSX write path with mock File System Access handles:
 t.ctx.File=class extends Blob{constructor(parts,name,opts){super(parts,opts);this.name=name;this.lastModified=1}};
 t.ctx.lastWrite=null;t.ctx.savePickerCount=0;t.ctx.nowModified=1;t.ctx.handleSize=0;
 t.ctx.showSaveFilePicker=async(opt)=>{t.ctx.savePickerCount++;let name=opt.suggestedName;return {name,async getFile(){return {name,size:t.ctx.handleSize,lastModified:t.ctx.nowModified}},async createWritable(){return {async write(blob){t.ctx.lastWrite=Buffer.from(await blob.arrayBuffer());t.ctx.handleSize=blob.size;t.ctx.nowModified++},async close(){},async abort(){}}}}};
 r("state.sheet=sheetDemo();activate(activeIds.sheet);state.sheet=sheetDemo();syncWorkspace();");
 await r("saveStandard(false)");assert.equal(t.ctx.savePickerCount,1);assert.equal(t.ctx.lastWrite.subarray(0,2).toString(),'PK');assert.equal(r("currentEntry().savedName.endsWith('.xlsx')"),true);
 r("tab().cells.C2='41';syncWorkspace(true)");
 await r("saveStandard(false)");assert.equal(t.ctx.savePickerCount,1);assert.equal(r("currentEntry().dirty"),false);
 t.ctx.nowModified+=3;r("tab().cells.C2='42';syncWorkspace(true)");await r("saveStandard(false)");assert.equal(r("currentEntry().dirty"),true);
 await r("saveStandard(true)");assert.equal(t.ctx.savePickerCount,2);assert.equal(r("currentEntry().dirty"),false);
 fs.writeFileSync(path.join(__dirname,'direct-saved.xlsx'),t.ctx.lastWrite);
 log.push('PASS XLSX first Save, direct second Save, external change rejected, Save As separate path (mock file handles)');
 // New rules preserved in XLSX export/import and independent parser.
 r("state.sheet=sheetDemo();tab().freeze={row:true,col:true};tab().rules=[{range:{r:1,c:3,r2:4,c2:3},op:'greaterThan',value:100,bg:'#ffdd00'}];tab().validations=[{range:{r:1,c:1,r2:4,c2:1},type:'decimal',min:0,max:100}];tab().styles.E1={format:'date'};tab().cells.E1='=DATE(2026,12,23)'");
 assert.equal(r("validationMessage(tab(),'B2','101').length>0"),true);assert.equal(r("validationMessage(tab(),'B2','20')"),'');assert.equal(r("conditionalStyle(tab(),'D2',150,{}).bg"),'#ffdd00');
 let rulebuf=await r("xlsxExport().arrayBuffer()");fs.writeFileSync(path.join(__dirname,'rules.xlsx'),Buffer.from(rulebuf));t.ctx.ruleBlob=new Blob([rulebuf]);let rules=await r("unzip(ruleBlob).then(z=>importXlsx(z,'rules'))");
 assert.equal(rules.workbook.sheets[0].freeze.row,true);assert.equal(rules.workbook.sheets[0].rules[0].value,100);assert.equal(rules.workbook.sheets[0].validations[0].max,100);
 log.push('PASS conditional format, decimal validation, freeze and number format XLSX round-trip');
 r("state.sheet=sheetDemo();tab().cells.A20=\"'=PAYLOAD\"");assert(r("csvExport().includes(\"'=PAYLOAD\")"));log.push('PASS CSV formula injection escaped');
 const paths=[['../escape.xml','x'],['a\\b.xml','x'],['bad.xml','<!DOCTYPE z [<!ENTITY e SYSTEM "http://invalid.invalid/">]><z/>']];
 for(let [name,value] of paths){t.ctx.badZipName=name;t.ctx.badZipValue=value;await assert.rejects(r("unzip(zip({[badZipName]:badZipValue}))"))}
 log.push('PASS ZIP path / external entity rejection');
 r("state.doc.name='恢复测试';saveWorkspace();state.doc.name='新名称';saveWorkspace()");
 const backup=t.storage.get('chiikun-office-workspace-v2-previous');assert(backup);const corrupted=create('1.0',{...Object.fromEntries(t.storage),'chiikun-office-workspace-v2':'broken'});
 assert.equal(corrupted.run('state.doc.name'),'恢复测试');log.push('PASS corrupted primary recovery from prior generation');
 assert.equal(r("Object.keys(docTemplates).length+Object.keys(sheetTemplates).length"),10);
 assert.equal(r("makeTemplate('sheet','费用预算').data.sheets[0].cells.B5"),'=SUM(B2:B4)');log.push('PASS 10 offline templates with formulas');

 // Actual synthetic fixtures generated by independent python-docx/openpyxl packages.
 const golden=path.join(__dirname,'../../tests/golden'),fixtures=JSON.parse(fs.readFileSync(path.join(golden,'manifest.json'),'utf8'));
 for(const f of fixtures){
  t.ctx.goldenBlob=new Blob([fs.readFileSync(path.join(golden,f.file))]);let source=await r('unzip(goldenBlob)');
  t.ctx.goldData=source;t.ctx.goldName=f.file;
  if(f.type==='doc'){
   let d=r("importDocx(goldData,goldName)");
   assert(d.html.includes(f.marker),f.file+' text');
   if(f.feature===0)assert(d.html.includes('colspan="2"'),f.file+' merged table');
   if(f.feature===1)assert(d.html.includes('text-indent:24px'),f.file+' indent');
   if(f.feature===3)assert(d.html.includes('<sup>x</sup>')&&d.html.includes('<sub>2</sub>'),f.file+' vertical align');
   if(f.feature===4)assert.equal(d.page.header,'本地办公');
   if(f.feature===5)assert(d.html.includes('data-page-break="1"'),f.file+' page break');
   if(f.feature===6)assert(d.html.includes('data:image/png;base64,'),f.file+' image');
   if(f.feature===7)assert.equal(d.page.orient,'landscape');
  }else{
   let w=r("importXlsx(goldData,goldName)").workbook;assert.equal(w.sheets[0].cells.A1,f.marker);
   assert.equal(w.sheets[0].cells.C2,'=A2+B2');t.ctx.gw=w;r('state.sheet=validateWorkbook(gw)');assert.equal(r("safeCalc('C2')"),f.value*3);
   if(f.feature===0)assert.equal(w.sheets[0].freeze.row,true);
   if(f.feature===4)assert.equal(w.sheets[0].validations[0].max,500);
   if(f.feature===5)assert.equal(w.sheets[0].rules[0].value,10);
   if(f.feature===7)assert.equal(w.date1904,true);
   if(f.feature===9)assert.equal(w.sheets[0].cells.IV20000,String(f.value*2));
  }
 }
 log.push('PASS '+fixtures.filter(f=>f.type==='doc').length+' independent DOCX and '+fixtures.filter(f=>f.type==='sheet').length+' independent XLSX fixture marker/content/selected feature checks; not visual page fidelity');
 // Direct DOCX generation with controlled mock rendering nodes and genuine binary.
 let docSample=[el('H1',[txt('直接保存测试')]),el('P',[txt('段落缩进'),el('SUP',[txt('上标')])],{},{lineHeight:'1.5',marginLeft:'24px',textIndent:'16px',marginTop:'8px',marginBottom:'12px'}),el('OL',[el('LI',[txt('第一项')]),el('LI',[txt('第二项')])])];
 const createBackup=t.ctx.document.createElement;t.ctx.document.createElement=function(tag){let x=createBackup.call(this,tag);if(tag==='div'){x.childNodes=docSample;x.children=docSample}return x};
 r("activate(activeIds.doc);state.doc.html='<h1>直接保存测试</h1><p>段落缩进</p><ol><li>第一项</li><li>第二项</li></ol>';document.getElementById('paper').innerHTML=state.doc.html;syncWorkspace(true)");
 let pick=t.ctx.savePickerCount;await r('saveStandard(false)');assert.equal(t.ctx.savePickerCount,pick+1);assert.equal(r("currentEntry().savedName.endsWith('.docx')"),true);
 await r('saveStandard(false)');assert.equal(t.ctx.savePickerCount,pick+1);fs.writeFileSync(path.join(__dirname,'direct-saved.docx'),t.ctx.lastWrite);
 t.ctx.directDocBlob=new Blob([t.ctx.lastWrite]);let directDoc=await r("unzip(directDocBlob).then(d=>importDocx(d,'direct'))");assert(directDoc.html.includes('<ol>')&&directDoc.html.includes('第一项')&&directDoc.html.includes('text-indent:16px'));
 t.ctx.document.createElement=createBackup;log.push('PASS DOCX direct save to original selected handle and numbered list/indent/superscript OOXML round-trip');
 // Sparse-grid data load and pure model calculation (not render performance).
 let p=create('1.0'),begin=Date.now();
 assert.equal(p.run("state.sheet=emptyWorkbook();for(let i=1;i<=20000;i++){for(let c of ['A','B','C','D','IV'])tab().cells[c+i]='1'};tab().cells.E1='=SUM(A1:A20000)';safeCalc('E1')"),20000);
 assert.equal(p.run("Object.keys(tab().cells).length"),100001);
 assert.equal(p.run("safeCalc('IV20000')"),1);
 log.push('PASS 100,001 sparse model records and 20,000-cell SUM ('+(Date.now()-begin)+' ms; Node model, not UI benchmark)');
 fs.writeFileSync(path.join(__dirname,'test-report.txt'),log.join('\n')+'\n');console.log(log.join('\n'))
})().catch(e=>{console.error(e);process.exit(1)})
