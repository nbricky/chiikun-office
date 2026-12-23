/* CHiiKUN Office Windows x64 portable launcher, v1.0 RC1.
 * Freestanding Windows x64 ABI, standard Windows DLL imports only.
 * Uses a stable local file and a dedicated browser profile; no server or network access.
 */
typedef unsigned short WCHAR;
typedef unsigned int DWORD;
typedef unsigned long long U64;
typedef unsigned long long UPTR;
typedef int BOOL;
typedef void *HANDLE;
#define MAXP 2048
#define MAXURL 16384
#define BAD_HANDLE ((HANDLE)(UPTR)-1)
#define WINAPI __attribute__((ms_abi))
#define IMP(ret,name,args) extern ret (WINAPI *__imp_##name) args
IMP(DWORD, GetEnvironmentVariableW,(const WCHAR*,WCHAR*,DWORD));
IMP(BOOL, CreateDirectoryW,(const WCHAR*,void*));
IMP(DWORD, GetFileAttributesW,(const WCHAR*));
IMP(HANDLE, CreateFileW,(const WCHAR*,DWORD,DWORD,void*,DWORD,DWORD,HANDLE));
IMP(BOOL, WriteFile,(HANDLE,const void*,DWORD,DWORD*,void*));
IMP(BOOL, FlushFileBuffers,(HANDLE));
IMP(BOOL, CloseHandle,(HANDLE));
IMP(BOOL, MoveFileExW,(const WCHAR*,const WCHAR*,DWORD));
IMP(BOOL, DeleteFileW,(const WCHAR*));
IMP(DWORD, GetCurrentProcessId,(void));
IMP(int, WideCharToMultiByte,(unsigned int,DWORD,const WCHAR*,int,char*,int,const char*,BOOL*));
IMP(void, ExitProcess,(DWORD));
IMP(int, MessageBoxW,(HANDLE,const WCHAR*,const WCHAR*,unsigned int));
IMP(HANDLE, ShellExecuteW,(HANDLE,const WCHAR*,const WCHAR*,const WCHAR*,const WCHAR*,int));

