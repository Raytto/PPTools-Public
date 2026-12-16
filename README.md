# ppTools

基于 Flow Launcher 2.1.4 的个人 Windows 启动器。双击桌面的 **ppTools** 图标，或按 **Alt + 空格** 呼出搜索框。输入入口名并回车，再输入关键词。按 Esc 收起。

| 入口 | 操作 |
| --- | --- |
| 算式（例如 `170*30`） | 在搜索框直接计算，按回车复制结果。运行 `Build.ps1 -Install` 后，显示和复制的数字均不带千位分隔符，例如 `5100`。 |
| `管理` 或 `ppTools` | 在「网页快开」左侧选关键词，右侧编辑网址和浏览器；在「插件」页切换各项工具的开关。点击「保存」后生效。网址支持 `{query}`，例如输入「关键词 搜索词」。 |
| `find` 或 `dp` | 查询本机 Everything。输入 `find 排序` 切换最近使用、创建时间、文件大小、文件名，也可以在右上角齿轮里更换排序。回车打开选中项。最近使用按 Everything 记录的启动时间，使用 ppTools 打开文件会更新记录。 右键文件可立即打开、打开所在文件夹并选中文件、选择打开方式或查看属性。 菜单浮在原结果上，可直接右键另一项切换目标，Esc 收起菜单后可继续浏览。 |
| `B` → `bookmark` | 输入 `b` 或 `book`，看到高亮的 `bookmark` 和灰色补全提示时，按空格或回车进入书签搜索。多个关键词可用空格分隔。选中书签后回车打开，上下文菜单可复制 Markdown 链接。 |
| `clip` 或「剪贴板」 | 回车打开带文本 / 图片筛选和原文预览的历史面板；也可输入 `clip 搜索词` 直接搜本机历史文本。搜索「图片」显示可恢复的历史图片。回车把选中项放回剪贴板并尝试粘回先前窗口，上下文菜单可选「仅复制」。 |
| `clip 保留 14` | 回车确认后保留 14 天。默认 7 天，可设置 1–3650 天。超过保留期的记录在启动、调整设置和运行期间清理。 |
| `calc` 或「计算器」 | 打开计算器。支持四则、乘方、百分比、科学记数法及常用函数。「函数」可插入三角函数（弧度）、对数、开方、取整和统计函数。点击任意行后按 Ctrl+C 复制结果。Enter 跳到下一行，Ctrl+Enter 可把结果插入下一行。 |
| 应用名 | 在主框直接输入已安装程序的名称。ppTools 搜索开始菜单快捷方式，Flow 的 Program 插件提供其他应用结果。 |

首版在本机保存设置与剪贴板数据，路径为 `%LOCALAPPDATA%\ppTools\Data`。剪贴板支持文本和图片，跳过标为禁止进入历史的内容；输入框切换或窗口权限限制可能需要手动 Ctrl+V。

## 构建和更新

需要 Windows x64、正在运行的 Everything 1.4 客户端、Flow Launcher 2.1.4 便携版及 Everything 官方 SDK 的 `dll\Everything64.dll`。标准构建使用 .NET 9 SDK 或安装了相应目标包的较新 SDK。也可通过 `-CompilerPath` 指定已有的 Roslyn csc.dll，对照这版 Flow 的程序集编译。

```powershell
.\Build.ps1 -FlowDirectory 'C:\path\to\FlowLauncher\app-2.1.4' -EverythingSdkDll 'C:\path\to\Everything64.dll' -Install
```

更新前退出该 Flow 实例，更新后打开 Flow。个人数据库、浏览器收藏、第三方二进制文件和机器配置均保存在源码仓库之外。

运行 `InstallLauncher.ps1 -StartAtLogin` 可生成带图标的 `%LOCALAPPDATA%\ppTools\ppTools.exe`、桌面和开始菜单快捷方式，以及当前用户的登录启动项。省略开关可只安装两个快捷方式。

[Flow 官方发行版](https://github.com/Flow-Launcher/Flow.Launcher/releases/tag/v2.1.4) · [Everything 官方 SDK](https://www.voidtools.com/support/everything/sdk/)

## 结构

`src/Main.cs` 负责指令、结果与设置。书签、Everything、剪贴板与计算纸各自单独维护。新增同类小工具，可在 Main 里注册入口并复用 Flow 的列表；独立工具也可作为另一个 Flow 插件添加。`tests/FlowAcceptance.cs` 是本地验收插件，使用临时文件、测试编辑器和合成的文本与图片，部署包只包含正式插件。
