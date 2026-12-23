function drawVirtual(){
 if(view!=='sheet'||editing)return;let sc=$('sheetScroll'),g=$('grid'),s=tab(),count=activeRows()?.length??ROWS;
 virtualSpacer.style.height=(Math.max(1,count)+1)*VROW+'px';virtualSpacer.style.width=(VHEAD+COLS*VCOL)+'px';
 let fr=s.freeze?.row?1:0,fc=s.freeze?.col?1:0;
 let r0=Math.min(Math.max(fr,Math.floor(sc.scrollTop/VROW)),Math.max(fr,count-1)),c0=Math.min(Math.max(fc,Math.floor(sc.scrollLeft/VCOL)),COLS-1);
 let rn=Math.min(count,r0+Math.ceil(sc.clientHeight/VROW)+2),cn=Math.min(COLS,c0+Math.ceil(sc.clientWidth/VCOL)+2);virtualWindow={r:r0,c:c0};
 let riList=fr&&count?[0]:[],cols=fc?[0]:[];for(let ri=r0;ri<rn;ri++)riList.push(ri);for(let c=c0;c<cn;c++)cols.push(c);
 g.classList.toggle('freeze-hint',!!(fr||fc));g.style.top=sc.scrollTop+'px';g.style.left=sc.scrollLeft+'px';
 let memo=new Map(),h='<thead><tr><th class="corner">◢</th>';
 for(let c of cols)h+='<th data-col="'+c+'"'+(fc&&c===0?' class="frozen-cell"':'')+'>'+colName(c)+'</th>';h+='</tr></thead><tbody>';
 for(let ri of riList){let r=rowAt(ri);h+='<tr><th class="rownum'+(fr&&ri===0?' frozen-row':'')+'" data-row="'+r+'">'+(r+1)+'</th>';
  for(let c of cols){let k=address(r,c),v=safeCalc(k,memo,s),st=conditionalStyle(s,k,v,s.styles[k]||{});
   h+='<td data-r="'+r+'" data-c="'+c+'" data-key="'+k+'" style="'+virtualStyle(st)+'" class="'+(typeof v==='number'?'numeric ':'')+(typeof v==='string'&&v.startsWith('#')?'err ':'')+(fr&&ri===0?'frozen-row ':'')+(fc&&c===0?'frozen-cell':'')+'">'+escapeHTML(formatValue(v,st))+'</td>'
  }h+='</tr>'
 }g.innerHTML=h+'</tbody>';paintSelection(false)
}
