/* Native Unicode dialog; no extra installer runtime or downloaded assets. */
typedef long long IPTR;
typedef IPTR (WINAPI *DPROC)(HANDLE,unsigned,UPTR,IPTR);
typedef int (WINAPI *BPROC)(HANDLE,unsigned,IPTR,IPTR);
typedef struct {HANDLE owner;const void*root;WCHAR*display;const WCHAR*title;unsigned flags;BPROC callback;IPTR data;int image;} BROWSE;
IMP(HANDLE,GetModuleHandleW,(const WCHAR*));
IMP(IPTR,DialogBoxIndirectParamW,(HANDLE,const void*,HANDLE,DPROC,IPTR));
IMP(BOOL,EndDialog,(HANDLE,IPTR));
IMP(BOOL,SetDlgItemTextW,(HANDLE,int,const WCHAR*));
IMP(unsigned,GetDlgItemTextW,(HANDLE,int,WCHAR*,int));
IMP(BOOL,CheckDlgButton,(HANDLE,int,unsigned));
IMP(unsigned,IsDlgButtonChecked,(HANDLE,int));
IMP(HANDLE,GetDlgItem,(HANDLE,int));
IMP(IPTR,SendMessageW,(HANDLE,unsigned,UPTR,IPTR));
IMP(void*,SHBrowseForFolderW,(BROWSE*));
IMP(BOOL,SHGetPathFromIDListW,(const void*,WCHAR*));
IMP(void,CoTaskMemFree,(void*));
static WCHAR editpath[CAP],picked[CAP],display[CAP];
static BOOL desktop;
#define PATH_ID 101
#define BROWSE_ID 102
#define DESKTOP_ID 103
/* Standard DLGTEMPLATE, 32-bit aligned, with DS_SETFONT and Segoe UI. */
static union {DWORD align;WCHAR data[1024];} dlg;
static unsigned pos;
static void word(unsigned v){dlg.data[pos++]=(WCHAR)v;}
static void dword(DWORD v){word(v);word(v>>16);}
static void str(const WCHAR*s){while(*s)word(*s++);word(0);}
static void align4(void){while(pos&1)word(0);}
static void item_base(DWORD style,int x,int y,int w,int h,int id){
 align4();dword(style);dword(0);word(x);word(y);word(w);word(h);word(id);
}
static void item(DWORD style,int x,int y,int w,int h,int id,int cls,const WCHAR*label){
 item_base(style,x,y,w,h,id);word(0xffff);word(cls);str(label);word(0);
}
static void class_item(DWORD style,int x,int y,int w,int h,int id,const WCHAR*cls){
 item_base(style,x,y,w,h,id);str(cls);word(0);word(0);
}
static void template(void){
 pos=0;dword(0x80c808c0u);dword(0);word(7);
 word(0);word(0);word(330);word(130);word(0);word(0);str(L"CHiiKUN Office 安装");word(9);str(L"Segoe UI");
 item(0x50000000,12,10,306,14,0xffff,0x82,L"请选择 CHiiKUN Office V1.0 RC1 的安装目录");
 item(0x50810080,12,30,249,15,PATH_ID,0x81,L"");
 item(0x50010000,266,29,52,17,BROWSE_ID,0x80,L"浏览...");
 item(0x50000000,12,51,306,26,0xffff,0x82,L"可直接输入完整路径，或浏览选择磁盘/文件夹。浏览时会自动建议 CHiiKUN Office 子目录。文档和工作区仍保留在原数据位置。");
 item(0x50010003,12,82,205,15,DESKTOP_ID,0x80,L"创建桌面快捷方式");
 item(0x50010001,207,108,53,15,1,0x80,L"安装");
 item(0x50010000,265,108,53,15,2,0x80,L"取消");
}
static int WINAPI browse_callback(HANDLE hwnd,unsigned msg,IPTR l,IPTR data){
 (void)l;
 if(msg==1&&data)__imp_SendMessageW(hwnd,0x467,1,data); /* BFFM_SETSELECTIONW */
 return 0;
}
static void browse(HANDLE hwnd){
 __imp_GetDlgItemTextW(hwnd,PATH_ID,editpath,CAP);
 BROWSE bi={hwnd,0,display,L"选择安装位置（将建议 CHiiKUN Office 子目录）",0x51,browse_callback,(IPTR)editpath,0};
 void *pidl=__imp_SHBrowseForFolderW(&bi);
 if(!pidl)return;
 BOOL ok=__imp_SHGetPathFromIDListW(pidl,picked);__imp_CoTaskMemFree(pidl);
 if(!ok){__imp_MessageBoxW(hwnd,L"请选择本地磁盘文件夹。",TITLE,0x30);return;}
 unsigned n=slen(picked);while(n>3&&picked[n-1]=='\\')picked[--n]=0;
 const WCHAR*leaf=picked;for(unsigned i=0;i<n;i++)if(picked[i]=='\\')leaf=picked+i+1;
 if(!same(leaf,L"CHiiKUN Office")&& !same(picked,editpath)){
  if((n&&picked[n-1]!='\\'&&!cat(picked,L"\\"))||!cat(picked,L"CHiiKUN Office"))return;
 }
 __imp_SetDlgItemTextW(hwnd,PATH_ID,picked);
}
static BOOL existing_file_ok(const WCHAR*p){
 DWORD a=__imp_GetFileAttributesW(p);
 if(a==0xffffffffu){DWORD e=__imp_GetLastError();return e==2||e==3;}
 return registered[0]&&same(root,registered)&&!(a&(0x10|0x400));
}
static IPTR WINAPI dialog_proc(HANDLE hwnd,unsigned msg,UPTR w,IPTR l){
 (void)l;
 if(msg==0x110){ /* WM_INITDIALOG */
  __imp_SetDlgItemTextW(hwnd,PATH_ID,root);
  __imp_SendMessageW(__imp_GetDlgItem(hwnd,PATH_ID),0xc5,220,0); /* EM_SETLIMITTEXT */
  __imp_CheckDlgButton(hwnd,DESKTOP_ID,1);
  return 1;
 }
 if(msg==0x10){__imp_EndDialog(hwnd,0);return 1;}
 if(msg!=0x111)return 0;
 switch(w&0xffff){
 case BROWSE_ID:browse(hwnd);return 1;
 case 2:__imp_EndDialog(hwnd,0);return 1;
 case 1:
  __imp_GetDlgItemTextW(hwnd,PATH_ID,editpath,CAP);
  if(!set_paths(editpath)||!safe_tree(root,0)){
   __imp_MessageBoxW(hwnd,L"安装目录无效。请输入有效的本地磁盘完整路径，例如 D:\\Apps\\CHiiKUN Office。目录不能是磁盘根目录、链接目录或超过 220 个字符。",TITLE,0x30);return 1;
  }
  if(registered[0]&&!same(root,registered)){
   __imp_MessageBoxW(hwnd,L"检测到本机已安装 CHiiKUN Office。若要更改磁盘或安装目录，请先在 Windows 设置中卸载现有版本（工作区与文档会保留），再重新安装。",TITLE,0x30);return 1;
  }
  if(!existing_file_ok(program)||!existing_file_ok(removeexe)){
   __imp_MessageBoxW(hwnd,L"该目录中已有冲突的程序文件。请使用原卸载程序清理，或选择其他空目录。",TITLE,0x30);return 1;
  }
  desktop=__imp_IsDlgButtonChecked(hwnd,DESKTOP_ID)==1;
  __imp_EndDialog(hwnd,1);return 1;
 }
 return 0;
}
static BOOL choose_install(void){
 template();
 IPTR status=__imp_DialogBoxIndirectParamW(__imp_GetModuleHandleW(0),dlg.data,0,dialog_proc,0);
 if(status==-1)die(L"无法打开安装目录选择窗口。");
 return status==1;
}
