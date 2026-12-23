'use strict';
// All paths are selected and retained by the host. No renderer path API.
const fs=require('node:fs/promises'), path=require('node:path'), crypto=require('node:crypto');
const LIMIT=32*1024*1024,RECOVERY_LIMIT=64*1024*1024;
const FORMATS=new Set(['docx','xlsx','ckdoc','cksheet','txt','html','csv','tsv','json']);
function sha(data){return crypto.createHash('sha256').update(data).digest('hex')}
function safeName(name){
 if(typeof name!=='string'||!name||name.length>220||name!==path.basename(name)||/[\\/\0\r\n<>:"|?*]/.test(name)||!FORMATS.has(path.extname(name).slice(1).toLowerCase()))throw Error('无效文件名或扩展名');
 return name
}
function validateBinary(name,b64){
 safeName(name);if(typeof b64!=='string'||b64.length>Math.ceil(LIMIT*4/3)+4||!/^[A-Za-z0-9+/]*={0,2}$/.test(b64)||b64.length%4)throw Error('无效或过大的保存数据');
 const b=Buffer.from(b64,'base64'),ext=path.extname(name).slice(1).toLowerCase();
 if(b.length>LIMIT||b.toString('base64')!==b64)throw Error('无效 Base64 数据');
 if(['docx','xlsx'].includes(ext)&&!(b.length>30&&b.readUInt32LE(0)===0x04034b50))throw Error('Office ZIP 文件头不正确');
 if(['ckdoc','cksheet'].includes(ext)){const x=JSON.parse(b.toString('utf8'));if(x.format!==(ext==='ckdoc'?'chiikun-doc-v1':'chiikun-sheet-v1'))throw Error('无效原生备份文件')}
 return b
}
async function snapshot(file){
 let st=await fs.lstat(file);if(st.isSymbolicLink()||!st.isFile()||st.size>LIMIT)throw Error('文件已改变或不是普通文件');
 let data=await fs.readFile(file);return {file,size:st.size,modified:st.mtimeMs,hash:sha(data)}
}
async function unchanged(old){let now=await snapshot(old.file);if(now.size!==old.size||now.modified!==old.modified||now.hash!==old.hash)throw Error('磁盘文件已改变，请另存为');return now}
async function atomicWrite(file,data,{mode=0o600,expected=null}={}){
 const dir=path.dirname(file),temp=path.join(dir,'.chiikun-'+crypto.randomUUID()+'.tmp');
 let fd,committed=false;
 try{
  fd=await fs.open(temp,'wx',mode);await fd.writeFile(data);await fd.sync();await fd.close();fd=null;
  // Recheck immediately before rename. Still not a full multi-process locking protocol.
  if(expected)await unchanged(expected);
  else {try{let st=await fs.lstat(file);if(st.isSymbolicLink()||!st.isFile())throw Error('目标不是普通文件')}catch(e){if(e.code!=='ENOENT')throw e}}
  await fs.rename(temp,file);committed=true;
  try{let d=await fs.open(dir,'r');try{await d.sync()}finally{await d.close()}}catch{/* some Windows filesystems cannot fsync a directory */}
 }finally{if(fd)await fd.close().catch(()=>{});if(!committed)await fs.unlink(temp).catch(()=>{})}
}
function checkWorkspace(raw){
 if(typeof raw!=='string'||Buffer.byteLength(raw,'utf8')>RECOVERY_LIMIT)throw Error('恢复文件超过64 MB');
 const w=JSON.parse(raw);
 if(w.version!==2||!Array.isArray(w.files)||!w.files.length||w.files.length>60||!w.activeIds||typeof w.activeIds!=='object')throw Error('无效工作区');
 let ids=new Set();
 for(let f of w.files){if(!f||typeof f.id!=='string'||!f.id||f.id.length>100||ids.has(f.id)||!['doc','sheet'].includes(f.type)||!f.data||typeof f.data.name!=='string')throw Error('工作区条目无效');ids.add(f.id);
  if(f.type==='doc'&&typeof f.data.html!=='string')throw Error('文档无效');
  if(f.type==='sheet'&&(!Array.isArray(f.data.sheets)||!f.data.sheets.length||f.data.sheets.length>100))throw Error('工作簿无效')
 }return raw
}
class RecoveryStore{
 constructor(dir){this.dir=dir;this.file=path.join(dir,'workspace-v2.json');this.backup=path.join(dir,'workspace-v2.previous.json');this.queue=Promise.resolve()}
 async readOne(p){let st=await fs.lstat(p);if(st.isSymbolicLink()||!st.isFile()||st.size>RECOVERY_LIMIT)throw Error('无效恢复文件');return checkWorkspace(await fs.readFile(p,'utf8'))}
 async get(){for(let f of [this.file,this.backup]){try{return await this.readOne(f)}catch{}}return null}
 put(raw){checkWorkspace(raw);
  const write=async()=>{await fs.mkdir(this.dir,{recursive:true,mode:0o700});let prev=null;try{prev=await this.readOne(this.file)}catch{}if(prev===raw)return;if(prev)await atomicWrite(this.backup,prev);await atomicWrite(this.file,raw)};
  this.queue=this.queue.catch(()=>{}).then(write);return this.queue
 }
}
class FileStore{
 constructor(){this.entries=new Map();this.busy=new Set()}
 async save(request,choose){
  if(!request||typeof request.entry!=='string'||!request.entry||request.entry.length>100)throw Error('无效文件条目');
  const name=safeName(request.filename),ext=path.extname(name).toLowerCase(),key=request.entry+':'+ext,bytes=validateBinary(name,request.base64);
  if(this.busy.has(key))throw Error('正在保存');this.busy.add(key);
  try{
   const old=!request.saveAs?this.entries.get(key):null;
   let dest=old?.file;
   if(!dest){dest=await choose(name);if(!dest)return {cancelled:true};if(!path.isAbsolute(dest)||path.extname(dest).toLowerCase()!==ext)throw Error('请选择正确的文件扩展名')}
   await atomicWrite(dest,bytes,{expected:old});const now=await snapshot(dest);this.entries.set(key,now);return {name:path.basename(dest)}
  }finally{this.busy.delete(key)}
 }
}
module.exports={FileStore,RecoveryStore,atomicWrite,validateBinary,safeName,checkWorkspace,sha,LIMIT};
