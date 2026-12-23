case 'ROUNDUP':case 'ROUNDDOWN':{
 let x=num(arg(0)),d=Math.trunc(num(arg(1)));if(Math.abs(d)>15)throw '#NUM!';let f=10**d,scaled=Math.abs(x)*f;
 return Math.sign(x)*(n==='ROUNDUP'?Math.ceil(scaled-1e-12):Math.floor(scaled+1e-12))/f
}
case 'POWER':return num(arg(0))**num(arg(1));
case 'SQRT':{let x=num(arg(0));if(x<0)throw '#NUM!';return Math.sqrt(x)}
case 'PI':if(v.length)throw '#VALUE!';return Math.PI;
case 'PRODUCT':return ns.length?ns.reduce((a,b)=>a*b,1):0;
case 'COUNTBLANK':return flat.filter(x=>x===''||x==null).length;
case 'ISNUMBER':return typeof arg(0)==='number'&&Number.isFinite(arg(0));
case 'ISTEXT':return typeof arg(0)==='string';
case 'ISBLANK':return arg(0)==='';
case 'SUMIFS':case 'AVERAGEIFS':case 'COUNTIFS':{
 let count=n==='COUNTIFS',base=count?0:1;if(v.length-base<2||(v.length-base)%2)throw '#VALUE!';
 let values=range(v[0]),pairs=[];for(let i=base;i<v.length;i+=2){let r=range(v[i]);if(r.length!==values.length)throw '#VALUE!';pairs.push([r,scalar(v[i+1])])}
 let out=values.filter((_,i)=>pairs.every(([r,c])=>excelCriterion(r[i],c)));
 if(count)return out.length;out=out.filter(x=>typeof x==='number');if(n==='AVERAGEIFS'&&!out.length)throw '#DIV/0!';
 return out.reduce((a,b)=>a+b,0)/(n==='AVERAGEIFS'?out.length:1)
}
case 'SUMPRODUCT':{
 let ranges=v.map(range),len=ranges[0]?.length;if(!len||ranges.some(x=>x.length!==len))throw '#VALUE!';
 return ranges[0].reduce((s,_,i)=>s+ranges.reduce((p,r)=>p*(typeof r[i]==='number'?r[i]:0),1),0)
}
case 'XLOOKUP':{
 if(v.length<3||v.length>6||(v.length>4&&num(arg(4))!==0)||(v.length>5&&![1,-1].includes(num(arg(5)))))throw '#VALUE!';
 let look=range(v[1]),ret=range(v[2]);if(look.length!==ret.length)throw '#VALUE!';
 let idx=v.length>5&&num(arg(5))===-1?look.findLastIndex(x=>equal(x,arg(0))):look.findIndex(x=>equal(x,arg(0)));
 if(idx<0){if(v.length>3)return arg(3);throw '#N/A'}return ret[idx]
}
case 'HLOOKUP':{
 let d=v[1],row=Math.trunc(num(arg(2)));if(!Array.isArray(d)||row<1||row>d.length)throw '#REF!';
 if(v.length<4||arg(3)!==false&&arg(3)!==0)throw '#N/A';let idx=d[0].findIndex(x=>equal(x,arg(0)));if(idx<0)throw '#N/A';return d[row-1][idx]
}
case 'TRIM':return String(arg(0)??'').trim().replace(/ +/g,' ');
case 'LOWER':return String(arg(0)??'').toLowerCase();
case 'UPPER':return String(arg(0)??'').toUpperCase();
case 'EXACT':return String(arg(0)??'')===String(arg(1)??'');
case 'SUBSTITUTE':{
 let src=String(arg(0)),from=String(arg(1)),to=String(arg(2));if(!from)return src;
 if(v.length===3)return src.split(from).join(to);
 let occurrence=Math.trunc(num(arg(3)));if(occurrence<1)throw '#VALUE!';let i=-1;
 for(let k=0;k<occurrence;k++){i=src.indexOf(from,i<0?0:i+from.length);if(i<0)return src}return src.slice(0,i)+to+src.slice(i+from.length)
}
case 'FIND':case 'SEARCH':{
 let q=String(arg(0)),s=String(arg(1)),start=v.length>2?Math.trunc(num(arg(2))):1;if(start<1||start>s.length+1)throw '#VALUE!';
 if(n==='SEARCH'){q=q.toLowerCase();s=s.toLowerCase()}let i=s.indexOf(q,start-1);if(i<0)throw '#VALUE!';return i+1
}
case 'DATE':return makeExcelDate(Math.trunc(num(arg(0))),Math.trunc(num(arg(1))),Math.trunc(num(arg(2))),!!state.sheet.date1904);
case 'TODAY':case 'NOW':{
 if(v.length)throw '#VALUE!';let now=new Date(),serial=makeExcelDate(now.getFullYear(),now.getMonth()+1,now.getDate(),!!state.sheet.date1904);
 return serial+(n==='NOW'?(now.getHours()*3600+now.getMinutes()*60+now.getSeconds()+now.getMilliseconds()/1000)/86400:0)
}
case 'YEAR':case 'MONTH':case 'DAY':{let o=excelDateParts(num(arg(0)),!!state.sheet.date1904);return n==='YEAR'?o.y:n==='MONTH'?o.m:o.d}
case 'HOUR':case 'MINUTE':case 'SECOND':{let secs=Math.round(((num(arg(0))%1+1)%1)*86400)%86400;return n==='HOUR'?Math.floor(secs/3600):n==='MINUTE'?Math.floor(secs/60)%60:secs%60}
case 'TEXT':{
 let value=num(arg(0)),fmt=String(arg(1)).toLowerCase();
 if(fmt==='yyyy-mm-dd')return formatExcelDate(value,!!state.sheet.date1904);
 if(fmt==='0.00')return value.toFixed(2);
 if(fmt==='0')return String(Math.round(value));
 if(fmt==='0.00%')return (value*100).toFixed(2)+'%';
 if(fmt==='#,##0.00')return value.toLocaleString('en-US',{minimumFractionDigits:2,maximumFractionDigits:2});
 throw '#VALUE!'
}
