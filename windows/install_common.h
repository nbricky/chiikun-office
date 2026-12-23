/* CHiiKUN Office 1.0 RC1 user-scope installer support. No runtime dependencies. */
typedef unsigned short WCHAR;
typedef unsigned int DWORD;
typedef unsigned long long UPTR;
typedef int BOOL;
typedef int HRESULT;
typedef void *HANDLE;
typedef void *HKEY;
#define WINAPI __attribute__((ms_abi))
#define IMP(ret,name,args) extern ret (WINAPI *__imp_##name) args
#define CAP 2048
#define BAD_HANDLE ((HANDLE)(UPTR)-1)
#define HKCU ((HKEY)(UPTR)0xffffffff80000001ULL)
#define TITLE L"CHiiKUN Office V1.0 RC1"
#define KEY L"Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\CHiiKUNOffice"
IMP(DWORD,GetEnvironmentVariableW,(const WCHAR*,WCHAR*,DWORD));
IMP(DWORD,GetFileAttributesW,(const WCHAR*));
IMP(BOOL,CreateDirectoryW,(const WCHAR*,void*));
IMP(BOOL,RemoveDirectoryW,(const WCHAR*));
IMP(BOOL,DeleteFileW,(const WCHAR*));
IMP(DWORD,GetLastError,(void));
IMP(void,ExitProcess,(DWORD));
IMP(DWORD,GetCurrentProcessId,(void));
IMP(DWORD,GetFullPathNameW,(const WCHAR*,DWORD,WCHAR*,WCHAR**));
IMP(int,CompareStringOrdinal,(const WCHAR*,int,const WCHAR*,int,BOOL));
IMP(int,RegGetValueW,(HKEY,const WCHAR*,const WCHAR*,DWORD,DWORD*,void*,DWORD*));
IMP(int,MessageBoxW,(HANDLE,const WCHAR*,const WCHAR*,unsigned));
IMP(HANDLE,ShellExecuteW,(HANDLE,const WCHAR*,const WCHAR*,const WCHAR*,const WCHAR*,int));
IMP(HRESULT,SHGetFolderPathW,(HANDLE,int,HANDLE,DWORD,WCHAR*));
static WCHAR root[CAP],program[CAP],removeexe[CAP],buf[CAP],menu[CAP],desk[CAP];
static unsigned slen(const WCHAR*p){unsigned n=0;while(p[n])n++;return n;}
static BOOL cat(WCHAR*d,const WCHAR*s){unsigned n=slen(d),m=slen(s);if(n+m>=CAP)return 0;for(unsigned i=0;i<=m;i++)d[n+i]=s[i];return 1;}
static BOOL copy(WCHAR*d,const WCHAR*s){d[0]=0;return cat(d,s);}
static BOOL eq(const WCHAR*a,const WCHAR*b){while(*a&&*a==*b){a++;b++;}return *a==*b;}
static BOOL pathjoin(WCHAR*d,const WCHAR*a,const WCHAR*b){return copy(d,a)&&cat(d,L"\\")&&cat(d,b);}
static BOOL mkdir_ok(const WCHAR*p){if(__imp_CreateDirectoryW(p,0))return 1;DWORD a=__imp_GetFileAttributesW(p);return a!=0xffffffffu&&(a&0x10)&&!(a&0x400);}
static void die(const WCHAR*s){__imp_MessageBoxW(0,s,TITLE,0x10);__imp_ExitProcess(1);}
static WCHAR registered[CAP],normalized[CAP],walk[CAP];
static BOOL same(const WCHAR*a,const WCHAR*b){return __imp_CompareStringOrdinal(a,-1,b,-1,1)==2;}
/* Restrict to normal absolute local-drive paths; reserve classic Win32 path space. */
static BOOL normalize(const WCHAR *in,WCHAR*out){
 unsigned n=slen(in); if(n<4||n>220||in[1]!=':'||(in[2]!='\\'&&in[2]!='/'))return 0;
 WCHAR drive=in[0];if(!((drive>='A'&&drive<='Z')||(drive>='a'&&drive<='z')))return 0;
 for(unsigned i=3;i<n;i++){
  WCHAR c=in[i];if(c<32||c=='"'||c=='<'||c=='>'||c=='|'||c=='*'||c=='?'||c==':')return 0;
  if(c=='\\'||c=='/'){if(i==3||in[i-1]==' '||in[i-1]=='.'||in[i-1]=='\\'||in[i-1]=='/')return 0;}
 }
 while(n>3&&(in[n-1]=='\\'||in[n-1]=='/'))n--;
 if(n<4||in[n-1]==' '||in[n-1]=='.')return 0;
 DWORD got=__imp_GetFullPathNameW(in,CAP,out,0);
 if(got<4||got>220)return 0;
 while(got>3&&(out[got-1]=='\\'||out[got-1]=='/'))out[--got]=0;
 return got>3;
}
static BOOL load_registered(void){
 DWORD size=sizeof(registered);registered[0]=0;
 int status=__imp_RegGetValueW(HKCU,KEY,L"InstallLocation",2,0,registered,&size);
 if(status==2||status==3){registered[0]=0;return 1;}
 if(status!=0||size<2||size>sizeof(registered)||!normalize(registered,normalized))return 0;
 return copy(registered,normalized);
}
static BOOL default_path(void){
 DWORD n=__imp_GetEnvironmentVariableW(L"LOCALAPPDATA",buf,CAP);if(!n||n>=CAP)return 0;
 return pathjoin(root,buf,L"Programs\\CHiiKUN Office");
}
static BOOL set_paths(const WCHAR*chosen){
 if(!normalize(chosen,normalized))return 0;
 if(!copy(root,normalized))return 0;
 return pathjoin(program,root,L"CHiiKUNOffice.exe")&&pathjoin(removeexe,root,L"Uninstall.exe");
}
/* Check every existing component, refuse junctions/reparse points. Missing
   components are created only after the user confirms installation. */
static BOOL safe_tree(const WCHAR*p,BOOL create){
 if(!copy(walk,p))return 0;
 unsigned n=slen(walk);
 for(unsigned i=3;i<=n;i++){
  if(walk[i]!='\\'&&walk[i]!=0)continue;
  WCHAR ch=walk[i];walk[i]=0;
  DWORD attr=__imp_GetFileAttributesW(walk);
  if(attr==0xffffffffu){
   DWORD e=__imp_GetLastError();
   if(e!=2&&e!=3)return 0;
   if(create&&!mkdir_ok(walk))return 0;
  }else if(!(attr&0x10)||(attr&0x400))return 0;
  walk[i]=ch;
 }
 return 1;
}
static BOOL shortcut_path(int csidl,WCHAR*out){out[0]=0;if(__imp_SHGetFolderPathW(0,csidl,0,0,out)<0)return 0;return cat(out,L"\\CHiiKUN Office.lnk");}
static BOOL remove_if_exists(const WCHAR*p){
 if(__imp_DeleteFileW(p))return 1;
 DWORD e=__imp_GetLastError();return e==2||e==3;
}
static BOOL append_pid(WCHAR*d){DWORD v=__imp_GetCurrentProcessId();WCHAR t[12];unsigned i=0;do{t[i++]=(WCHAR)('0'+v%10);v/=10;}while(v);while(i){WCHAR s[2]={t[--i],0};if(!cat(d,s))return 0;}return 1;}
