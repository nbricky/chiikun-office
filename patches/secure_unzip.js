async function unzip(file){
 const LIMIT=64*1024*1024;
 if(file.size>32*1024*1024||file.size<22)throw Error('ZIP 文件大小无效或超过32 MB');
 let bytes=new Uint8Array(await file.arrayBuffer()),d=new DataView(bytes.buffer),e=-1;
 const check=(p,n)=>{if(!Number.isSafeInteger(p)||p<0||n<0||p+n>bytes.length)throw Error('ZIP 长度损坏')};
 for(let p=bytes.length-22;p>=Math.max(0,bytes.length-65557);p--)if(d.getUint32(p,true)===0x06054b50&&p+22+d.getUint16(p+20,true)===bytes.length){e=p;break}
 if(e<0)throw Error('无法识别 Office ZIP 格式');
 let count=d.getUint16(e+10,true),p=d.getUint32(e+16,true),cdSize=d.getUint32(e+12,true);
 if(d.getUint16(e+4,true)||d.getUint16(e+6,true)||d.getUint16(e+8,true)!==count||!count||count>2000||p+cdSize!==e)throw Error('不支持多卷/ZIP64 或损坏的 ZIP 目录');
 let cdStart=p,out=Object.create(null),total=0,seen=new Set();
 for(let i=0;i<count;i++){
  check(p,46);if(p+46>e||d.getUint32(p,true)!==0x02014b50)throw Error('ZIP 目录损坏');
  let flags=d.getUint16(p+8,true),method=d.getUint16(p+10,true),crc=d.getUint32(p+16,true),size=d.getUint32(p+20,true),usize=d.getUint32(p+24,true),nl=d.getUint16(p+28,true),ex=d.getUint16(p+30,true),co=d.getUint16(p+32,true),lo=d.getUint32(p+42,true);
  check(p+46,nl+ex+co);if(!nl||p+46+nl+ex+co>e)throw Error('ZIP 目录截断');
  let name=decoder.decode(bytes.slice(p+46,p+46+nl));p+=46+nl+ex+co;
  if(name.startsWith('/')||/[\\:\x00]/.test(name)||name.split('/').some(x=>x==='..'||x==='.')||seen.has(name))throw Error('不安全或重复的 ZIP 条目：'+name.slice(0,100));seen.add(name);
  total+=usize;if(total>LIMIT||flags&0x41||size===0xffffffff||usize===0xffffffff||(usize>4*1024*1024&&usize>Math.max(size,1)*300))throw Error('ZIP 解压超限、异常压缩比或已加密');
  check(lo,30);if(lo+30>cdStart||d.getUint32(lo,true)!==0x04034b50||d.getUint16(lo+8,true)!==method)throw Error('ZIP 内容损坏');
  let ln=d.getUint16(lo+26,true),lx=d.getUint16(lo+28,true),st=lo+30+ln+lx;
  check(lo+30,ln+lx);if(decoder.decode(bytes.slice(lo+30,lo+30+ln))!==name||st+size>cdStart)throw Error('ZIP 本地条目不匹配');
  if(!/\.(xml|rels)$/i.test(name)&&!/^word\/media\/[^/]+\.(png|jpe?g|gif|webp)$/i.test(name))continue;
  let chunk=bytes.slice(st,st+size);
  if(method===8){
   if(!window.DecompressionStream)throw Error('运行时不支持 DEFLATE 解压，请使用新版桌面应用');
   let reader=new Blob([chunk]).stream().pipeThrough(new DecompressionStream('deflate-raw')).getReader(),pieces=[],len=0;
   while(true){let {done,value}=await reader.read();if(done)break;len+=value.length;if(len>usize||len>LIMIT){await reader.cancel();throw Error('异常解压大小')}pieces.push(value)}
   chunk=new Uint8Array(len);let off=0;for(let v of pieces){chunk.set(v,off);off+=v.length}
  }else if(method!==0)throw Error('不支持的 ZIP 压缩方式');
  if(chunk.length!==usize||crc32(chunk)!==crc)throw Error('ZIP CRC 或长度不匹配');
  if(/\.(xml|rels)$/i.test(name)){let x=decoder.decode(chunk);if(/<!DOCTYPE|<!ENTITY/i.test(x))throw Error('禁止 XML 外部实体和文档类型声明');out[name]=x}else out[name]=chunk
 }
 if(p!==e)throw Error('ZIP 目录长度不匹配');return out
}
