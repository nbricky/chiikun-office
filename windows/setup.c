#include "install_common.h"
IMP(HANDLE,CreateFileW,(const WCHAR*,DWORD,DWORD,void*,DWORD,DWORD,HANDLE));
IMP(BOOL,WriteFile,(HANDLE,const void*,DWORD,DWORD*,void*));
IMP(BOOL,FlushFileBuffers,(HANDLE));
IMP(BOOL,CloseHandle,(HANDLE));
IMP(BOOL,MoveFileExW,(const WCHAR*,const WCHAR*,DWORD));
IMP(HRESULT,CoInitializeEx,(void*,DWORD));
IMP(void,CoUninitialize,(void));
IMP(HRESULT,CoCreateInstance,(const void*,void*,DWORD,const void*,void**));
IMP(int,RegCreateKeyExW,(HKEY,const WCHAR*,DWORD,WCHAR*,DWORD,DWORD,void*,HKEY*,DWORD*));
IMP(int,RegSetValueExW,(HKEY,const WCHAR*,DWORD,DWORD,const void*,DWORD));
IMP(int,RegCloseKey,(HKEY));
extern const unsigned char office_html[],office_html_end[],uninstall_payload[],uninstall_payload_end[];
static WCHAR temp[CAP],quoted[CAP];
static const unsigned char CLSID_ShellLink[]={0x01,0x14,0x02,0,0,0,0,0,0xc0,0,0,0,0,0,0,0x46};
static const unsigned char IID_IShellLinkW[]={0xf9,0x14,0x02,0,0,0,0,0,0xc0,0,0,0,0,0,0,0x46};
static const unsigned char IID_IPersistFile[]={0x0b,0x01,0,0,0,0,0,0,0xc0,0,0,0,0,0,0,0x46};
typedef HRESULT (WINAPI *QueryInterface)(void*,const void*,void**);
typedef unsigned (WINAPI *Release)(void*);
typedef HRESULT (WINAPI *SetString)(void*,const WCHAR*);
typedef HRESULT (WINAPI *SetIcon)(void*,const WCHAR*,int);
typedef HRESULT (WINAPI *SaveFile)(void*,const WCHAR*,BOOL);
static void **vt(void*p){return *(void***)p;}
static BOOL make_link(const WCHAR *where){
 void *obj=0,*file=0;
 HRESULT hr=__imp_CoCreateInstance(CLSID_ShellLink,0,1,IID_IShellLinkW,&obj);
 if(hr<0||!obj)return 0;
 BOOL ok=((SetString)vt(obj)[20])(obj,program)>=0&&((SetString)vt(obj)[9])(obj,root)>=0&&((SetString)vt(obj)[7])(obj,L"CHiiKUN Office V1.0 RC1")>=0&&((SetIcon)vt(obj)[17])(obj,program,0)>=0;
 if(ok&&((QueryInterface)vt(obj)[0])(obj,IID_IPersistFile,&file)>=0&&file){
  ok=((SaveFile)vt(file)[6])(file,where,1)>=0;
  ((Release)vt(file)[2])(file);
 } else ok=0;
 ((Release)vt(obj)[2])(obj);
 return ok;
}
static BOOL install_file(const WCHAR*dest,const unsigned char*begin,const unsigned char*end){
 if(!copy(temp,dest)||!cat(temp,L".tmp.")||!append_pid(temp))return 0;
 HANDLE h=__imp_CreateFileW(temp,0x40000000u,0,0,1,0x80,0);
 if(h==BAD_HANDLE)return 0;
 DWORD size=(DWORD)(end-begin),n=0;
 BOOL ok=__imp_WriteFile(h,begin,size,&n,0)&&n==size&&__imp_FlushFileBuffers(h);
 __imp_CloseHandle(h);
 if(ok)ok=__imp_MoveFileExW(temp,dest,1|8);
 if(!ok)__imp_DeleteFileW(temp);
 return ok;
}
static BOOL regsz(HKEY h,const WCHAR*n,const WCHAR*v){return __imp_RegSetValueExW(h,n,0,1,v,(slen(v)+1)*2)==0;}
static BOOL register_uninstall(void){
 HKEY h=0;DWORD one=1,disposition=0;
 if(__imp_RegCreateKeyExW(HKCU,KEY,0,0,0,0x20006,0,&h,&disposition)!=0)return 0;
 BOOL ok=copy(quoted,L"\"")&&cat(quoted,removeexe)&&cat(quoted,L"\"");
 ok=ok&&regsz(h,L"DisplayName",L"CHiiKUN Office")&&regsz(h,L"DisplayVersion",L"1.0.0-rc.1")&&regsz(h,L"Publisher",L"Ningbo CHiiKUN Information Technology Co., Ltd.")&&regsz(h,L"InstallLocation",root)&&regsz(h,L"DisplayIcon",program)&&regsz(h,L"UninstallString",quoted)&&__imp_RegSetValueExW(h,L"NoModify",0,4,&one,4)==0&&__imp_RegSetValueExW(h,L"NoRepair",0,4,&one,4)==0;
 __imp_RegCloseKey(h);return ok;
}
#include "setup_dialog.h"
#include "setup_progress.h"
void WINAPI start(void){
 if(!load_registered())die(L"无法读取已安装版本的位置，请检查 Windows 卸载记录。");
 if(registered[0])copy(root,registered);
 else if(!default_path())die(L"无法获取当前用户的安装路径。");
 HRESULT hr=__imp_CoInitializeEx(0,2);
 if(hr<0)die(L"无法初始化 Windows 安装服务。");
 if(!choose_install()){__imp_CoUninitialize();__imp_ExitProcess(0);}
 IPTR run=progress_install();
 __imp_CoUninitialize();
 if(install_status)__imp_ExitProcess(install_status);
 if(run==1&&(UPTR)__imp_ShellExecuteW(0,L"open",program,0,root,1)<=32)
  die(L"安装已完成，但启动失败。请通过开始菜单重试。");
 __imp_ExitProcess(0);
}
