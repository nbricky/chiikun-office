// V0.9: professional paragraph settings, accurate repeated find, document stats.
function docSelectedBlocks(){
 const p=$('paper');let els=[...p.querySelectorAll('p,h1,h2,h3,h4,h5,h6,li,blockquote')].filter(e=>{try{return lastRange?.intersectsNode(e)}catch{return false}});
 if(!els.length){let n=lastRange?.startContainer,e=(n?.nodeType===1?n:n?.parentElement)?.closest('p,h1,h2,h3,h4,h5,h6,li,blockquote,td,th');if(e&&p.contains(e))els=[e]}
 return els
}
function applyParagraphLayout(settings){
 let els=docSelectedBlocks();if(!els.length)return notify('请将光标放在段落内');
 for(let el of els){
  el.style.textIndent=settings.first+'px';el.style.marginLeft=settings.left+'px';el.style.marginRight=settings.right+'px';
  el.style.marginTop=settings.before+'px';el.style.marginBottom=settings.after+'px';el.style.lineHeight=String(settings.line)
 }
 docChanged()
}
function paragraphDialog(){
 let e=docSelectedBlocks()[0],st=e?.style||{};
 modal('段落设置','<label>首行缩进（px）<input type="number" min="0" max="96" id="pIndent"></label><label>左缩进（px）<input type="number" min="0" max="160" id="pLeft"></label><label>右缩进（px）<input type="number" min="0" max="160" id="pRight"></label><label>段前（px）<input type="number" min="0" max="100" id="pBefore"></label><label>段后（px）<input type="number" min="0" max="100" id="pAfter"></label><label>行距倍数<input type="number" min="1" max="3" step="0.25" id="pLine"></label>',[{label:'取消',run:closeModal},{label:'应用',primary:true,run:()=>{
  let values=['pIndent','pLeft','pRight','pBefore','pAfter','pLine'].map(x=>Number($(x).value)),max=[96,160,160,100,100,3],min=[0,0,0,0,0,1];if(values.some((v,i)=>!Number.isFinite(v)||v<min[i]||v>max[i]))return notify('段落参数超出范围');
  closeModal();applyParagraphLayout({first:values[0],left:values[1],right:values[2],before:values[3],after:values[4],line:values[5]})
 }}]);
 for(let [id,key,def] of [['pIndent','textIndent',0],['pLeft','marginLeft',0],['pRight','marginRight',0],['pBefore','marginTop',0],['pAfter','marginBottom',8],['pLine','lineHeight',1.5]])$(id).value=String(parseFloat(st[key])||def)
}
function documentStats(text){return {chars:Array.from(text.replace(/\s/g,'')).length,words:(text.match(/\p{Script=Han}|[\p{L}\p{N}]+(?:['’-][\p{L}\p{N}]+)*/gu)||[]).length,paragraphs:text.split(/\n+/).filter(x=>x.trim()).length}}
function wordStatsDialog(){let x=documentStats($('paper').innerText||'');modal('文档统计','<p>字数（中文按字、其他语言按连续词计）：<b>'+x.words+'</b></p><p>非空白字符：'+x.chars+'</p><p>非空文本段：'+x.paragraphs+'</p>',[{label:'关闭',run:closeModal}])}
let findState={query:'',index:-1,entry:''};
function docFindMatches(query,ignoreCase=false){
 let walker=document.createTreeWalker($('paper'),NodeFilter.SHOW_TEXT),n,out=[],q=ignoreCase?query.toLocaleLowerCase():query;
 if(!q)return out;
 while((n=walker.nextNode())){let src=ignoreCase?n.data.toLocaleLowerCase():n.data;for(let i=src.indexOf(q);i>=0;i=src.indexOf(q,i+q.length))out.push({node:n,index:i,length:query.length})}
 return out
}
function docFindDialog(){
 modal('查找与替换','<label>查找<input id="findText" autocomplete="off"></label><label>替换为<input id="replaceText" autocomplete="off"></label><label><input type="checkbox" id="findIgnore"> 忽略大小写（通常用于英文）</label><p>按连续文本节点匹配，不跨不同格式节点。</p>',[{label:'关闭',run:closeModal},{label:'查找下一处',run:()=>{
  let q=$('findText').value,ignore=$('findIgnore').checked,m=docFindMatches(q,ignore);if(!m.length)return notify('未找到匹配');
  let sig=q+':'+ignore;if(findState.query!==sig||findState.entry!==activeIds.doc)findState={query:sig,index:-1,entry:activeIds.doc};
  let x=m[findState.index=(findState.index+1)%m.length];closeModal();let r=document.createRange();r.setStart(x.node,x.index);r.setEnd(x.node,x.index+x.length);$('paper').focus();getSelection().removeAllRanges();getSelection().addRange(r);x.node.parentElement.scrollIntoView({block:'center'});notify('第 '+(findState.index+1)+' / '+m.length+' 处')
 }},{label:'全部替换',primary:true,run:()=>{
  let q=$('findText').value,repl=$('replaceText').value,m=docFindMatches(q,$('findIgnore').checked);if(!q)return;
  // Reverse traversal preserves offsets within each text node.
  for(let x of m.reverse())x.node.replaceData(x.index,x.length,repl);
  findState.index=-1;closeModal();docChanged();notify('已替换 '+m.length+' 处')
 }}]);$('findText').value=findState.query.split(':')[0]||''
}
function installDocV09(){
 makeDocTool('段落',paragraphDialog);makeDocTool('字数',wordStatsDialog);makeDocTool('上标',()=>command('superscript'));makeDocTool('下标',()=>command('subscript'));$('docFind').onclick=docFindDialog
}
// Editable OOXML single-level numbering definitions, separate list instances.
let docxLists=[];
function writeDocxList(el,paragraph){
 const id=docxLists.length+1;docxLists.push({id,decimal:el.tagName==='OL'});
 return [...el.children].filter(li=>li.tagName==='LI').map(li=>{
  let nested=[...li.children].filter(c=>c.tagName==='OL'||c.tagName==='UL'),copy=li;
  if(nested.length&&li.cloneNode){copy=li.cloneNode(true);for(let c of [...copy.children])if(c.tagName==='OL'||c.tagName==='UL')c.remove()}
  return paragraph(copy,'',id)+nested.map(l=>writeDocxList(l,paragraph)).join('')
 }).join('')
}
function numberingPart(){
 if(!docxLists.length)return '';
 return decl+'<w:numbering xmlns:w="'+W+'">'+[false,true].map((decimal,i)=>'<w:abstractNum w:abstractNumId="'+i+'"><w:multiLevelType w:val="singleLevel"/><w:lvl w:ilvl="0"><w:start w:val="1"/><w:numFmt w:val="'+(decimal?'decimal':'bullet')+'"/><w:lvlText w:val="'+(decimal?'%1.':'•')+'"/><w:lvlJc w:val="left"/><w:pPr><w:ind w:left="720" w:hanging="360"/></w:pPr></w:lvl></w:abstractNum>').join('')+docxLists.map(x=>'<w:num w:numId="'+x.id+'"><w:abstractNumId w:val="'+(x.decimal?1:0)+'"/></w:num>').join('')+'</w:numbering>'
}
function numberedBody(data,body,para,block){
 let numMap=new Map(),absMap=new Map();
 if(data['word/numbering.xml']){
  const d=parseXML(data['word/numbering.xml']);
  for(let a of elements(d,'abstractNum')){let lvl=elements(a,'lvl').find(x=>attr(x,'ilvl')==='0');let fmt=attr(direct(lvl||a,'numFmt'),'val');absMap.set(attr(a,'abstractNumId'),fmt==='bullet'?'ul':'ol')}
  for(let x of elements(d,'num'))numMap.set(attr(x,'numId'),absMap.get(attr(direct(x,'abstractNumId'),'val'))||'ol')
 }
 let html='',active='',activeId='';
 for(let n of body.children){
  const pr=n.localName==='p'?direct(n,'pPr'):null,number=pr&&direct(pr,'numPr'),id=number&&attr(direct(number,'numId'),'val'),tag=id&&id!=='0'?numMap.get(id):null;
  if(tag){
   if(activeId!==id){if(active)html+='</'+active+'>';active=tag;activeId=id;html+='<'+tag+'>'}
   let li=para(n).replace(/^<(?:p|h[1-6])(?=[ >])/,'<li').replace(/<\/(?:p|h[1-6])>/,'</li>');
   html+=li
  }else{if(active){html+='</'+active+'>';active='';activeId=''}html+=block(n)}
 }
 return html+(active?'</'+active+'>':'')
}
