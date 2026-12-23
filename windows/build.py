#!/usr/bin/env python3
"""Build portable Windows GUI EXE on x86_64 Linux with GNU gcc/as/ld/objcopy.
No third-party Python modules and no network. Produces standard PE32+ with import
table, embedded HTML, application icon, and asInvoker manifest.
"""
from pathlib import Path
import sys, subprocess, struct, zlib, math, hashlib, os
ROOT=Path(__file__).resolve().parent
OUT=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else ROOT/'CHiiKUN_Office_V1.0_RC1_Windows_x64.exe'
SOURCE=os.environ.get('CHIIKUN_SOURCE','launcher.c')
PAYLOAD=Path(os.environ.get('CHIIKUN_PAYLOAD',str(ROOT/'office.html'))).resolve()
EXTRA=os.environ.get('CHIIKUN_EXTRA')
BUILD=ROOT/'build'
BUILD.mkdir(exist_ok=True)
dlls={
 'KERNEL32.dll':['GetEnvironmentVariableW','CreateDirectoryW','GetFileAttributesW','CreateFileW','WriteFile','FlushFileBuffers','CloseHandle','MoveFileExW','DeleteFileW','GetCurrentProcessId','WideCharToMultiByte','ExitProcess'],
 'USER32.dll':['MessageBoxW'],
 'SHELL32.dll':['ShellExecuteW'],
}
if SOURCE=='setup.c':
 dlls={
  'KERNEL32.dll':['GetEnvironmentVariableW','GetFileAttributesW','CreateDirectoryW','GetLastError','ExitProcess','GetCurrentProcessId','CreateFileW','WriteFile','FlushFileBuffers','CloseHandle','MoveFileExW','DeleteFileW','GetFullPathNameW','CompareStringOrdinal','GetModuleHandleW'],
  'USER32.dll':['MessageBoxW','DialogBoxIndirectParamW','EndDialog','SetDlgItemTextW','GetDlgItemTextW','CheckDlgButton','IsDlgButtonChecked','GetDlgItem','SendMessageW','PostMessageW','UpdateWindow','EnableWindow','ShowWindow'],
  'SHELL32.dll':['ShellExecuteW','SHGetFolderPathW','SHBrowseForFolderW','SHGetPathFromIDListW'],
  'OLE32.dll':['CoInitializeEx','CoUninitialize','CoCreateInstance','CoTaskMemFree'],
  'COMCTL32.dll':['InitCommonControlsEx'],
  'ADVAPI32.dll':['RegCreateKeyExW','RegSetValueExW','RegCloseKey','RegGetValueW'],
 }
elif SOURCE=='uninstall.c':
 dlls={
  'KERNEL32.dll':['GetEnvironmentVariableW','GetFileAttributesW','CreateDirectoryW','RemoveDirectoryW','DeleteFileW','GetLastError','ExitProcess','GetCurrentProcessId','GetModuleFileNameW','GetTempPathW','CopyFileW','Sleep','GetCommandLineW','LocalFree','GetFullPathNameW','CompareStringOrdinal'],
  'USER32.dll':['MessageBoxW'],
  'SHELL32.dll':['ShellExecuteW','SHGetFolderPathW','CommandLineToArgvW'],
  'ADVAPI32.dll':['RegDeleteKeyW','RegGetValueW'],
 }
def run(*args):return subprocess.check_output(args,cwd=ROOT,text=True)
def chunk(tag,payload):return struct.pack('>I',len(payload))+tag+payload+struct.pack('>I',zlib.crc32(tag+payload)&0xffffffff)
def icon_png(n):
    raw=bytearray()
    for y in range(n):
        raw.append(0)
        for x in range(n):
            # 4x4 supersampling: rounded square, blue gradient, simple original C mark.
            sums=[0,0,0,0]
            for yy in range(4):
                for xx in range(4):
                    px=(x+(xx+.5)/4)/n;py=(y+(yy+.5)/4)/n
                    qx=max(abs(px-.5)-.345,0);qy=max(abs(py-.5)-.345,0)
                    if qx*qx+qy*qy>.148**2:
                        continue
                    ring=math.hypot((px-.52),(py-.50))
                    angle=math.atan2(py-.50,px-.52)
                    if .205<=ring<=.325 and abs(angle)>.73:
                        rgb=(255,255,255)
                    else:
                        t=(px+py)/2
                        rgb=(int(72-33*t),int(104-26*t),int(211-28*t))
                    for i,v in enumerate(rgb):sums[i]+=v
                    sums[3]+=255
            a=sums[3]//16
            raw.extend([round(sums[i]*255/sums[3]) if sums[3] else 0 for i in range(3)]+[a])
    return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',n,n,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(bytes(raw),9))+chunk(b'IEND',b'')
