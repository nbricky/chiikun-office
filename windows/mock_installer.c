/* Linux process-level Win64 ABI mocks, not a Windows GUI/loader test. */
#include <stdio.h>
#include <stdint.h>
#include <string.h>
#include <assert.h>
#include <setjmp.h>
#include <uchar.h>
#define W(x) ((const uint16_t*)u##x)
#define MS __attribute__((ms_abi))
typedef uint16_t Wc;typedef uint32_t D;typedef void* H;
#define PTR(ret,n,args) ret (MS *__imp_##n)args=mock_##n
extern void MS start(void);
static jmp_buf j;static int mode,exit_code,prompts,writes,moves,links,registrations,launches,deletes,regdelete,dirs,copies,dialog_result,last_progress,progress_calls,posted,launch_shown,finish_enabled;
static Wc field[2048];
static const Wc *def=W("C:\\Users\\测试 空格\\AppData\\Local\\Programs\\CHiiKUN Office"),*custom=W("D:\\软件 Apps\\CHiiKUN Office"),*typed=W("E:\\My Apps\\Office");
static const Wc *expected(void){return mode==7||(mode>=10&&mode<=13)?custom:mode==8?typed:def;}
static int wcmp(const Wc*a,const Wc*b){while(*a&&*a==*b){a++;b++;}return *a==*b;}
static int contains(const Wc*a,const Wc*b){for(;*a;a++){const Wc*x=a,*y=b;while(*y&&*x==*y){x++;y++;}if(!*y)return 1;}return 0;}
static D set(Wc*out,D cap,const Wc*s){D n=0;while(s[n])n++;assert(n+1<=cap);memcpy(out,s,(n+1)*2);return n;}
static D MS mock_GetEnvironmentVariableW(const Wc*k,Wc*out,D cap){assert(wcmp(k,W("LOCALAPPDATA")));return set(out,cap,W("C:\\Users\\测试 空格\\AppData\\Local"));}
PTR(D,GetEnvironmentVariableW,(const Wc*,Wc*,D));
static D MS mock_GetFileAttributesW(const Wc*p){
 if(mode>=10&&mode<=13&&contains(p,W("Uninstall.exe")))return 0x80;
 if(mode>=10&&mode<=13&&contains(p,W("CHiiKUNOffice.exe")))return 0x80;
 if(mode>=10&&mode<=13)return 0x10;
 if(mode==9&&contains(p,W("Programs")))return contains(p,W(".exe"))?0x80:0x10;
 return 0xffffffffu;
} PTR(D,GetFileAttributesW,(const Wc*));
static int MS mock_CreateDirectoryW(const Wc*p,void*v){dirs++;return 1;} PTR(int,CreateDirectoryW,(const Wc*,void*));
static int MS mock_RemoveDirectoryW(const Wc*p){assert(wcmp(p,expected()));return 1;} PTR(int,RemoveDirectoryW,(const Wc*));
static int MS mock_DeleteFileW(const Wc*p){assert(!contains(p,W("BrowserProfile")));assert(contains(p,W("CHiiKUN"))||contains(p,W("Uninstall.exe")));deletes++;return mode!=11;} PTR(int,DeleteFileW,(const Wc*));
static D MS mock_GetLastError(void){return mode==11?5:2;} PTR(D,GetLastError,(void));
static D MS mock_GetCurrentProcessId(void){return 42;} PTR(D,GetCurrentProcessId,(void));
static void MS mock_ExitProcess(D c){exit_code=c;longjmp(j,1);} PTR(void,ExitProcess,(D));
static int MS mock_MessageBoxW(H h,const Wc*s,const Wc*t,unsigned f){prompts++;return f==0x24?6:1;} PTR(int,MessageBoxW,(H,const Wc*,const Wc*,unsigned));
static H MS mock_ShellExecuteW(H h,const Wc*op,const Wc*file,const Wc*param,const Wc*dir,int show){launches++;if(mode==10){assert(contains(file,W("CHiiKUNUninstall-")));assert(wcmp(param,W("--cleanup \"D:\\软件 Apps\\CHiiKUN Office\"")));}else{assert(contains(file,W("CHiiKUNOffice.exe")));assert(wcmp(dir,expected()));}return(H)33;} PTR(H,ShellExecuteW,(H,const Wc*,const Wc*,const Wc*,const Wc*,int));
static int MS mock_SHGetFolderPathW(H a,int id,H c,D d,Wc*out){set(out,260,id==2?W("C:\\Users\\测试\\Programs"):W("C:\\Users\\测试\\Desktop"));return 0;} PTR(int,SHGetFolderPathW,(H,int,H,D,Wc*));
static H MS mock_CreateFileW(const Wc*p,D a,D b,void*c,D d,D e,H f){assert(contains(p,expected()));assert(contains(p,W(".tmp.42")));assert(d==1);return mode==2?(H)(uintptr_t)-1:(H)123;}
PTR(H,CreateFileW,(const Wc*,D,D,void*,D,D,H));
static int MS mock_WriteFile(H h,const void*d,D n,D*w,void*f){assert(h==(H)123&&n>1000);assert(((const unsigned char*)d)[0]=='M'&&((const unsigned char*)d)[1]=='Z');writes++;*w=n;return 1;} PTR(int,WriteFile,(H,const void*,D,D*,void*));
static int MS mock_FlushFileBuffers(H h){return 1;} PTR(int,FlushFileBuffers,(H));
static int MS mock_CloseHandle(H h){return 1;} PTR(int,CloseHandle,(H));
static int MS mock_MoveFileExW(const Wc*a,const Wc*b,D flags){assert(contains(b,expected()));assert(flags==9);moves++;return 1;}
PTR(int,MoveFileExW,(const Wc*,const Wc*,D));
static void *linkvt[21],*persistvt[7],**linkobj=linkvt,**persistobj=persistvt;
static int MS query(void*p,const void*i,void**out){*out=&persistobj;return 0;}
static unsigned MS release(void*p){return 0;}
static int MS setstr(void*p,const Wc*s){return 0;}
static int MS seticon(void*p,const Wc*s,int i){return 0;}
static int MS savefile(void*p,const Wc*s,int remember){assert(contains(s,W("CHiiKUN Office.lnk")));links++;return mode==3?-1:0;}
static int MS mock_CoInitializeEx(void*a,D b){return 0;} PTR(int,CoInitializeEx,(void*,D));
static void MS mock_CoUninitialize(void){} PTR(void,CoUninitialize,(void));
static int MS mock_CoCreateInstance(const void*a,void*b,D c,const void*d,void**out){linkvt[0]=query;linkvt[2]=release;linkvt[20]=setstr;linkvt[7]=setstr;linkvt[9]=setstr;linkvt[17]=seticon;persistvt[2]=release;persistvt[6]=savefile;*out=&linkobj;return 0;} PTR(int,CoCreateInstance,(const void*,void*,D,const void*,void**));
static int MS mock_RegCreateKeyExW(H root,const Wc*k,D a,Wc*b,D c,D d,void*e,H*out,D*f){assert((uintptr_t)root==0xffffffff80000001ULL);assert(contains(k,W("Uninstall\\CHiiKUNOffice")));*out=(H)32;return 0;} PTR(int,RegCreateKeyExW,(H,const Wc*,D,Wc*,D,D,void*,H*,D*));
static int MS mock_RegSetValueExW(H h,const Wc*k,D a,D typ,const void*v,D size){assert(h==(H)32);if(wcmp(k,W("DisplayVersion")))assert(wcmp(v,W("1.0.0-rc.1")));if(wcmp(k,W("UninstallString")))assert(contains(v,expected())&&contains(v,W("Uninstall.exe\"")));if(wcmp(k,W("InstallLocation")))assert(wcmp(v,expected()));registrations++;return 0;} PTR(int,RegSetValueExW,(H,const Wc*,D,D,const void*,D));
static int MS mock_RegCloseKey(H h){return 0;} PTR(int,RegCloseKey,(H));
static int MS mock_RegDeleteKeyW(H h,const Wc*k){assert(contains(k,W("Uninstall\\CHiiKUNOffice")));regdelete++;return 0;} PTR(int,RegDeleteKeyW,(H,const Wc*));
static D MS mock_GetModuleFileNameW(H h,Wc*out,D cap){return set(out,cap,W("D:\\软件 Apps\\CHiiKUN Office\\Uninstall.exe"));} PTR(D,GetModuleFileNameW,(H,Wc*,D));
static D MS mock_GetTempPathW(D cap,Wc*out){return set(out,cap,W("C:\\Users\\测试\\Temp\\"));} PTR(D,GetTempPathW,(D,Wc*));
static int MS mock_CopyFileW(const Wc*a,const Wc*b,int fail){assert(fail==1&&contains(b,W("CHiiKUNUninstall-42.exe")));copies++;return 1;} PTR(int,CopyFileW,(const Wc*,const Wc*,int));
static void MS mock_Sleep(D a){} PTR(void,Sleep,(D));
static const Wc* MS mock_GetCommandLineW(void){return W("mock");} PTR(const Wc*,GetCommandLineW,(void));
static Wc** MS mock_CommandLineToArgvW(const Wc*s,int*n){static const Wc*args[]={W("mock"),W("--cleanup"),0,0};args[2]=mode==13?typed:custom;*n=mode==10?1:3;return (Wc**)args;} PTR(Wc**,CommandLineToArgvW,(const Wc*,int*));
static H MS mock_LocalFree(H a){return 0;} PTR(H,LocalFree,(H));

