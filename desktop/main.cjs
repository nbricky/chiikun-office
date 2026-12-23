'use strict';
const {app,BrowserWindow,session,protocol,ipcMain,dialog,Menu}=require('electron');
const path=require('node:path'),fs=require('node:fs/promises');
const {FileStore,RecoveryStore,LIMIT}=require('./storage.cjs');
const ROOT='chiikun-office://app/index.html';
const OFFICE_TYPES=['docx','xlsx','ckdoc','cksheet','csv','tsv','txt','html','htm','json','pdf'];
protocol.registerSchemesAsPrivileged([{scheme:'chiikun-office',privileges:{standard:true,secure:true,supportFetchAPI:false,corsEnabled:false,allowServiceWorkers:false}}]);
// Disable background browser features. Application request interception below is the enforceable resource boundary.
for(const f of ['disable-background-networking','disable-component-update','disable-sync','disable-domain-reliability','disable-client-side-phishing-detection','no-pings'])app.commandLine.appendSwitch(f);
let win=null,files=new FileStore(),recovery,ready=false,pending=[];
const isOffice=u=>u===ROOT;
function senderOK(e){return !!win&&!win.isDestroyed()&&e.sender===win.webContents&&isOffice(e.senderFrame?.url)}
function guarded(channel,fn){ipcMain.handle(channel,async(e,arg)=>{if(!senderOK(e))throw Error('不可信的文件请求');return fn(arg)})}
async function readSelected(file){
 let ext=path.extname(file).slice(1).toLowerCase(),stat=await fs.lstat(file);
 if(!OFFICE_TYPES.includes(ext)||!stat.isFile()||stat.isSymbolicLink()||stat.size>(ext==='pdf'?100*1024*1024:LIMIT))throw Error('文件不受支持或超过大小上限');
 return {name:path.basename(file),base64:(await fs.readFile(file)).toString('base64')}
}
async function flushAssociated(){
 if(!ready||!win||win.isDestroyed())return;
 while(pending.length){let p=pending.shift();try{win.webContents.send('office:associated',await readSelected(p))}catch(e){dialog.showErrorBox('无法打开文件',e.message)}}
}
function enqueue(p){if(typeof p==='string'&&path.isAbsolute(p)&&OFFICE_TYPES.includes(path.extname(p).slice(1).toLowerCase())&&pending.length<20){pending.push(p);flushAssociated()}}
app.on('open-file',(event,p)=>{event.preventDefault();enqueue(p)});
if(!app.requestSingleInstanceLock())app.quit();else app.on('second-instance',(_e,args)=>{args.forEach(enqueue);if(win){if(win.isMinimized())win.restore();win.focus()}});
async function launch(){
 const ses=session.fromPartition('persist:chiikun-office-v1');
 ses.protocol.handle('chiikun-office',async req=>{
  if(req.url!==ROOT||req.method!=='GET')return new Response('Not found',{status:404});
  return new Response(await fs.readFile(path.join(__dirname,'office.html')),{headers:{'Content-Type':'text/html; charset=utf-8','Cache-Control':'no-store','Content-Security-Policy':"default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data: blob:; connect-src 'none'; frame-src blob: about:; object-src blob:; base-uri 'none'; form-action 'none'"}});
 });
 ses.webRequest.onBeforeRequest((details,callback)=>callback({cancel:!(details.url===ROOT||details.url.startsWith('blob:chiikun-office://app/')||details.url.startsWith('data:')||details.url==='about:blank')}));
 ses.setPermissionRequestHandler((_,permission,callback)=>callback(false));
 ses.setPermissionCheckHandler(()=>false);
 ses.on('will-download',(_event,item)=>{if(!(item.getURL().startsWith('blob:chiikun-office://app/')))item.cancel()});
 recovery=new RecoveryStore(path.join(app.getPath('userData'),'Recovery'));
 win=new BrowserWindow({title:'CHiiKUN Office V1.0 RC1',width:1440,height:900,minWidth:900,minHeight:620,autoHideMenuBar:true,webPreferences:{preload:path.join(__dirname,'preload.cjs'),session:ses,sandbox:true,nodeIntegration:false,contextIsolation:true,webSecurity:true,allowRunningInsecureContent:false,devTools:false}});
 win.webContents.setWindowOpenHandler(()=>({action:'deny'}));
 win.webContents.on('will-navigate',(e,url)=>{if(!isOffice(url))e.preventDefault()});
 win.webContents.on('will-frame-navigate',(e,details)=>{let url=typeof details==='string'?details:details?.url||e.url;if(url&&!isOffice(url)&&url!=='about:blank'&&!url.startsWith('blob:chiikun-office://app/'))e.preventDefault()});
 win.webContents.on('will-attach-webview',e=>e.preventDefault());
 win.webContents.on('did-finish-load',()=>{ready=false});
 win.webContents.on('will-prevent-unload',event=>{
  const answer=dialog.showMessageBoxSync(win,{type:'warning',buttons:['返回编辑','仍然退出'],defaultId:0,cancelId:0,message:'仍有未保存文件或恢复副本未确认，确定退出吗？'});
  if(answer===1)event.preventDefault()
 });
 guarded('office:open',async()=>{
  let r=await dialog.showOpenDialog(win,{properties:['openFile'],filters:[{name:'办公文件',extensions:OFFICE_TYPES}]});
  return r.canceled?{cancelled:true}:readSelected(r.filePaths[0])
 });
 guarded('office:save',r=>files.save(r,async name=>{
  let ext=path.extname(name).slice(1),v=await dialog.showSaveDialog(win,{defaultPath:name,filters:[{name:ext.toUpperCase()+' 文件',extensions:[ext]}]});
  return v.canceled?null:v.filePath
 }));
 guarded('office:workspace-get',()=>recovery.get());guarded('office:editor-ready',()=>{ready=true;flushAssociated();return true});guarded('office:workspace-put',r=>recovery.put(r));
 guarded('office:print',()=>new Promise(resolve=>win.webContents.print({printBackground:true},(success,reason)=>{win.webContents.send('office:print-done');resolve({success,reason})})));
 Menu.setApplicationMenu(Menu.buildFromTemplate([{label:'文件',submenu:[{role:'quit'}]},{role:'editMenu'},{role:'windowMenu'}]));
 await win.loadURL(ROOT);process.argv.slice(1).forEach(enqueue);
}
app.whenReady().then(launch).catch(e=>{dialog.showErrorBox('启动失败',e.message);app.quit()});
app.on('window-all-closed',()=>app.quit());