extern const unsigned char office_html[],office_html_end[];
static WCHAR base[MAXP],root[MAXP],path[MAXP],temp[MAXP],profile[MAXP],browser[MAXP],dir[MAXP],params[MAXURL];
static char utf8[MAXURL];
static const WCHAR * const TITLE=L"CHiiKUN Office";
static unsigned len(const WCHAR *s){unsigned n=0;while(s[n])n++;return n;}
static BOOL cat(WCHAR *dest,unsigned cap,const WCHAR *src){unsigned d=len(dest),n=len(src);if(d+n>=cap)return 0;for(unsigned i=0;i<=n;i++)dest[d+i]=src[i];return 1;}
static BOOL copy(WCHAR *dest,unsigned cap,const WCHAR*src){dest[0]=0;return cat(dest,cap,src);}
static BOOL exists(const WCHAR*p){DWORD a=__imp_GetFileAttributesW(p);return a!=0xffffffffu && !(a&0x10);}
static BOOL mkdir_ok(const WCHAR*p){if(__imp_CreateDirectoryW(p,0))return 1;DWORD a=__imp_GetFileAttributesW(p);return a!=0xffffffffu && (a&0x10);}
static void error(const WCHAR *s){__imp_MessageBoxW(0,s,TITLE,0x10);__imp_ExitProcess(1);}
static BOOL from_env(const WCHAR *var,const WCHAR *suffix){DWORD n=__imp_GetEnvironmentVariableW(var,browser,MAXP);if(n==0||n>=MAXP)return 0;return cat(browser,MAXP,suffix)&&exists(browser);}
static BOOL find_browser(void){
 if(from_env(L"ProgramFiles(x86)",L"\\Microsoft\\Edge\\Application\\msedge.exe")||
    from_env(L"ProgramFiles",L"\\Microsoft\\Edge\\Application\\msedge.exe")||
    from_env(L"LOCALAPPDATA",L"\\Microsoft\\Edge\\Application\\msedge.exe"))return 1;
 if(from_env(L"ProgramFiles",L"\\Google\\Chrome\\Application\\chrome.exe")||
    from_env(L"ProgramFiles(x86)",L"\\Google\\Chrome\\Application\\chrome.exe")||
    from_env(L"LOCALAPPDATA",L"\\Google\\Chrome\\Application\\chrome.exe"))return 1;
 return 0;
}
static BOOL add_char(WCHAR*dest,unsigned cap,WCHAR ch){unsigned n=len(dest);if(n+1>=cap)return 0;dest[n]=ch;dest[n+1]=0;return 1;}
static BOOL make_params(void){
 if(!copy(params,MAXURL,L"--no-first-run --no-default-browser-check --disable-background-mode --app=\"file:///"))return 0;
 int n=__imp_WideCharToMultiByte(65001,0,path,-1,utf8,MAXURL,0,0);
 if(n<=0)return 0;
 static const WCHAR hex[]=L"0123456789ABCDEF";
 for(int i=0;i<n-1;i++){
  unsigned char b=(unsigned char)utf8[i];
  if(b=='\\')b='/';
  if((b>='A'&&b<='Z')||(b>='a'&&b<='z')||(b>='0'&&b<='9')||b=='/'||b==':'||b=='-'||b=='_'||b=='.'||b=='~'){
   if(!add_char(params,MAXURL,b))return 0;
  }else{
   if(!add_char(params,MAXURL,'%')||!add_char(params,MAXURL,hex[b>>4])||!add_char(params,MAXURL,hex[b&15]))return 0;
  }
 }
 return cat(params,MAXURL,L"\" --user-data-dir=\"")&&cat(params,MAXURL,profile)&&cat(params,MAXURL,L"\"");
}
static BOOL write_office(void){
 if(!copy(temp,MAXP,root)||!cat(temp,MAXP,L"\\office-"))return 0;
 DWORD pid=__imp_GetCurrentProcessId();WCHAR digits[11];unsigned j=0;do{digits[j++]=(WCHAR)('0'+pid%10);pid/=10;}while(pid);
 while(j)if(!add_char(temp,MAXP,digits[--j]))return 0;
 if(!cat(temp,MAXP,L".tmp"))return 0;
 // CREATE_ALWAYS, no sharing, write-only. Temp file is unique to this process.
 HANDLE h=__imp_CreateFileW(temp,0x40000000u,0,0,2,0x80,0);
 if(h==BAD_HANDLE)return 0;
 DWORD bytes=(DWORD)(office_html_end-office_html),written=0;
 BOOL ok=__imp_WriteFile(h,office_html,bytes,&written,0)&&written==bytes;
 if(ok)ok=__imp_FlushFileBuffers(h);
 __imp_CloseHandle(h);
 if(ok)ok=__imp_MoveFileExW(temp,path,1|8);
 if(!ok)__imp_DeleteFileW(temp);
 return ok;
}
void WINAPI start(void){
 DWORD n=__imp_GetEnvironmentVariableW(L"LOCALAPPDATA",base,MAXP);
 if(!n||n>=MAXP)error(L"无法找到当前用户的本地应用数据文件夹。");
 if(!copy(dir,MAXP,base)||!cat(dir,MAXP,L"\\CHiiKUN")||!mkdir_ok(dir))error(L"无法创建 CHiiKUN 本地数据文件夹。");
 if(!copy(root,MAXP,dir)||!cat(root,MAXP,L"\\Office")||!mkdir_ok(root))error(L"无法创建 Office 本地数据文件夹。");
 if(!copy(path,MAXP,root)||!cat(path,MAXP,L"\\office.html")||!copy(profile,MAXP,root)||!cat(profile,MAXP,L"\\BrowserProfile"))error(L"用户数据路径过长。");
 // Replaces just the packaged program HTML, never user documents or profile files.
 if(!write_office())error(L"无法写入内嵌办公编辑器。请检查磁盘剩余空间及文件夹权限。");
 if(find_browser()&&mkdir_ok(profile)&&make_params()){
  HANDLE result=__imp_ShellExecuteW(0,L"open",browser,params,root,1);
  if((UPTR)result>32)__imp_ExitProcess(0);
 }
 // Use the system default HTML handler if Edge/Chrome cannot be launched.
 HANDLE result=__imp_ShellExecuteW(0,L"open",path,0,root,1);
 if((UPTR)result<=32)error(L"无法打开受支持的浏览器。请确认电脑已安装 Microsoft Edge 或 Google Chrome。");
 __imp_ExitProcess(0);
}
