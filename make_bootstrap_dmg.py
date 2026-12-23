"""A read-only UDIF bootstrap image containing an ISO9660/Rock Ridge/Joliet volume.
Only the source-build installer, not a precompiled Mac application, is inside.
The final installable HFS+ DMG is produced and verified by Apple's hdiutil on macOS.
"""
from pathlib import Path
import ctypes as C, ctypes.util, struct, plistlib, zlib, hashlib, sys, uuid
from stat import S_IFDIR, S_IFREG

lib=C.CDLL(ctypes.util.find_library('archive'))
def api(n,r,*a):
 f=getattr(lib,n);f.restype=r;f.argtypes=list(a);return f
P=C.c_void_p; S=C.c_char_p; I=C.c_int
write_new=api('archive_write_new',P); set_format=api('archive_write_set_format_iso9660',I,P)
set_options=api('archive_write_set_options',I,P,S); open_file=api('archive_write_open_filename',I,P,S)
write_header=api('archive_write_header',I,P,P); write_data=api('archive_write_data',C.c_ssize_t,P,P,C.c_size_t)
close=api('archive_write_close',I,P); free=api('archive_write_free',I,P)
entry_new=api('archive_entry_new',P); entry_free=api('archive_entry_free',None,P)
set_path=api('archive_entry_set_pathname',None,P,S);set_mode=api('archive_entry_set_mode',None,P,C.c_uint)
set_size=api('archive_entry_set_size',None,P,C.c_int64);set_time=api('archive_entry_set_mtime',None,P,C.c_long,C.c_long)
error=api('archive_error_string',S,P)
def check(a,rc):
 if rc < 0: raise RuntimeError(f"libarchive {rc}: {error(a)}")
def write_iso(src,iso):
 a=write_new();check(a,set_format(a));check(a,set_options(a,b'iso9660:volume-id=CHIIKUN_OFFICE_100RC1,iso9660:joliet,iso9660:rockridge'))
 check(a,open_file(a,bytes(iso)))
 for p in sorted(src.rglob('*')):
  e=entry_new();set_path(e,str(p.relative_to(src)).encode()); data=b'' if p.is_dir() else p.read_bytes()
  set_mode(e,(S_IFDIR|0o755) if p.is_dir() else S_IFREG|(0o755 if p.suffix=='.command' else 0o644))
  set_time(e,1797984000,0);set_size(e,len(data));check(a,write_header(a,e))
  if data:
   n=write_data(a,data,len(data))
   assert n==len(data),(p,n)
  entry_free(e)
 check(a,close(a));check(a,free(a))
def checksum(crc):return struct.pack('>III',2,32,crc)+bytes(124)
def dmg(raw,out):
 assert len(raw)%512==0
 sectors=len(raw)//512
 crc=zlib.crc32(raw)
 # Independently map the source to a raw block and terminator, both in sectors.
 mish=struct.pack('>4sIQQQII',b'mish',1,0,sectors,0,512,2)+bytes(24)+checksum(crc)+struct.pack('>I',2)
 mish+=struct.pack('>IIQQQQ',1,0,0,sectors,0,len(raw))+struct.pack('>IIQQQQ',0xffffffff,0,sectors,0,len(raw),0)
 assert len(mish)==204+80
 plist=plistlib.dumps({'resource-fork':{'blkx':[{'Attributes':'0x0050','ID':'0','Name':'whole disk (Apple_ISO : 0)','CFName':'whole disk (Apple_ISO : 0)','Data':mish}]}},fmt=plistlib.FMT_XML)
 tr=bytearray(512)
 struct.pack_into('>4sIIIQQQQQII16s',tr,0,b'koly',4,512,1,0,0,len(raw),0,0,1,1,uuid.uuid5(uuid.NAMESPACE_URL,hashlib.sha256(raw).hexdigest()).bytes)
 tr[80:216]=checksum(crc)
 struct.pack_into('>QQ',tr,216,len(raw),len(plist))
 tr[352:488]=checksum(zlib.crc32(struct.pack('>I',crc)))
 struct.pack_into('>IQ',tr,488,1,sectors)
 out.write_bytes(raw+plist+tr)
def verify(src,iso,out):
 # Independent metadata read + sector reconstruction and full ISO content comparison.
 b=out.read_bytes(); tail=b[-512:]; assert tail[:4]==b'koly'
 xmlpos,xmlsize=struct.unpack_from('>QQ',tail,216)
 m=plistlib.loads(b[xmlpos:xmlpos+xmlsize])['resource-fork']['blkx'][0]['Data']
 assert m[:4]==b'mish'
 typ,_,sector,count,offset,size=struct.unpack_from('>IIQQQQ',m,204)
 assert typ==1 and sector==0 and size==count*512
 disk=b[offset:offset+size];assert disk==iso.read_bytes()
 assert zlib.crc32(disk)==struct.unpack_from('>I',tail,88)[0]==struct.unpack_from('>I',m,72)[0]
 assert disk[32769:32774]==b'CD001'
 read_new=api('archive_read_new',P); sup=api('archive_read_support_format_iso9660',I,P); op=api('archive_read_open_filename',I,P,S,C.c_size_t); nex=api('archive_read_next_header',I,P,C.POINTER(P)); read=api('archive_read_data',C.c_ssize_t,P,P,C.c_size_t); path=api('archive_entry_pathname',S,P); read_free=api('archive_read_free',I,P)
 a=read_new();check(a,sup(a));check(a,op(a,bytes(iso),10240))
 expected={str(p.relative_to(src)):p.read_bytes() for p in src.rglob('*') if p.is_file()}
 actual={}
 while True:
  e=P();rc=nex(a,C.byref(e))
  if rc==1:break
  check(a,rc)
  name=path(e).decode()
  if name in expected:
   chunks=[];buf=C.create_string_buffer(65536)
   while True:
    n=read(a,buf,len(buf))
    if n<0:check(a,n)
    if not n:break
    chunks.append(buf.raw[:n])
   actual[name]=b''.join(chunks)
 check(a,read_free(a))
 assert actual==expected,(set(expected)-set(actual),set(actual)-set(expected))
 print(f'UDIF checksum, sector map, ISO marker and {len(actual)} file payloads verified; macOS attach not tested.')
if __name__=='__main__':
 src=Path(sys.argv[1]);out=Path(sys.argv[2]);iso=Path(__file__).with_name('bootstrap.iso')
 write_iso(src,iso);dmg(iso.read_bytes(),out);verify(src,iso,out)
