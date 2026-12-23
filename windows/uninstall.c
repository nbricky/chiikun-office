#include "install_common.h"
IMP(int,RegDeleteKeyW,(HKEY,const WCHAR*));
IMP(DWORD,GetModuleFileNameW,(HANDLE,WCHAR*,DWORD));
IMP(DWORD,GetTempPathW,(DWORD,WCHAR*));
IMP(BOOL,CopyFileW,(const WCHAR*,const WCHAR*,BOOL));
IMP(void,Sleep,(DWORD));
IMP(const WCHAR*,GetCommandLineW,(void));
IMP(WCHAR**,CommandLineToArgvW,(const WCHAR*,int*));
IMP(HANDLE,LocalFree,(HANDLE));
static WCHAR self[CAP],temp[CAP],params[CAP],chosen[CAP];
void WINAPI start(void){
 if(!load_registered())die(L"无法读取卸载记录。");
 int n=0;WCHAR **args=__imp_CommandLineToArgvW(__imp_GetCommandLineW(),&n);
 BOOL cleanup=args&&n==3&&eq(args[1],L"--cleanup");
 if(cleanup){if(!copy(chosen,args[2]))die(L"卸载路径过长。");}
 else if(!args||n!=1)die(L"无效的卸载参数。");
 if(args)__imp_LocalFree(args);
 if(!cleanup){
  DWORD a=__imp_GetModuleFileNameW(0,self,CAP);
  if(!a||a>=CAP)die(L"无法获取当前卸载程序的位置。");
  int i=(int)a-1;while(i>=0&&self[i]!='\\')i--;
  if(i<3||!same(self+i+1,L"Uninstall.exe"))die(L"请从原安装目录或 Windows 设置执行卸载。");
  if(!copy(chosen,self))die(L"卸载路径过长。");
  chosen[i]=0;
 }
 if(!set_paths(chosen)||!safe_tree(root,0))die(L"无法获取安全的安装位置。");
 if(registered[0]&&!same(root,registered))die(L"卸载位置与当前安装记录不一致。请从 Windows 设置卸载。");
 DWORD attr=__imp_GetFileAttributesW(removeexe);
 if(attr==0xffffffffu||(attr&(0x10|0x400)))die(L"未找到有效的原安装卸载程序。");
 attr=__imp_GetFileAttributesW(program);
 if(attr!=0xffffffffu&&(attr&(0x10|0x400)))die(L"安装目录中程序文件异常，未执行删除。");
 if(!cleanup){
  if(__imp_MessageBoxW(0,L"卸载 CHiiKUN Office？\n\n将删除安装程序、办公应用及快捷方式，保留独立文档与工作区数据。",TITLE,0x24)!=6)__imp_ExitProcess(0);
  DWORD b=__imp_GetTempPathW(CAP,temp);
  if(!b||b>=CAP||!cat(temp,L"CHiiKUNUninstall-")||!append_pid(temp)||!cat(temp,L".exe"))die(L"无法创建卸载临时路径。");
  if(!copy(params,L"--cleanup \"")||!cat(params,root)||!cat(params,L"\""))die(L"卸载路径过长。");
  if(!__imp_CopyFileW(self,temp,1))die(L"无法创建卸载临时程序。");
  if((UPTR)__imp_ShellExecuteW(0,L"open",temp,params,0,1)<=32){__imp_DeleteFileW(temp);die(L"无法启动卸载清理。");}
  __imp_ExitProcess(0);
 }
 if(!remove_if_exists(program))die(L"程序文件仍在使用或无法删除。请关闭应用后重新卸载。工作区未被删除。");
 /* Only remove globally named links/registration for the matching install. */
 if(registered[0]){
  BOOL shortcutOK=shortcut_path(2,menu)&&remove_if_exists(menu);
  shortcutOK=shortcut_path(16,desk)&&remove_if_exists(desk)&&shortcutOK;
  if(!shortcutOK)die(L"已删除程序文件，但部分快捷方式未能清理。可重新运行卸载程序。");
 }
 BOOL removed=0;
 for(int i=0;i<50;i++){if(remove_if_exists(removeexe)){removed=1;break;}__imp_Sleep(100);}
 if(!removed)die(L"程序已删除，但无法移除安装目录中的卸载程序。请稍后重新运行 Uninstall.exe。");
 if(registered[0]){
  int status=__imp_RegDeleteKeyW(HKCU,KEY);
  if(status!=0&&status!=2)die(L"已删除程序文件，但卸载记录未能清理。");
 }
 __imp_RemoveDirectoryW(root); /* Nonrecursive: never remove user files. */
 __imp_MessageBoxW(0,L"CHiiKUN Office 已卸载。\n\n文档与工作区数据已保留。",TITLE,0x40);
 __imp_ExitProcess(0);
}
