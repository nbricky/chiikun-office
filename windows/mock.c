/* Linux mock API harness: runs the same launcher object using Win64 ABI shims.
 * Does not simulate the Windows loader or actual Edge browser.
 */
#include <stdio.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>
#include <assert.h>
#include <setjmp.h>
#include <uchar.h>
#define W(x) ((const uint16_t*)u##x)
#define MS __attribute__((ms_abi))
typedef uint16_t Wc;typedef uint32_t D;typedef void* H;
#define PTR(ret,name,args) ret (MS *__imp_##name)args=mock_##name
static jmp_buf j;static int mode,exit_code,shell_count,error_count,write_seen,move_seen;
static char last_file[1024],last_params[8192],last_target[1024];
extern const unsigned char office_html[],office_html_end[];
extern void MS start(void);
static size_t wlen(const Wc*s){size_t i=0;while(s[i])i++;return i;}
static int eq(const Wc*a,const Wc*b){return wlen(a)==wlen(b)&&memcmp(a,b,wlen(a)*2)==0;}
static int utf(const Wc*s,char*out,size_t cap){size_t p=0;while(*s){unsigned x=*s++;if(x<128){if(p+1>=cap)return 0;out[p++]=x;}else if(x<2048){if(p+2>=cap)return 0;out[p++]=192|(x>>6);out[p++]=128|(x&63);}else {if(p+3>=cap)return 0;out[p++]=224|(x>>12);out[p++]=128|((x>>6)&63);out[p++]=128|(x&63);}}out[p]=0;return p+1;}
static D MS mock_GetEnvironmentVariableW(const Wc*k,Wc*out,D cap){const Wc*value=0;if(eq(k,W("LOCALAPPDATA")))value=W("C:\\Users\\张 三\\AppData\\Local");if(eq(k,W("ProgramFiles(x86)")))value=W("C:\\Program Files (x86)");if(eq(k,W("ProgramFiles")))value=W("C:\\Program Files");if(!value)return 0;size_t n=wlen(value);assert(n+1<cap);memcpy(out,value,(n+1)*2);return n;}
PTR(D,GetEnvironmentVariableW,(const Wc*,Wc*,D));
static int MS mock_CreateDirectoryW(const Wc*p,void*v){return 1;} PTR(int,CreateDirectoryW,(const Wc*,void*));
static D MS mock_GetFileAttributesW(const Wc*p){char str[2048];utf(p,str,sizeof str);if(mode==0&&strstr(str,"msedge.exe"))return 0x80;if(mode==1&&strstr(str,"chrome.exe"))return 0x80;return 0xffffffffu;}PTR(D,GetFileAttributesW,(const Wc*));
static H MS mock_CreateFileW(const Wc*p,D a,D b,void*c,D d,D e,H f){utf(p,last_file,sizeof last_file);assert(strstr(last_file,"\\Office\\office-42.tmp"));assert(a==0x40000000u&&d==2);if(mode==4)return (H)(uintptr_t)-1;return (H)123;}PTR(H,CreateFileW,(const Wc*,D,D,void*,D,D,H));
static int MS mock_WriteFile(H h,const void*d,D n,D*w,void*f){assert(h==(H)123);assert(n==(D)(office_html_end-office_html));assert(d==office_html);*w=n;write_seen++;return 1;}PTR(int,WriteFile,(H,const void*,D,D*,void*));
static int MS mock_FlushFileBuffers(H h){return h==(H)123;}PTR(int,FlushFileBuffers,(H));
static int MS mock_CloseHandle(H h){return h==(H)123;}PTR(int,CloseHandle,(H));
static int MS mock_MoveFileExW(const Wc*a,const Wc*b,D flags){utf(b,last_target,sizeof last_target);assert(strstr(last_target,"\\CHiiKUN\\Office\\office.html"));assert(flags==9);move_seen++;return 1;}PTR(int,MoveFileExW,(const Wc*,const Wc*,D));
static int MS mock_DeleteFileW(const Wc*p){return 1;}PTR(int,DeleteFileW,(const Wc*));
static D MS mock_GetCurrentProcessId(void){return 42;}PTR(D,GetCurrentProcessId,(void));
static int MS mock_WideCharToMultiByte(unsigned cp,D flags,const Wc*s,int count,char*out,int cap,const char*def,int*used){assert(cp==65001&&count==-1);return utf(s,out,cap);}PTR(int,WideCharToMultiByte,(unsigned,D,const Wc*,int,char*,int,const char*,int*));
static void MS mock_ExitProcess(D code){exit_code=code;longjmp(j,1);}PTR(void,ExitProcess,(D));
static int MS mock_MessageBoxW(H a,const Wc*s,const Wc*t,unsigned f){error_count++;return 0;}PTR(int,MessageBoxW,(H,const Wc*,const Wc*,unsigned));
static H MS mock_ShellExecuteW(H a,const Wc*b,const Wc*file,const Wc*param,const Wc*dir,int show){shell_count++;utf(file,last_file,sizeof last_file);if(param){utf(param,last_params,sizeof last_params);assert(strstr(last_params,"--app=\"file:///C:/Users/%E5%BC%A0%20%E4%B8%89/AppData/Local/CHiiKUN/Office/office.html\""));assert(strstr(last_params,"--user-data-dir=\"C:\\Users\\张 三\\AppData\\Local\\CHiiKUN\\Office\\BrowserProfile\""));assert(mode==0||mode==1);}else{assert(strstr(last_file,"office.html"));}if(mode==3)return (H)31;return (H)33;}PTR(H,ShellExecuteW,(H,const Wc*,const Wc*,const Wc*,const Wc*,int));
int main(void){for(mode=0;mode<5;mode++){shell_count=error_count=write_seen=move_seen=0;exit_code=-1;if(!setjmp(j))start();assert(exit_code==(mode>=3?1:0));if(mode!=4){assert(write_seen==1&&move_seen==1&&shell_count==1);}else assert(write_seen==0&&shell_count==0);assert(error_count==(mode>=3));if(mode==0)assert(strstr(last_file,"msedge.exe"));if(mode==1)assert(strstr(last_file,"chrome.exe"));if(mode==2)assert(strstr(last_file,"office.html"));printf("mode %d passed\n",mode);}return 0;}
