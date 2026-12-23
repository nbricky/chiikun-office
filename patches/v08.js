// V0.8: validated ZIP, recoverable local drafts, desktop bridge.
const WORKSPACE_BACKUP_KEY=WORKSPACE_KEY+'-previous';
const DOC_LIMIT=32*1024*1024, RECOVERY_LIMIT=64*1024*1024;
function decodeWorkspace(raw){
 let w=JSON.parse(raw);
 if(!w||w.version!==2||!Array.isArray(w.files)||w.files.length>60||!w.files.length)throw Error('无效工作区');
 let ids=new Set(),valid=[];
 for(const f of w.files){
  if(!f||typeof f.id!=='string'||!f.id||f.id.length>100||ids.has(f.id)||!['doc','sheet'].includes(f.type)||!f.data)throw Error('无效工作区条目');
  ids.add(f.id);
  let data=f.type==='sheet'?validateWorkbook(f.data):{name:String(f.data.name||'恢复文档').slice(0,100),html:sanitize(String(f.data.html||'<p><br></p>')),page:cleanPage(f.data.page),margin:['normal','narrow','wide'].includes(f.data.margin)?f.data.margin:'normal'};
  if(f.type==='doc'&&data.html.length>DOC_LIMIT)throw Error('文档超出限制');
  valid.push({id:f.id,type:f.type,data,closed:!!f.closed,dirty:!!f.dirty,savedName:typeof f.savedName==='string'?f.savedName.slice(0,220):undefined,updated:Number.isFinite(f.updated)?f.updated:Date.now()});
 }
 let act={};for(let t of ['doc','sheet']){
  let f=valid.find(f=>f.type===t&&!f.closed&&f.id===w.activeIds?.[t])||valid.find(f=>f.type===t&&!f.closed);
  if(!f){if(valid.length>=60)throw Error('工作区超出文件数限制');f=makeEntry(t,t==='doc'?emptyDoc():emptyWorkbook());valid.push(f)}
  act[t]=f.id;
 }
 return {version:2,files:valid,activeIds:act,view:['home','doc','sheet'].includes(w.view)?w.view:'home'};
}
function applyRecovered(w){
 files=w.files;activeIds=w.activeIds;restoredView=w.view;
 for(let t of ['doc','sheet'])state[t]=files.find(f=>f.id===activeIds[t]).data;
 filesHandles.clear();runtime.clear();history=[];redo=[];
}
let restoredBackup=false,recoveryInitialized=false,desktopReady=false,nativeRecoveryReady=false,desktopWrite=Promise.resolve(),lastDesktopSnapshot='';
function recoverySnapshot(){syncWorkspace();return JSON.stringify({version:2,files,activeIds,view})}
function writeBrowserSnapshot(data){
 let prev=localStorage.getItem(WORKSPACE_KEY);
 if(prev===data)return;
 // Preserve old primary until the new write succeeds; the backup is best-effort.
 if(prev&&prev.length<2*1024*1024){try{decodeWorkspace(prev);localStorage.setItem(WORKSPACE_BACKUP_KEY,prev)}catch{}}
 try{localStorage.setItem(WORKSPACE_KEY,data)}catch(first){
  // localStorage quotas differ; retry without the optional backup, never delete primary.
  try{localStorage.removeItem(WORKSPACE_BACKUP_KEY)}catch{}
  localStorage.setItem(WORKSPACE_KEY,data)
 }
}
const v07SaveWorkspace=saveWorkspace;
saveWorkspace=function(){
 clearTimeout(workspaceTimer);
 let data;try{data=recoverySnapshot();if(data.length>RECOVERY_LIMIT)throw Error('工作区超过恢复大小限制')}
 catch(e){storageOK=false;notify('自动恢复失败：'+e.message);return}
 let localOK=false;
 try{writeBrowserSnapshot(data);localOK=true}catch{}
 const label=()=>{let d=$('draftState');if(d)d.textContent=storageOK?'本地恢复已保存 · '+(currentEntry()?.dirty?'尚未保存文件':'文件已保存'):'恢复副本未确认，请保存文件'};
 if(desktopReady||nativeRecoveryReady){
  if(data===lastDesktopSnapshot){storageOK=true;label();return}
  storageOK=localOK;label();
  desktopWrite=desktopWrite.catch(()=>{}).then(async()=>{try{
   if(desktopReady)await window.chiikunDesktop.workspacePut(data);else await nativeRequest('workspacePut',{raw:data});lastDesktopSnapshot=data;storageOK=true;label()
  }catch(e){storageOK=localOK;label();notify('桌面恢复文件写入失败，请单独保存文件：'+e.message)}});
 }else{storageOK=localOK;label();if(!localOK)notify('本地恢复未保存，请导出工作区备份')}
};
function recoverBeforeStartup(){
 for(let k of [WORKSPACE_KEY,WORKSPACE_BACKUP_KEY]){
  try{let raw=localStorage.getItem(k);if(!raw)continue;applyRecovered(decodeWorkspace(raw));restoredBackup=k===WORKSPACE_BACKUP_KEY;break}catch{}
 }
 recoveryInitialized=true;
}
function bytes64(b){let parts=[];for(let i=0;i<b.length;i+=16384)parts.push(String.fromCharCode(...b.subarray(i,i+16384)));return btoa(parts.join(''))}
function fileBlobFor(ext){
 if(view==='doc'){
  if(ext==='ckdoc')return new Blob([nativePayload('doc')],{type:'application/json'});
  if(ext==='docx')return docxExport();
  if(ext==='txt')return new Blob([$ ('paper').innerText||''],{type:'text/plain'});
  if(ext==='html')return new Blob(['<!doctype html><meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="default-src \'none\';style-src \'unsafe-inline\';img-src data:"><title>'+escapeHTML(state.doc.name)+'</title>'+sanitize(state.doc.html)],{type:'text/html'});
 }else if(view==='sheet'){
  if(ext==='cksheet')return new Blob([nativePayload('sheet')],{type:'application/json'});
  if(ext==='xlsx')return xlsxExport();
  if(ext==='csv')return new Blob([csvExport()],{type:'text/csv'});
 }
 throw Error('不支持的格式')
}
async function desktopSave(ext,saveAs=false){
 if(view==='home')return;retainRuntime();let f=currentEntry(),t=view,canonical=nativePayload(t);
 try{let blob=fileBlobFor(ext);if(blob.size>DOC_LIMIT)throw Error('文件超过32 MB，请缩小或拆分');
 let res=await window.chiikunDesktop.saveFile({entry:f.id,filename:fileBase()+'.'+ext,base64:bytes64(new Uint8Array(await blob.arrayBuffer())),saveAs:!!saveAs});
 if(res.cancelled)return;
 // Only native editable formats and OOXML can be marked saved; plain export is not a lossless save.
 if(['ckdoc','cksheet'].includes(ext)&&currentEntry(t)===f&&nativePayload(t)===canonical)f.dirty=false;
 saveWorkspace();renderFileTabs();notify('已写入 '+res.name+(ext==='docx'||ext==='xlsx'?' · 兼容格式副本，原生工作区保留':''))
 }catch(e){notify('保存失败：'+e.message)}
}
function attachDesktop(){
 desktopReady=true;
 $('openFile').onclick=async()=>{try{let res=await window.chiikunDesktop.openFile();if(res.cancelled)return;await associatedFile(res.name,res.base64)}catch(e){notify('打开失败：'+e.message)}};
 saveDisk=saveStandard;
 let old=exportFile;exportFile=function(ext){if(['ckdoc','cksheet','docx','xlsx','csv','txt','html'].includes(ext)){closeModal();return desktopSave(ext,true)}return old(ext)};
 window.chiikunDesktop.onAssociated(({name,base64})=>associatedFile(name,base64));
 if(window.chiikunDesktop.print){window.chiikunDesktop.onPrintDone(()=>{document.body.classList.remove('print-mode');$('activePrintCSS')?.remove();printLayer.replaceChildren()});window.print=()=>window.chiikunDesktop.print().catch(e=>{notify('打印失败：'+e.message);document.body.classList.remove('print-mode');$('activePrintCSS')?.remove();printLayer.replaceChildren()})}
}
async function startV08(){
 recoverBeforeStartup();
 if(window.chiikunDesktop){
  try{
   let raw=await window.chiikunDesktop.workspaceGet();
   if(raw)applyRecovered(decodeWorkspace(raw));
   attachDesktop()
  }catch(e){notify('桌面恢复数据读取失败；使用浏览器恢复副本：'+e.message)}
 }else if(nativeTransport==='mac'){
  try{let res=await nativeRequest('workspaceGet');if(res.raw)applyRecovered(decodeWorkspace(res.raw));nativeRecoveryReady=true}catch(e){notify('原生恢复文件读取失败：'+e.message)}
 }
 setView(preferences.startup==='last'?restoredView:preferences.startup);persist(true);
 if(restoredBackup)notify('已从上一份本地恢复副本恢复工作区，请检查并保存文件');
 if(nativeTransport==='mac')try{await nativeRequest('editorReady')}catch(e){notify('关联打开初始化失败：'+e.message)}
}
// Direct standard-file saving: Ctrl/Cmd+S, Save As, subsequent writes to same handle.
const standardHandles=new Map(),savingEntries=new Set();
async function verifyStandardBlob(blob,ext){
 if(blob.size>DOC_LIMIT)throw Error('生成文件超过32 MB，请拆分文件');
 if(ext==='docx'||ext==='xlsx'){
  let z=await unzip(blob),path=ext==='docx'?'word/document.xml':'xl/workbook.xml';
  if(!z['[Content_Types].xml']||!z[path])throw Error('生成文件缺少必要的 Office 部件');
  parseXML(z[path]);
 }
}
async function fileFingerprint(file){let digest='';if(typeof file.arrayBuffer==='function'&&window.crypto?.subtle){let a=await window.crypto.subtle.digest('SHA-256',await file.arrayBuffer());digest=Array.from(new Uint8Array(a),b=>b.toString(16).padStart(2,'0')).join('')}return {size:file.size,modified:file.lastModified,digest}}
function standardDialog(ext){return {suggestedName:fileBase()+'.'+ext,types:[{description:ext==='docx'?'Word 文档 (.docx)':'Excel 工作簿 (.xlsx)',accept:{[ext==='docx'?'application/vnd.openxmlformats-officedocument.wordprocessingml.document':'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet']:['.'+ext]}}]}}
async function saveStandard(asNew=false){
 if(view==='home')return;if(view==='sheet')commitEdit();else docChanged();retainRuntime();
 const f=currentEntry(),t=view,ext=t==='doc'?'docx':'xlsx',id=f.id,filename=fileBase()+'.'+ext;
 if(savingEntries.has(id)){notify('正在保存，请稍候');return}savingEntries.add(id);
 const canonical=nativePayload(t);
 try{
  const blob=fileBlobFor(ext);
  let selectedHandle=null;
  if(!desktopReady&&!nativeTransport&&window.showSaveFilePicker&&(asNew||!standardHandles.has(id)))selectedHandle=await window.showSaveFilePicker(standardDialog(ext));
  await verifyStandardBlob(blob,ext);
  let name;
  if(window.chiikunDesktop&&desktopReady){
   const res=await window.chiikunDesktop.saveFile({entry:id,filename,base64:bytes64(new Uint8Array(await blob.arrayBuffer())),saveAs:!!asNew});
   if(res.cancelled)return;name=res.name;
  }else if(nativeTransport==='mac'||nativeTransport==='windows'){
   const res=await nativeRequest('saveStandard',{entry:id,filename,base64:bytes64(new Uint8Array(await blob.arrayBuffer())),asNew:!!asNew});
   if(res.cancelled)return;name=res.name;
  }else if(window.showSaveFilePicker){
   let prev=!asNew?standardHandles.get(id):null,handle;
   if(prev){
    let file=await prev.handle.getFile(),now=await fileFingerprint(file);
    if(now.size!==prev.size||now.modified!==prev.modified||(prev.digest&&now.digest!==prev.digest))throw Error('磁盘文件已经被其他程序修改，请另存为新文件');
    handle=prev.handle;
   }else handle=selectedHandle;
   if(!handle||!handle.name.toLowerCase().endsWith('.'+ext))throw Error('请选择正确的 .'+ext+' 扩展名');
   let writable=await handle.createWritable();
   try{await writable.write(blob);await writable.close()}catch(e){try{await writable.abort()}catch{}throw e}
   let now=await handle.getFile();standardHandles.set(id,{handle,...await fileFingerprint(now)});name=now.name;
  }else{
   notify('此浏览器不支持直接写入，请使用桌面版或在更多格式中下载副本；当前文件仍未保存。');return
  }
  // Keep an independent recoverable workspace; this preserves any CHiiKUN-only metadata.
  if(currentEntry(t)===f&&nativePayload(t)===canonical)f.dirty=false;
  f.savedName=name;saveWorkspace();renderFileTabs();notify('已保存 '+name)
 }catch(e){if(e.name!=='AbortError')notify('保存失败：'+e.message)}finally{savingEntries.delete(id)}
}
function otherFormatDialog(){
 if(view==='home')return;retainRuntime();
 let options=view==='doc'?[['ckdoc','CHiiKUN 恢复文件'],['html','HTML 网页'],['txt','TXT 文本'],['pdf','打印 / PDF']]:[['cksheet','CHiiKUN 恢复文件'],['csv','CSV（当前工作表）'],['pdf','打印 / PDF']];
 modal('更多格式',options.map(([ext,label])=>'<button class="btn outline" data-aux-format="'+ext+'">'+label+'</button>').join(' '),[{label:'关闭',run:closeModal}]);
 for(let b of $('modalContent').querySelectorAll('[data-aux-format]'))b.onclick=()=>{let ext=b.dataset.auxFormat;closeModal();if(ext==='pdf')printCurrent();else exportFile(ext)}
}
function configureDirectSave(){
 $('saveFile').textContent='保存';$('saveFile').title='保存 DOCX / XLSX（Ctrl/Cmd+S）';
 $('saveFile').onclick=()=>saveStandard(false);
 fileSaveButton.textContent='另存为';fileSaveButton.title='另存为新的 DOCX 或 XLSX 文件';fileSaveButton.onclick=()=>saveStandard(true);
 const other=document.createElement('button');other.className='btn';other.textContent='更多格式';other.title='原生备份、PDF、文本或 CSV 副本';other.onclick=otherFormatDialog;$('saveFile').after(other);
 saveDisk=saveStandard;
 document.addEventListener('keydown',e=>{if((e.ctrlKey||e.metaKey)&&e.shiftKey&&e.key.toLowerCase()==='s'){e.preventDefault();e.stopImmediatePropagation();saveStandard(true)}},true)
}
