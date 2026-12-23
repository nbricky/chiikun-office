/* Native common-control progress, reported only after actual installation stages. */
typedef struct {DWORD size,classes;} INITCC;
IMP(BOOL,InitCommonControlsEx,(const INITCC*));
IMP(BOOL,PostMessageW,(HANDLE,unsigned,UPTR,IPTR));
IMP(BOOL,UpdateWindow,(HANDLE));
IMP(BOOL,EnableWindow,(HANDLE,BOOL));
IMP(BOOL,ShowWindow,(HANDLE,int));
#define WORK_MSG 0x8001
#define PROGRESS_ID 201
#define STATUS_ID 202
#define RUN_ID 203
#define DEST_ID 204
#define HEADING_ID 205
static int install_status=1;
static BOOL finished;
static void progress_template(void){
 pos=0;dword(0x80c808c0u);dword(0);word(6);
 word(0);word(0);word(330);word(132);word(0);word(0);
 str(L"CHiiKUN Office 安装");word(9);str(L"Segoe UI");
 item(0x50000000,12,10,306,14,HEADING_ID,0x82,L"正在安装 CHiiKUN Office V1.0 RC1");
 item(0x50000000,12,28,306,12,DEST_ID,0x82,L"");
 class_item(0x50000001,12,46,306,12,PROGRESS_ID,L"msctls_progress32");
 item(0x50000000,12,63,306,27,STATUS_ID,0x82,L"正在准备安装...");
 item(0x40010003,12,92,230,15,RUN_ID,0x80,L"安装完成后立即运行 CHiiKUN Office");
 item(0x58010001,265,109,53,15,1,0x80,L"完成");
}
static void report(HANDLE hwnd,unsigned percent,const WCHAR *status){
 HANDLE bar=__imp_GetDlgItem(hwnd,PROGRESS_ID);
 __imp_SendMessageW(bar,0x402,percent,0); /* PBM_SETPOS */
 __imp_SetDlgItemTextW(hwnd,STATUS_ID,status);
 __imp_UpdateWindow(bar);__imp_UpdateWindow(__imp_GetDlgItem(hwnd,STATUS_ID));
 __imp_UpdateWindow(hwnd);
}
static void finish_ui(HANDLE hwnd,int result,const WCHAR *message){
 install_status=result;finished=1;
 if(!result){
  report(hwnd,100,L"100% · 安装成功。可从开始菜单启动或从 Windows 设置卸载。");
  __imp_SetDlgItemTextW(hwnd,HEADING_ID,L"CHiiKUN Office 安装完成");
  __imp_CheckDlgButton(hwnd,RUN_ID,1);
  __imp_ShowWindow(__imp_GetDlgItem(hwnd,RUN_ID),5);
 }else{
  __imp_SetDlgItemTextW(hwnd,HEADING_ID,L"安装未能完成");
  __imp_SetDlgItemTextW(hwnd,STATUS_ID,message);
  __imp_SetDlgItemTextW(hwnd,1,L"关闭");
 }
 __imp_EnableWindow(__imp_GetDlgItem(hwnd,1),1);
 __imp_UpdateWindow(hwnd);
 /* Explicit errors remain visible and prevent the launch option. */
 if(result)__imp_MessageBoxW(hwnd,message,TITLE,0x30);
}
static void perform_install(HANDLE hwnd){
 report(hwnd,0,L"正在检查安装目录...");
 if(!safe_tree(root,1)){finish_ui(hwnd,1,L"无法创建安装目录。请检查磁盘和权限，再选择可写目录。");return;}
 report(hwnd,15,L"15% · 正在写入卸载程序...");
 if(!install_file(removeexe,uninstall_payload,uninstall_payload_end)){finish_ui(hwnd,1,L"无法写入卸载程序。安装未完成。");return;}
 report(hwnd,35,L"35% · 正在写入办公程序...");
 if(!install_file(program,office_html,office_html_end)){finish_ui(hwnd,1,L"无法写入办公程序。请关闭正在运行的 CHiiKUN Office 后重试；如需清理，可运行安装目录内的 Uninstall.exe。");return;}
 report(hwnd,70,L"70% · 正在注册卸载信息...");
 BOOL reg=register_uninstall();
 report(hwnd,85,L"85% · 正在创建开始菜单及所选快捷方式...");
 BOOL link=shortcut_path(2,menu)&&make_link(menu);
 BOOL desktopOK=!desktop||(shortcut_path(16,desk)&&make_link(desk));
 if(!reg||!link||!desktopOK){finish_ui(hwnd,2,L"程序已写入，但卸载记录或快捷方式创建失败。可重新安装至原路径修复，必要时先从原目录运行卸载程序。");return;}
 finish_ui(hwnd,0,0);
}
static IPTR WINAPI progress_proc(HANDLE hwnd,unsigned msg,UPTR w,IPTR l){
 (void)l;
 if(msg==0x110){
  finished=0;install_status=1;
  __imp_SetDlgItemTextW(hwnd,DEST_ID,root);
  __imp_SendMessageW(__imp_GetDlgItem(hwnd,PROGRESS_ID),0x406,0,100); /* PBM_SETRANGE32 */
  if(!__imp_PostMessageW(hwnd,WORK_MSG,0,0))finish_ui(hwnd,1,L"无法启动安装任务。");
  return 1;
 }
 if(msg==WORK_MSG){if(!finished)perform_install(hwnd);return 1;}
 if(msg==0x10){if(finished)__imp_EndDialog(hwnd,0);return 1;}
 if(msg==0x111){
  if(!finished)return 1;
  if((w&0xffff)==1){__imp_EndDialog(hwnd,!install_status&&__imp_IsDlgButtonChecked(hwnd,RUN_ID)==1?1:0);return 1;}
  if((w&0xffff)==2){__imp_EndDialog(hwnd,0);return 1;}
 }
 return 0;
}
static IPTR progress_install(void){
 INITCC init={sizeof(INITCC),0x20};
 if(!__imp_InitCommonControlsEx(&init))die(L"无法初始化 Windows 进度条组件。");
 progress_template();
 IPTR result=__imp_DialogBoxIndirectParamW(__imp_GetModuleHandleW(0),dlg.data,0,progress_proc,0);
 if(result==-1)die(L"无法打开安装进度窗口。");
 return result;
}