static D MS mock_GetFullPathNameW(const Wc*p,D cap,Wc*out,Wc**f){return set(out,cap,p);} PTR(D,GetFullPathNameW,(const Wc*,D,Wc*,Wc**));
static int MS mock_CompareStringOrdinal(const Wc*a,int n,const Wc*b,int m,int ignore){return wcmp(a,b)?2:1;} PTR(int,CompareStringOrdinal,(const Wc*,int,const Wc*,int,int));
static int MS mock_RegGetValueW(H h,const Wc*k,const Wc*name,D flags,D*typ,void*v,D*size){
 if(mode==9||mode==14||(mode>=10&&mode<=13)){D n=set(v,*size/2,mode==9||mode==14?def:custom);*size=(n+1)*2;return 0;}
 return 2;
} PTR(int,RegGetValueW,(H,const Wc*,const Wc*,D,D*,void*,D*));
typedef long long I;typedef unsigned long long U;typedef I (MS *PROC)(H,unsigned,U,I);
static H MS mock_GetModuleHandleW(const Wc*p){return(H)1;} PTR(H,GetModuleHandleW,(const Wc*));
static int MS mock_EndDialog(H h,I n){dialog_result=(int)n;return 1;} PTR(int,EndDialog,(H,I));
static int MS mock_SetDlgItemTextW(H h,int id,const Wc*s){if(id==101)set(field,2048,s);else if(id==204)assert(wcmp(s,expected()));else assert(id==202||id==205||id==1);return 1;} PTR(int,SetDlgItemTextW,(H,int,const Wc*));
static unsigned MS mock_GetDlgItemTextW(H h,int id,Wc*out,int cap){assert(id==101);return set(out,cap,field);} PTR(unsigned,GetDlgItemTextW,(H,int,Wc*,int));
static int MS mock_CheckDlgButton(H h,int id,unsigned value){assert((id==103||id==203)&&value==1);return 1;} PTR(int,CheckDlgButton,(H,int,unsigned));
static unsigned MS mock_IsDlgButtonChecked(H h,int id){if(id==203)return mode==15?0:1;assert(id==103);return mode==8?0:1;} PTR(unsigned,IsDlgButtonChecked,(H,int));
static H MS mock_GetDlgItem(H h,int id){assert(id==101||id==201||id==202||id==203||id==1);return (H)(uintptr_t)id;} PTR(H,GetDlgItem,(H,int));
static I MS mock_SendMessageW(H h,unsigned msg,U w,I l){
 if(msg==0x406){assert(h==(H)201&&w==0&&l==100);}
 if(msg==0x402){assert(h==(H)201&&w<=100&&(int)w>=last_progress);last_progress=(int)w;progress_calls++;}
 return 0;
} PTR(I,SendMessageW,(H,unsigned,U,I));
static void* MS mock_SHBrowseForFolderW(void*p){return mode==7?(void*)42:0;} PTR(void*,SHBrowseForFolderW,(void*));
static int MS mock_SHGetPathFromIDListW(const void*p,Wc*out){assert(p==(void*)42);set(out,260,W("D:\\软件 Apps"));return 1;} PTR(int,SHGetPathFromIDListW,(const void*,Wc*));
static void MS mock_CoTaskMemFree(void*p){assert(p==(void*)42);} PTR(void,CoTaskMemFree,(void*));

