<img src="assets/desktop-layouts.png" alt="" width="72" align="right">

# 桌面布局助手

[English](README.md) · [下载 Windows 安装包](https://github.com/logrosTK/desktop-layouts/releases/latest)

为笔记本单屏和不同的扩展屏组合保存桌面图标位置。切换屏幕时，可以手动恢复任意一份布局，也可以自动恢复该配置的默认布局。

## 安装

1. 在 Windows 10 或 11 上，从 Releases 下载并运行 `DesktopLayouts-Setup.exe`。
2. 选择简体中文或英文，并指定安装目录。安装程序为当前用户安装，可创建开始菜单入口和可选的桌面快捷方式。
3. 打开 **桌面布局助手**。新版会从原来的目录读取旧布局。

本版安装包未签名，Windows 可能显示 SmartScreen 提示。发布页提供 SHA-256 校验文件。

## 使用

1. 外接屏时在 Windows 里选择 **扩展**。桌面右键 → **查看**，取消勾选 **自动排列图标**。
2. 摆好图标后，可选中一套布局点 **保存当前位置**，也可以点 **新建并保存…**。右侧预览显示保存时的所有屏幕，点击屏幕可放大，悬停图标可查看名称。
3. 点 **恢复布局** 应用选中的布局。需要自动切换时，为每套显示器配置选一个默认布局，再勾选 **插拔屏幕后自动恢复**。临时手动恢复的布局会保留到下次切屏。
4. 用 **布局 → 撤销上次恢复** 或 **Ctrl+Z** 找回本次运行中上次恢复前的位置。撤销时需要接回对应屏幕。

开启自动恢复后，关闭窗口会留在通知区域。可以在 **选项 → 登录 Windows 时启动** 中开启登录启动。要停止程序，从托盘菜单选择 **退出**。

恢复时会核对屏幕排列、主屏、分辨率、缩放、任务栏工作区和图标间距。自动恢复还会匹配 Windows 提供的设备标识。两台屏幕即使分辨率相同，只要 Windows 能分别识别，就可以设置各自的默认布局。

## 布局文件

**布局** 菜单支持重命名、删除、导出和导入。导入遇到重名会加编号。若导入的默认布局与现有默认布局属于同一屏幕配置，优先保留现有默认设置。

数据保存在本机的 `%LOCALAPPDATA%\DesktopLayouts`。布局备份可能包含图标名称、路径、缩略图和屏幕排列，分享前请查看内容。卸载时会保留布局数据。程序无遥测和云同步。

## 构建与测试

在 Windows 上进入仓库目录后运行以下命令。打包需要 [Inno Setup 7](https://jrsoftware.org/inno-setup/downloads)。

```powershell
.\build.ps1 -Package
.\test.ps1
```

安装包输出到 `dist\DesktopLayouts-Setup.exe`。可用 `-InnoCompiler` 指定编译器。若 Inno Setup 6.7 的 `Languages` 目录已包含上游的 `ChineseSimplified.isl`，也可用于打包。

[更新日志](CHANGELOG.md) · [参与贡献](CONTRIBUTING.md) · [MIT 许可证](LICENSE)