def resources():
    sizes=[32,48,256]
    icons=[icon_png(n) for n in sizes]
    group=struct.pack('<HHH',0,1,len(icons))
    for i,(n,png) in enumerate(zip(sizes,icons),1):
        group+=struct.pack('<BBBBHHIH',n%256,n%256,0,0,1,32,len(png),i)
    manifest=b'''<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<assembly xmlns="urn:schemas-microsoft-com:asm.v1" manifestVersion="1.0">
<assemblyIdentity version="1.0.0.1" processorArchitecture="amd64" name="CHiiKUN.Office.Portable" type="win32"/>
<description>CHiiKUN Office Portable</description>
<trustInfo xmlns="urn:schemas-microsoft-com:asm.v3"><security><requestedPrivileges><requestedExecutionLevel level="asInvoker" uiAccess="false"/></requestedPrivileges></security></trustInfo>
<compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1"><application><supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}"/></application></compatibility>
</assembly>'''
    tree={3:{i:png for i,png in enumerate(icons,1)},14:{1:group},24:{1:manifest}}
    blob=bytearray()
    def alloc(n):
        while len(blob)%4:blob.append(0)
        p=len(blob);blob.extend(b'\0'*n);return p
    def directory(ids):
        off=alloc(16+8*len(ids));struct.pack_into('<HH',blob,off+12,0,len(ids))
        for i,id in enumerate(ids):struct.pack_into('<I',blob,off+16+i*8,id)
        return off
    def target(d,i,p,sub):struct.pack_into('<I',blob,d+20+i*8,p|(0x80000000 if sub else 0))
    root=directory(sorted(tree));patches=[]
    for ti,(typ,items) in enumerate(sorted(tree.items())):
        td=directory(sorted(items));target(root,ti,td,True)
        for ii,(rid,payload) in enumerate(sorted(items.items())):
            lang=directory([1033]);target(td,ii,lang,True)
            de=alloc(16);target(lang,0,de,False)
            while len(blob)%4:blob.append(0)
            payload_off=alloc(len(payload));blob[payload_off:payload_off+len(payload)]=payload
            struct.pack_into('<IIII',blob,de,0,len(payload),0,0)
            patches.append((de,payload_off))
    return bytes(blob),patches

def asm_data():
    resource,patches=resources()
    (BUILD/'resources.bin').write_bytes(resource)
    lines=['.section .rdata,"a"','.balign 16','.globl office_html,office_html_end','office_html:', f'.incbin "{PAYLOAD}"','office_html_end:', '.section .data,"aw"','.balign 8','.globl relocation_anchor','relocation_anchor: .quad start']
    if EXTRA:
        lines += ['.section .rdata,"a"','.balign 16','.globl uninstall_payload,uninstall_payload_end','uninstall_payload:',f'.incbin "{Path(EXTRA).resolve()}"','uninstall_payload_end:']
    lines+=['.section .idata$2,"aw"']
    for i,dll in enumerate(dlls):lines += [f'.globl desc_{i}',f'desc_{i}: .zero 20']
    lines+=['.section .idata$4,"aw"','.balign 8']
    for i,functions in enumerate(dlls.values()):
        lines += [f'.globl ilt_{i}',f'ilt_{i}:']
        for n in functions:lines += [f'.globl ilt_{n}',f'ilt_{n}: .quad 0']
        lines+=['.quad 0']
    lines+=['.section .idata$5,"aw"','.balign 8']
    for i,functions in enumerate(dlls.values()):
        lines += [f'.globl iat_{i}',f'iat_{i}:']
        for n in functions:lines += [f'.globl __imp_{n}',f'__imp_{n}: .quad 0']
        lines+=['.quad 0']
    lines+=['.section .idata$6,"aw"','.balign 2']
    for i,(dll,functions) in enumerate(dlls.items()):
        for n in functions:lines += [f'.globl hint_{n}',f'hint_{n}: .short 0',f'.asciz "{n}"','.balign 2']
        lines += [f'.globl dll_{i}',f'dll_{i}: .asciz "{dll}"','.balign 2']
    lines += ['.section .rsrc,"a"','.balign 4','.globl resource_blob','resource_blob:','.incbin "build/resources.bin"']
    (BUILD/'payload.s').write_text('\n'.join(lines)+'\n')
    return patches

