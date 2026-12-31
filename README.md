**中文** ｜ [English](README.en.md)

# LocalSend 简约版（换皮）

把开源 [LocalSend](https://github.com/localsend/localsend) 的 Windows / Android 客户端重做成简约界面，协议与功能不变，只重做视觉与交互。

```
desktop/   Windows 版：C# + WPF 外壳（对齐 LocalSend v2 协议）
android/   Android 版：localsend 1.19.2 工程（Flutter + Rust），前端改皮 + 图标重做
```

## 拖动到卡片自动发送，免去二次确认

在「发送」页把文件或文件夹直接拖到附近设备的卡片上，松手即开始传输——不用先选文件、再点发送按钮，也不用再弹二次确认框。拖到哪张卡就发给哪台设备，卡片会给出高亮反馈，下方同时出现进度条。

<img src="docs/screenshots/drag-to-send.gif" width="620" alt="拖动到卡片自动发送">

## 下载（免编译）

到 [Releases](https://github.com/imyihu/localsend-simple/releases/latest) 取现成安装包：

| 平台 | 文件 | 说明 |
|---|---|---|
| Windows | `localsend-simple-windows-portable.zip` | 便携压缩包，解压后双击 `localsend-simple.exe` 即用 |
| Android | `localsend-simple-arm64.apk` | 仅 arm64-v8a，白底青盘启动图标 |
| Android（共存版） | `localsend-simple-arm64-coexist.apk` | 包名带 `.s` 后缀：`org.localsend.localsend_app.s`，桌面名字显示 **LocalSend S**。**包名不同，可与原版/旧版同时装在同一台手机上**（其余界面、功能、协议完全一致） |

## 截图

**Windows 版**（自绘标题栏、左侧四页签、值右对齐）

| 发送 | 接收 | 设置 |
|---|---|---|
| <img src="docs/screenshots/desktop-send.png" width="280" alt="发送"> | <img src="docs/screenshots/desktop-receive.png" width="280" alt="接收"> | <img src="docs/screenshots/desktop-settings.png" width="280" alt="设置"> |

**Android 版**（白底卡片、等线三角标记、底部标签栏）

| 接收 | 发送 | 设置 |
|---|---|---|
| <img src="docs/screenshots/android-receive.png" width="230" alt="接收"> | <img src="docs/screenshots/android-send.png" width="230" alt="发送"> | <img src="docs/screenshots/android-settings.png" width="230" alt="设置"> |

截图目录：`docs/screenshots/`（Desktop：`desktop-*.png`，Android：`android-*.png`）

---

## desktop —— Windows 版

单文件、无安装、无第三方运行时依赖，双击即用。

| 文件 | 作用 |
|---|---|
| `Core.cs` | 业务与状态机：设置持久化、设备列表、收发会话、历史记录、托盘行为 |
| `Proto.cs` | LocalSend v2 协议：`/register`、`/info`、`/send-request`、`/upload`、HTTPS 自签证书与指纹校验 |
| `Net.cs` | 网络层：UDP 组播发现、HTTP(S) 客户端与服务端、IP 选择 |
| `Ui.cs` | 界面逻辑：自绘标题栏、三页签、右对齐值/等边三角、托盘菜单、**单实例互斥与窗口置前** |
| `ui.xaml` | 界面资源字典：颜色、字号、卡片、行、开关、按钮模板 |
| `app.manifest` | 清单：PerMonitorV2 DPI、Win10/11 兼容声明 |
| `build.ps1` | 编译脚本：调用系统自带 `csc.exe`，把 xaml / ico / pfx / wav 作为资源打包进 exe |

### 编译

```powershell
# 需要 Windows 自带的 .NET Framework 4.0.30319（Win10/11 默认都有）
.\build.ps1
# 产物：LocalSend 简约版.exe
```

`build/` 放编译用的资源：`localsend.ico`（exe / 任务栏 / 托盘图标）、`logo.png`（标题栏小 logo）、
`ls.pfx`（HTTPS 自签证书）、`tray.wav`（退到后台提示音）。
图标由 `mk_desktop_icon.py` / `mk_logo.py` 用 Pillow 生成：透明底青色圆盘 + **实心白色**双向箭头
（箭头做成实心白而不是镂空，否则深色任务栏上箭头会融进底色）。

### 设计规范

- 主色 `#0B988F`（深 `#0A7F78`、浅底 `#F1FAF9`、描边 `#D5ECEA`）
- 文字 `#1A1A1A` / 正文 `#3C3C40` / 次要 `#8C8C92`
- 卡片白底、圆角 10、1px 描边 `#E3E3E6`；标题栏与内容区之间 1px 分隔线 `#E6E6EB`
- 行高 46（带说明 62），行左标题右控件，所有行尾标记右缘落在同一条竖线上（等边下三角 7.4×6.4）

---

## android —— Android 版

基于 `localsend 1.19.2 (+67)`，Flutter 3.41 / Rust 核心。**协议、传输、加密沿用原版**，
只重做了前端界面与启动图标。本目录可直接 `flutter build`。

### 编译

```powershell
# app/ 是 Flutter 工程，需要 Flutter 3.41+、JDK 17、Android SDK 36、Rust 1.97 + android target
cd app
flutter build apk --release --split-per-abi --target-platform android-arm64 `
    --obfuscate --split-debug-info=..\symbols
```

产物约 42.8 MB（仅 arm64-v8a，混淆 + 资源压缩）。

需要一份能和官方版/旧版**同机共存**的包时，在 `app/android/gradle.properties` 里加一行 `pkgSuffix=.s`（或给 Gradle 传 `-PpkgSuffix=.s`）再构建，得到的包名是 `org.localsend.localsend_app.s`、桌面名字为 `LocalSend S`；`applicationId` 与各 provider 的 authorities 会自动跟着变，装在同一台手机上不会冲突。删掉这一行就回到原包名。

> 仓库未包含签名密钥（`*.jks` / `key.properties`）。本机自行签名时在 `app/android/` 下放一份
> keystore 与 `key.properties` 即可，或用 `--debug` 直接跑。

### 改了什么

| 路径 | 说明 |
|---|---|
| `app/lib/widget/simple/simple_ui.dart` | 简约版设计系统：`SimpleColors` / `SimpleText` / `SimpleCard` / `SimpleRow` / `SimpleSwitch` / `SimpleCheck` / `SimpleValueMarker` 等 |
| `app/lib/widget/simple/simple_tab_icon.dart` | 底部三个标签栏图标（24 视口手绘线条，同一光学网格、同一笔触） |
| `app/lib/pages/tabs/*`、`app/lib/pages/home_page.dart` | 发送 / 接收 / 设置 / 历史页按桌面版版式重构 |
| `app/android/app/src/main/res/mipmap-*` | 启动图标：白底 + 青色圆盘 + 白色箭头 |

### 启动图标（白底坑）

`mk_android_icons.py` 从 `icon-new-1024.png` 生成全部密度图标：

- **自适应图标前景层直接满铺白底 + 82.5% 青色圆盘**，而不是靠 `background` 颜色资源提供白底
  —— 部分国产 ROM 的启动器会替换/去掉背景层，只剩一块纯色圆盘，看起来「没有白底」
- 同时删掉 `mipmap-anydpi-v26/ic_launcher.xml` 里的 `<monochrome>` 单色层，避免系统「主题图标」把彩色底洗成单色
- 传统方形 `ic_launcher.png`：白圆角块（圆角 18%）+ 青盘；另有圆形版与快捷设置磁贴

---

## 许可

- `android/` 源自 LocalSend（Apache-2.0），保留 `LICENSE` 与版权声明
- `desktop/` 为本仓库实现
