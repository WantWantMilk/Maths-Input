# Maths Input

Maths Input 是一款 Windows 手写数学输入面板。它延续了经典数学输入面板的操作方式，使用 WinUI 3 构建界面，由 Windows 数学识别器在本机识别笔迹并预览公式。

## 功能

- 使用鼠标或触控笔书写，支持擦除、选择并更正、撤销和重做。
- 书写范围扩大时，窗口跟随 Windows 原生书写区调整大小。
- 面板默认置顶。书写、切换工具和点击「插入」时，面板保留当前编辑器的键盘焦点。
- 支持复制 MathML，并在本次运行中保留最近 20 条不同的复制或插入记录。

## 安装与使用

需要 Windows 10 版本 2004 或更高版本，或 Windows 11（x64），并启用 Windows「可选功能」中的「数学识别器」。

在 GitHub 的 **Releases** 页面下载并运行安装程序。安装目录默认为 `D:\MathsInput`，安装时可以修改。已经安装 1.0.0 的用户可以先关闭面板，再运行 `Maths Input Update.exe` 更新到 1.0.1。

1. 将光标放在目标应用的编辑位置。
2. 直接在 Maths Input 的黄色区域书写，在上方确认识别结果。
3. 点击「插入」将结果发往当前编辑位置，或点击「复制」获取原始 MathML。

| 目标 | 插入格式 |
| --- | --- |
| Word 正文 | MathML，可由 Word 导入为可编辑公式 |
| PowerPoint、桌面 OneNote | 常见公式提供富文本格式。PowerPoint 已测试，桌面 OneNote 待验证 |
| 普通文本框 | 线性公式文本，例如 `(1)/(x)` |

「复制」和「插入」都会更新系统剪贴板。点击标题栏会激活面板，如需继续插入，请先把光标放回目标编辑位置。

## 从源码构建

在 Windows x64 上安装 .NET 8 SDK，在仓库根目录打开 PowerShell 并运行以下命令。构建脚本通过 NuGet 还原 Windows App SDK 和 Windows SDK Build Tools。

```powershell
.\MathPanel\Build.ps1
```

输出位于 `MathPanel/publish/`。运行其中的 `Maths Input.exe` 时，请保留同目录的运行文件。可用以下命令验证原生符号识别、撤销、重做和分式识别。

```powershell
& ".\MathPanel\publish\Maths Input.exe" --test 2>&1 | Out-String
```

## 打包安装程序

安装 Inno Setup 7，并将 `ISCC.exe` 所在目录加入 `PATH`。在仓库根目录执行以下命令，生成 `Maths Input Setup.exe`。

```powershell
.\MathPanel\Build.ps1 -Output (Join-Path $PWD.Path "Maths Input")
Copy-Item -LiteralPath ".\使用说明.txt" -Destination ".\Maths Input"
ISCC.exe ".\Maths Input.iss"
```

使用同一份构建产物还可编译 `Maths Input Update.exe`。这个增量包检查 1.0.0 原版的文件版本和校验值。

```powershell
ISCC.exe --define=UpdateOnly ".\Maths Input.iss"
```


## 反馈

欢迎通过 GitHub Issues 反馈问题。请附上 Maths Input 版本、Windows 版本、目标应用及复现步骤。