def main():
    patches=asm_data()
    run('gcc','-c',SOURCE,'-o','build/launcher.o','-std=c11','-Os','-mabi=ms','-mno-red-zone','-fshort-wchar','-fPIE','-fno-stack-protector','-fno-asynchronous-unwind-tables','-fno-unwind-tables','-ffreestanding','-fno-builtin','-fno-ident','-Wall','-Wextra')
    run('as','--64','-o','build/payload.o','build/payload.s')
    run('ld','-mi386pep','--subsystem','windows:6.0','--dynamicbase','--nxcompat','--enable-reloc-section','--no-insert-timestamp','-e','start','-o','build/unpatched.exe','build/launcher.o','build/payload.o')
    fp=BUILD/'unpatched.exe'; buf=bytearray(fp.read_bytes())
    pe=struct.unpack_from('<I',buf,0x3c)[0];op=pe+24
    assert buf[pe:pe+4]==b'PE\0\0' and struct.unpack_from('<H',buf,op)[0]==0x20b
    base=struct.unpack_from('<Q',buf,op+24)[0]
    nsec=struct.unpack_from('<H',buf,pe+6)[0];szopt=struct.unpack_from('<H',buf,pe+20)[0]
    secs=[]
    for i in range(nsec):
        o=op+szopt+i*40; name=bytes(buf[o:o+8]).split(b'\0')[0]
        vs,va,rs,ro=struct.unpack_from('<IIII',buf,o+8);secs.append((name,va,vs,ro,rs))
    def pos(rva,size=4):
        for name,va,vs,ro,rs in secs:
            if va<=rva and rva+size<=va+rs:return ro+rva-va
        raise ValueError(f'RVA {rva:x} not in file')
    syms={}
    for line in run('nm','-n',str(fp)).splitlines():
        parts=line.split()
        if len(parts)==3:
            try:syms[parts[2]]=int(parts[0],16)-base
            except ValueError:pass
    def patch(symbol,fmt,*v):struct.pack_into(fmt,buf,pos(syms[symbol],struct.calcsize(fmt)),*v)
    for i,(dll,functions) in enumerate(dlls.items()):
        patch(f'desc_{i}','<IIIII',syms[f'ilt_{i}'],0,0,syms[f'dll_{i}'],syms[f'iat_{i}'])
        for n in functions:
            for sym in [f'ilt_{n}',f'__imp_{n}']:patch(sym,'<Q',syms[f'hint_{n}'])
    # Directory size is descriptor list plus all-zero terminator; preserve linker IAT size.
    struct.pack_into('<II',buf,op+112+8,syms['desc_0'],20*(len(dlls)+1))
    res_rva=syms['resource_blob']
    for off,po in patches:struct.pack_into('<I',buf,pos(res_rva+off),res_rva+po)
    # Check embedded bytes before stripping to strip debug/COFF symbol information.
    start=syms['office_html'];end=syms['office_html_end']
    raw=PAYLOAD.read_bytes()
    assert end-start==len(raw) and buf[pos(start,len(raw)):pos(start,len(raw))+len(raw)]==raw
    if EXTRA:
        extra=Path(EXTRA).read_bytes(); start2=syms['uninstall_payload'];end2=syms['uninstall_payload_end'];assert end2-start2==len(extra) and buf[pos(start2,len(extra)):pos(start2,len(extra))+len(extra)]==extra
    (BUILD/'patched.exe').write_bytes(buf)
    # Stripping may alter PE checksum, but objcopy recalculates headers and checksum.
    run('objcopy','--strip-all','build/patched.exe',str(OUT))
    final=bytearray(OUT.read_bytes()); pe2=struct.unpack_from('<I',final,0x3c)[0]; op2=pe2+24; sz2=struct.unpack_from('<H',final,pe2+20)[0]; ns2=struct.unpack_from('<H',final,pe2+6)[0]
    for i in range(ns2):
        off=op2+sz2+40*i
        if final[off:off+8].rstrip(b'\0')==b'.idata':
            ch=struct.unpack_from('<I',final,off+36)[0];struct.pack_into('<I',final,off+36,ch|0x80000000)
    # Recalculate PE checksum after modifying section characteristics.
    struct.pack_into('<I',final,op2+64,0)
    checksum=0; padded=final+b'\0'*(len(final)%2)
    for (word,) in struct.iter_unpack('<H',padded):
        checksum+=word;checksum=(checksum&0xffff)+(checksum>>16)
    checksum=(checksum&0xffff)+(checksum>>16);struct.pack_into('<I',final,op2+64,(checksum+len(final))&0xffffffff)
    OUT.write_bytes(final)
    print(str(OUT),OUT.stat().st_size,hashlib.sha256(OUT.read_bytes()).hexdigest())
if __name__=='__main__': main()
