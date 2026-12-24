"""Independent Python sample inspector. Does NOT execute C# Legacy.cs."""
from pathlib import Path
import struct,xlrd
p=Path(__file__).parent
u16=lambda b,o:struct.unpack_from('<H',b,o)[0]
u32=lambda b,o:struct.unpack_from('<I',b,o)[0]
END=0xfffffffe
class OLE:
 def __init__(self,path):
  self.b=path.read_bytes();assert self.b[:8]==bytes.fromhex('D0CF11E0A1B11AE1')
  self.ss=1<<u16(self.b,30);self.ms=1<<u16(self.b,32);self.cut=u32(self.b,56)
  difat=list(struct.unpack_from('<109I',self.b,76));n=u32(self.b,44)
  self.fat=[]
  for x in difat[:n]:self.fat+=struct.unpack('<'+'I'*(self.ss//4),self.sector(x))
  raw=self.chain(u32(self.b,48),self.fat,self.sector);self.dir={}
  for i in range(0,len(raw),128):
   b=raw[i:i+128]
   if not b[66]:continue
   name=b[:u16(b,64)-2].decode('utf-16le')
   self.dir[name]=(u32(b,116),u32(b,120))
  sid,length=self.dir['Root Entry'];self.ministream=self.chain(sid,self.fat,self.sector)[:length]
  if u32(self.b,64):
   m=self.chain(u32(self.b,60),self.fat,self.sector)
   self.minifat=list(struct.unpack('<'+'I'*(len(m)//4),m))
  else:self.minifat=[]
 def sector(self,i):return self.b[(i+1)*self.ss:(i+2)*self.ss]
 def chain(self,i,links,reader):
  result=[];seen=set()
  while i!=END:
   assert i<len(links) and i not in seen
   seen.add(i);result.append(reader(i));i=links[i]
  return b''.join(result)
 def stream(self,n):
  sid,length=self.dir[n]
  if not length:return b''
  if length<self.cut:return self.chain(sid,self.minifat,lambda i:self.ministream[i*self.ms:(i+1)*self.ms])[:length]
  return self.chain(sid,self.fat,self.sector)[:length]
doc=OLE(p/'legacy/doc-01.doc');w=doc.stream('WordDocument')
fl=u16(w,10);tbl=doc.stream('1Table' if fl&0x200 else '0Table')
lw=34+u16(w,32)*2;rg=lw+2+u16(w,lw)*4
n=u32(w,lw+14);fc=rg+2+33*8
o,size=u32(w,fc),u32(w,fc+4);cur=o
while tbl[cur]==1:cur+=3+u16(tbl,cur+1)
assert tbl[cur]==2
length=u32(tbl,cur+1);cur+=5;k=(length-4)//12
pieces=[]
for i in range(k):
 cp,ep=u32(tbl,cur+i*4),u32(tbl,cur+(i+1)*4)
 ct=max(0,min(ep,n)-cp);raw=u32(tbl,cur+4*(k+1)+8*i+2);compressed=bool(raw&0x40000000);off=raw&0x3fffffff
 if compressed:off//=2
 pieces.append(w[off:off+ct*(1 if compressed else 2)].decode('cp1252' if compressed else 'utf-16-le',errors='replace'))
text=''.join(pieces);assert 'CHIIKUN-DOC-01' in text
print('PASS independent OLE/FIB/CLX sample probe: DOC marker; pieces',k,'ccpText',n)
xls=OLE(p/'legacy/sheet-01.xls')
assert 'Workbook' in xls.dir
book=xlrd.open_workbook(str(p/'legacy/sheet-01.xls'));sh=book.sheet_by_index(0)
assert sh.cell_value(0,0)=='CHIIKUN-XLSX-01';assert sh.cell_value(1,2)==3
print('PASS independent xlrd read: XLS marker and expected cached formula value',sh.cell_value(1,2))
print('Native C# parser execution: NOT RUN (no .NET SDK).')
