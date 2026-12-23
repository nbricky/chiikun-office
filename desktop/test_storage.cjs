'use strict';
const assert=require('node:assert/strict'),fs=require('node:fs/promises'),path=require('node:path'),os=require('node:os');
const {FileStore,RecoveryStore,validateBinary,safeName,checkWorkspace}=require('./storage.cjs');
(async()=>{
 let root=await fs.mkdtemp(path.join(os.tmpdir(),'chiikun-storage-test-'));
 try{
  const src=path.join(__dirname,'../regression/tests/test-output.docx'),b64=(await fs.readFile(src)).toString('base64');
  const xlsx=(await fs.readFile(path.join(__dirname,'../regression/tests/rules.xlsx'))).toString('base64');
  let files=new FileStore(),dest=path.join(root,'中文 空格.docx'),choices=0;
  const request={entry:'doc-1',filename:'工作文档.docx',base64:b64,saveAs:false};
  const choose=async()=>{choices++;return dest};
  assert.equal((await files.save(request,choose)).name,'中文 空格.docx');assert.equal(choices,1);
  await files.save(request,choose);assert.equal(choices,1);assert.equal((await fs.readFile(dest)).toString('base64'),b64);
  console.log('PASS real filesystem DOCX first save and repeated direct save without picker');
  // Same length and same modified time is insufficient: digest change must fail.
  const original=await fs.readFile(dest),st=await fs.stat(dest);let modified=Buffer.from(original);modified[30]^=1;await fs.writeFile(dest,modified);await fs.utimes(dest,st.atime,st.mtime);
  await assert.rejects(files.save(request,choose),/磁盘文件已改变/);assert.deepEqual(await fs.readFile(dest),modified);
  const other=path.join(root,'新副本.docx');await files.save({...request,saveAs:true},async()=>other);assert.deepEqual(await fs.readFile(other),original);
  console.log('PASS conflict detection and Save As preserve external changes');
  let xdest=path.join(root,'预算.xlsx');await files.save({entry:'sheet',filename:'预算.xlsx',base64:xlsx},async()=>xdest);assert.equal((await fs.readFile(xdest)).toString('base64'),xlsx);
  assert.deepEqual(await files.save({entry:'cancel',filename:'取消.xlsx',base64:xlsx},async()=>null),{cancelled:true});
  await assert.rejects(files.save({entry:'bad',filename:'数据.xlsx',base64:xlsx},async()=>path.join(root,'bad.txt')),/扩展名/);
  assert.throws(()=>validateBinary('bad.xlsx',Buffer.from('not zip').toString('base64')));
  assert.throws(()=>safeName('../bad.docx'));assert.throws(()=>safeName('C:\\bad.docx'));
  console.log('PASS actual XLSX write, cancel, bad extension, bad ZIP, unsafe filenames');
  const link=path.join(root,'link.docx');await fs.symlink(other,link);await assert.rejects(files.save({...request,saveAs:true},async()=>link));assert.deepEqual(await fs.readFile(other),original);
  console.log('PASS symbolic-link target blocked');
  const store=new RecoveryStore(path.join(root,'Recovery'));
  const mk=name=>JSON.stringify({version:2,files:[{id:'d',type:'doc',data:{name,html:'<p>test</p>'}}],activeIds:{doc:'d'},view:'doc'});
  await store.put(mk('first'));await store.put(mk('second'));assert.equal(await store.get(),mk('second'));
  await fs.writeFile(store.file,'corrupted');assert.equal(await store.get(),mk('first'));
  assert.throws(()=>checkWorkspace('{"version":2,"files":[]}'));
  await store.put(mk('third'));assert.equal(await store.get(),mk('third'));
  console.log('PASS atomic recovery primary and previous generation, corruption fallback and subsequent save');
  const w=await fs.readdir(root);assert(!w.some(x=>x.endsWith('.tmp')));
  console.log('PASS no abandoned atomic-save temp files');
 }finally{await fs.rm(root,{recursive:true,force:true})}
})().catch(e=>{console.error(e);process.exit(1)});