static int MS mock_InitCommonControlsEx(const void*p){const D*d=p;assert(d[0]==8&&d[1]==0x20);return 1;} PTR(int,InitCommonControlsEx,(const void*));
static int MS mock_PostMessageW(H h,unsigned msg,U wp,I lp){assert(msg==0x8001);posted++;return mode!=17;} PTR(int,PostMessageW,(H,unsigned,U,I));
static int MS mock_UpdateWindow(H h){return 1;} PTR(int,UpdateWindow,(H));
static int MS mock_EnableWindow(H h,int enabled){assert(h==(H)1&&enabled);finish_enabled++;return 1;} PTR(int,EnableWindow,(H,int));
static int MS mock_ShowWindow(H h,int show){assert(h==(H)203&&show==5);launch_shown++;return 1;} PTR(int,ShowWindow,(H,int));
static I MS mock_DialogBoxIndirectParamW(H h,const void*t,H owner,PROC proc,I init){
 const Wc*a=t;
 if(a[4]==6){ /* progress dialog */
  dialog_result=-2;proc((H)1,0x110,0,0);assert(posted==1);
  if(mode!=17){
   assert(dialog_result==-2);
   proc((H)1,0x10,0,0);assert(dialog_result==-2); /* Close blocked during commit. */
   proc((H)1,0x8001,0,0);
  }
  assert(finish_enabled==1);
  if(mode==2||mode==3||mode==17){assert(last_progress<100&&launch_shown==0);}
  else {assert(last_progress==100&&launch_shown==1&&progress_calls==6);}
  if(mode==16)proc((H)1,0x10,0,0);
  else proc((H)1,0x111,1,0);
  assert(dialog_result==0||dialog_result==1);
  return dialog_result;
 }
 assert(a[4]==7); /* directory dialog */
 dialog_result=-2;proc((H)1,0x110,0,0);assert(wcmp(field,def));assert(dialog_result==-2);
 if(mode==1){proc((H)1,0x111,2,0);return dialog_result;}
 if(mode==4){set(field,2048,W("C:\\"));proc((H)1,0x111,1,0);assert(dialog_result==-2);proc((H)1,0x111,2,0);return dialog_result;}
 if(mode==7){proc((H)1,0x111,102,0);assert(wcmp(field,custom));}
 if(mode==8)set(field,2048,typed);
 if(mode==14){set(field,2048,custom);proc((H)1,0x111,1,0);assert(dialog_result==-2);proc((H)1,0x111,2,0);return dialog_result;}
 proc((H)1,0x111,1,0);assert(dialog_result==1);return dialog_result;
} PTR(I,DialogBoxIndirectParamW,(H,const void*,H,PROC,I));
int main(int argc,char**argv){
 int setup[]={0,1,2,3,4,7,8,9,14,15,16,17};int uninst[]={10,11,12,13};
 int *cases=argc>1?uninst:setup,count=argc>1?4:12;
 for(int k=0;k<count;k++){
  mode=cases[k];exit_code=-1;prompts=writes=moves=links=registrations=launches=deletes=regdelete=dirs=copies=last_progress=progress_calls=posted=launch_shown=finish_enabled=0;
  if(!setjmp(j))start();
  if(mode==0||mode==7||mode==9)assert(exit_code==0&&writes==2&&moves==2&&links==2&&registrations==8&&launches==1);
  if(mode==8)assert(exit_code==0&&writes==2&&moves==2&&links==1&&registrations==8&&launches==1);
  if(mode==1||mode==4||mode==14)assert(exit_code==0&&writes==0&&dirs==0);
  if(mode==2)assert(exit_code==1&&writes==0&&registrations==0);
  if(mode==3)assert(exit_code==2&&writes==2&&registrations==8&&links==2);
  if(mode==10)assert(exit_code==0&&copies==1&&launches==1&&deletes==0);
  if(mode==11)assert(exit_code==1&&deletes==1&&regdelete==0);
  if(mode==12)assert(exit_code==0&&deletes==4&&regdelete==1);
  if(mode==13)assert(exit_code==1&&deletes==0&&regdelete==0);
  if(mode==15||mode==16)assert(exit_code==0&&writes==2&&links==2&&registrations==8&&launches==0);
  if(mode==17)assert(exit_code==1&&writes==0&&dirs==0&&launches==0);
  printf("Installer ABI mock case %d PASS\n",mode);
 }
}
