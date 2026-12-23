'use strict';
const {contextBridge,ipcRenderer}=require('electron');
contextBridge.exposeInMainWorld('chiikunDesktop',Object.freeze({
 openFile:()=>ipcRenderer.invoke('office:open'),
 saveFile:(request)=>ipcRenderer.invoke('office:save',request),
 workspaceGet:()=>ipcRenderer.invoke('office:workspace-get'),
 workspacePut:(raw)=>ipcRenderer.invoke('office:workspace-put',raw),
 onAssociated:(listener)=>{if(typeof listener==='function'){ipcRenderer.on('office:associated',(_e,value)=>listener(value));return ipcRenderer.invoke('office:editor-ready')}},
 print:()=>ipcRenderer.invoke('office:print'),
 onPrintDone:(listener)=>{if(typeof listener==='function')ipcRenderer.on('office:print-done',()=>listener())}
}));
