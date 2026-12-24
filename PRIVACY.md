# 本地数据与隐私 · Privacy

## Windows 轻量版

启动器优先调用 Edge，其次为 Chrome，以本地文件路径打开编辑器。独立窗口使用的浏览器资料在 `%LOCALAPPDATA%\CHiiKUN\Office\BrowserProfile` 下。浏览器、系统同步与打印服务由本机设置控制。切换版本、清除浏览器资料或更换电脑之前，请先把重要内容保存为独立文件。

The launcher opens the editor from a local file. Browser recovery data may remain on this computer. Save independent copies before changing editions or clearing the browser profile.

浏览器编辑器无需账号即可使用。打开文件时，内容会进入当前工作区。保存到磁盘和保存工作区恢复数据是两个独立操作。

- 浏览器可能在当前用户配置中保留工作区和偏好设置。原生宿主和桌面宿主有各自的数据目录。关闭窗口后，恢复内容仍可能保留。
- 在共享设备上请使用独立系统账户。清理本地数据前请先核对已保存的文件，并独立备份重要文档。
- 文件保存在系统同步文件夹时，系统或其他软件可能同步这些文件。浏览器扩展、打印服务和系统同步设置由用户设备管理。
- 报告问题时请使用合成样例。移除截图、日志和文件属性中的姓名、路径、公司内部信息和签名信息。

本项目以本地处理为目标。各平台的断网实测和网络行为审计尚未完成。

The editor works without an account. Local recovery data may persist after you close the window. Keep independent backups and use synthetic files for bug reports. Host and network behavior still needs verification.

## 原生 RC2 存档

RC2 采用本地文件读写，无需账号。设置和自动恢复内容位于 `%LOCALAPPDATA%\CHiiKUN\OfficeNative`，其中可能包含之前打开的文档内容。删除解压目录后这些内容仍可能保留。仅在备份并核对文档后清理。Windows 打印服务和同步文件夹受操作系统及用户配置影响。断网运行和系统级网络行为待实测。

RC2 stores preferences and recovery drafts under `%LOCALAPPDATA%\CHiiKUN\OfficeNative`. Removing the portable directory can leave document contents on this PC. Back up your files before clearing recovery data.
