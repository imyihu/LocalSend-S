**中文** ｜ [English](README.en.md)

# LocalSend S

基于 [LocalSend](https://github.com/localsend/localsend) 衍生的兼容原版的美化界面 + 优化操作，感谢原作者！

## 和原版不一样的地方

协议、传输、加密全部沿用原版，能和官方客户端互传；下面这些是这一版额外做的：

- **发送入口只剩一个按钮**：原版安卓要分「文件 / 媒体 / 剪贴板 / 文本 / 文件夹 / 应用」六个入口，现在只有一个「发送」，一次可多选任意类型，文件类型自动识别
- **拖到设备卡片就发**：文件直接拖到附近设备的卡片上松手即传输，不用先选文件再点发送，也没有二次确认框
- **点卡片就发还是先确认，自己选**：发送页「附近设备」那一行有个小开关（默认开着）。开着时待发送里已经有文件，点下方设备卡片就直接发出，不用再点上面的「发送」；关掉后点卡片只算选中设备，还要再点一次「发送」才发，怕手滑误发就关上
- **文字也能直接发**：两端发送框底部都有「粘贴剪贴板并发送」，Windows 框里右键同样能粘贴；从别的程序里选中的文字可以直接拖进框里（入待发送）或拖到设备卡上（立即发送），对方收到的是一份 txt
- **剪贴板里的截图也能发**：截完图直接点「粘贴剪贴板并发送」，两端都会把截图存成 png 放进待发送；剪贴板里是复制的文件时同样照发（读取顺序：截图 → 文件 → 文本）
- **托盘「选择文件并发送」**：Windows 托盘右键第一项就能选文件，已点选设备的话选完立刻发出
- **托盘「粘贴剪切板并发送」**：托盘右键也能直接把剪贴板里的截图 / 文件 / 文本拉进待发送，不用先打开窗口
- **长按桌面图标就能发**：安卓桌面长按 App 图标会出现「发送文件」和「发送剪贴板内容」两个快捷动作——前者直接弹出系统文件选择器，选完即进待发送；后者不用打开 App，把剪贴板里的截图 / 文件 / 文字直接送进发送队列
- **收到的文本自动进剪贴板**：别人发来文本时，除了照常存成 txt，内容还会同时写进本机剪贴板，收到就能直接 Ctrl+V 粘贴；两端的设置里都能关掉这项
- **一套简约视觉**：白底卡片、细线描边、值右对齐、底部标签栏、自绘标题栏，深色模式同样收敛
- **白底圆形启动图标**：底色画进自适应图标前景层，避免部分 ROM 把白底洗掉、只剩一块圆盘
- **右键「发送到」直接发**：设置里默认打开，会在资源管理器右键的「发送到」菜单里加一项「LocalSend S」；选中文件或文件夹右键 → 发送到 → 就能直接进待发送。程序已经在托盘里运行时也照样收得到，会把窗口叫出来并切到发送页
- **开机自启动 / 静默启动**：设置里两个开关，默认都不开。开启机自启动后随 Windows 一起进托盘（写注册表 `Run` 项，关掉即删除）；开静默启动后启动时窗口从头就不显示（屏幕上不会闪一下），只在托盘留一个图标，双击托盘图标或再次双击 exe 才把窗口叫出来
- **窗口置顶**：标题栏右上角有个图钉，点一下窗口就总在最前，图钉变青色，再点取消
- **退到后台完全静默**：关闭窗口或最小化到托盘时不弹 Windows 通知气泡、不响提示音，只在托盘留个图标继续接收文件
- **自动检查更新，一键换新版（电脑端）**：启动几秒后问一次 GitHub 的最新发行版，有新版就弹窗把这次更新了什么直接列出来；点「确认更新」自动下载便携包、自动解压覆盖到当前程序目录，按钮变成「重启更新」，点一下程序自己退出、换掉主程序、重新拉起新版本——不用手动解压、也不用手动替换文件，`data\` 里的设置和历史不动。另有「下次提醒」「不再提醒」两个选项
- **安卓端同样可选**：弹窗列出更新内容，「立即更新」下载安装包并调起系统安装器，「下次提醒」这次先不动，「不再提醒」只忽略当前这个版本号
- **更新检查可以关**：电脑端「窗口与其它」、安卓端「其它」区块里都有「自动检查更新」开关，默认开；重新打开会把「不再提醒」一起清掉
- **一套界面，五个平台**：Windows、安卓、iOS、macOS、Linux 用的是同一套设计——一个「发送」入口、拖放即发、粘贴剪贴板并发送、收到文本自动进剪贴板、点卡片直接发开关，哪一端都一样
- **真便携（Windows）**：设置、别名、传输记录都写在程序目录里，整个文件夹拷走就完成迁移

## 拖动到卡片自动发送，免去二次确认

在「发送」页把文件或文件夹直接拖到附近设备的卡片上，松手即开始传输——不用先选文件、再点发送按钮，也不用再弹二次确认框。拖到哪张卡就发给哪台设备，卡片会给出高亮反馈，下方同时出现进度条。

<img src="docs/screenshots/drag-to-send.gif" width="620" alt="拖动到卡片自动发送">

## 一个「发送」按钮，不再按文件类型分入口

以前安卓分「文件 / 媒体 / 剪贴板 / 文本 / 文件夹 / 应用」六个入口，Windows 分「选择文件 / 选择文件夹 / 发送文本」三个按钮，选之前还得先想清楚自己发的是什么。现在两端都收敛成一个「发送」按钮：

- 点「发送」→ 直接调系统文件选择器，一次可以多选任意类型的文件
- 文件类型由程序按扩展名 / MIME 自动判定（图片、视频、音频、文本、普通文件），不用手动指定
- Windows 的拖放框文案是「把要发送的文件或文本拖到这里或选择」，拖进框里松手也能直接入队；手机上没法拖，所以安卓只写「选择文件」
- 文字有三条路子：框底部「粘贴剪贴板并发送」按钮、框内右键「粘贴剪贴板并发送」、把选中的文字拖进框里（入待发送）或拖到设备卡上（立即发送）
- 剪贴板里是截图或复制的文件时，「粘贴剪贴板并发送」两端都照发：读取顺序是 截图 → 文件 → 文本，截图自动存成 png 进待发送，桌面端剪贴板为空时按钮与菜单项自动置灰
- Windows 端托盘图标右键还多两条：**「选择文件并发送」**（选完文件会拉起窗口，已点选设备就直接开始传输，否则先放进待发送）和 **「粘贴剪切板并发送」**（剪贴板是截图 / 文件 / 文本都能直接入队）

## 下载（免编译）

到 [Releases](https://github.com/imyihu/localsend-simple/releases/latest) 取现成安装包：

| 平台 | 文件 | 说明 |
|---|---|---|
| Windows | `localsend-simple-windows-portable.zip` | 便携压缩包，解压后双击 `LocalSend S.exe` 即用 |
| Android | `localsend-s-arm64.apk` | 仅 arm64-v8a，常规包，白底青盘启动图标 |
| Android（共存版） | `localsend-s-arm64-coexist.apk` | 包名带 `.s` 后缀：`org.localsend.localsend_app.s`，桌面名字显示 **LocalSend S**。**包名不同，可与原版/旧版同时装在同一台手机上**（其余界面、功能、协议完全一致） |
| iOS | `localsend-s-ios-unsigned.ipa` | **未签名**，需自备证书签名（Sideloadly / AltStore / Xcode）；Bundle ID `org.localsend.localsendAppS`，可与原版同装 |
| macOS（Apple Silicon） | `localsend-s-macos-arm64.zip` | **未签名**（ad-hoc），拖进「应用程序」，首次打开到「隐私与安全性」点「仍要打开」 |
| macOS（Intel） | `localsend-s-macos-x64.zip` | 同上，Intel 芯片用这份 |
| Linux x64 | `localsend-s-linux-x64.tar.xz` | 解压即用，运行 `bundle/localsend_app`（xz 比 gz 小约 1/3） |

全部包都在最新发行版里，随版本一起更新；1.0.7 起电脑端与安卓端都带自动检查更新，装一次以后升级不用再手动下载。

> iOS / macOS 未签名是账号限制：没有 Apple 开发者账号就没法做正式签名。iOS 用自己的 Apple ID 或证书签一次即可安装；macOS 首次打开需在系统设置里放行一次。两端首次启动都会请求「本地网络」权限，必须允许，否则发现不了设备。

## 截图

**Windows 版**（自绘标题栏、左侧四页签、值右对齐）

| 发送 | 接收 | 设置 |
|---|---|---|
| <img src="docs/screenshots/desktop-send.png" width="280" alt="发送"> | <img src="docs/screenshots/desktop-receive.png" width="280" alt="接收"> | <img src="docs/screenshots/desktop-settings.png" width="280" alt="设置"> |

**Android 版**（白底卡片、等线三角标记、底部标签栏）

| 接收 | 发送 | 设置 |
|---|---|---|
| <img src="docs/screenshots/android-receive.png" width="230" alt="接收"> | <img src="docs/screenshots/android-send.png" width="230" alt="发送"> | <img src="docs/screenshots/android-settings.png" width="230" alt="设置"> |

**iOS 版**（与安卓同一套界面代码，仅系统状态栏差异）

| 接收 |
|---|
| <img src="docs/screenshots/ios-receive.png" width="230" alt="接收"> |

**macOS 版**（左侧栏 + 右侧内容，深色/浅色同一套）

| 接收 |
|---|
| <img src="docs/screenshots/macos-receive.png" width="560" alt="接收"> |

**Linux 版**（与 macOS 同一份代码）

| 接收 |
|---|
| <img src="docs/screenshots/linux-receive.png" width="560" alt="接收"> |

截图目录：`docs/screenshots/`（Desktop：`desktop-*.png`，Android：`android-*.png`，iOS / macOS / Linux：`ios-*.png` / `macos-*.png` / `linux-*.png`）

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
# 产物：LocalSend S.exe
```

`build/` 放编译用的资源：`localsend.ico`（exe / 任务栏 / 托盘图标）、`logo.png`（标题栏小 logo）、
`ls.pfx`（HTTPS 自签证书）。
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

产物约 19.8 MB（仅 arm64-v8a，混淆 + 原生库压缩存放）。

需要一份能和官方版/旧版**同机共存**的包时，在 `app/android/gradle.properties` 里加一行 `pkgSuffix=.s`（或给 Gradle 传 `-PpkgSuffix=.s`）再构建，得到的包名是 `org.localsend.localsend_app.s`、桌面名字为 `LocalSend S`；`applicationId` 与各 provider 的 authorities 会自动跟着变，装在同一台手机上不会冲突。删掉这一行就回到原包名。

> 仓库未包含签名密钥（`*.jks` / `key.properties`）。本机自行签名时在 `app/android/` 下放一份
> keystore 与 `key.properties` 即可，或用 `--debug` 直接跑。

### 改了什么

| 路径 | 说明 |
|---|---|
| `app/lib/widget/simple/simple_ui.dart` | LocalSend S 的设计系统：`SimpleColors` / `SimpleText` / `SimpleCard` / `SimpleRow` / `SimpleSwitch` / `SimpleCheck` / `SimpleValueMarker` 等 |
| `app/lib/widget/simple/simple_tab_icon.dart` | 底部三个标签栏图标（24 视口手绘线条，同一光学网格、同一笔触） |
| `app/lib/pages/tabs/*`、`app/lib/pages/home_page.dart` | 发送 / 接收 / 设置 / 历史页按桌面版版式重构；发送页空态收敛为「发送」+「粘贴剪贴板并发送」两个按钮 |
| `app/android/app/src/main/res/mipmap-*` | 启动图标：白底 + 青色圆盘 + 白色箭头 |
| `app/android/app/src/main/kotlin/.../MainActivity.kt`、`app/android/app/build.gradle` | 长按桌面图标的两个快捷方式：`shortcuts.xml` 在构建时按 `applicationId` 生成，「发送文件」直接拉起系统文件选择器，「发送剪贴板内容」把剪贴板内容送进发送队列；冷启动与后台再次进入都能响应 |

### 启动图标（白底坑）

`mk_android_icons.py` 从 `icon-new-1024.png` 生成全部密度图标：

- **自适应图标前景层直接满铺白底 + 82.5% 青色圆盘**，而不是靠 `background` 颜色资源提供白底
  —— 部分国产 ROM 的启动器会替换/去掉背景层，只剩一块纯色圆盘，看起来「没有白底」
- 同时删掉 `mipmap-anydpi-v26/ic_launcher.xml` 里的 `<monochrome>` 单色层，避免系统「主题图标」把彩色底洗成单色
- 传统方形 `ic_launcher.png`：白圆角块（圆角 18%）+ 青盘；另有圆形版与快捷设置磁贴

---

## iOS / macOS / Linux 三端

三端和安卓共用同一份 `app/` 工程（`app/ios`、`app/macos`、`app/linux`），界面与业务代码完全一样，只是外壳不同：

- **命名与标识**：Bundle ID 统一 `org.localsend.localsendAppS`（可与原版并存），显示名 `LocalSend S`，Linux 侧栏标题与窗口标题同名
- **图标**：iOS 满画布白底 + 78% 青盘（系统自己裁圆角）；macOS 白底圆角块 + 青盘；Linux 透明底青盘 —— 由 `gen_apple_icons.py` 生成
- **构建**：Windows 本机编不了 iOS / macOS，三端走 GitHub Actions 云构建，流水线 `.github/workflows/build_apple_linux_release.yml`（`ios` / `macos_arm` / `macos_intel` / `linux` 四个 job，可分别开关，另带模拟器 / 虚拟屏截图）

```bash
# 手动触发（在仓库根目录，需 gh 已登录）
gh workflow run build_apple_linux_release.yml \
  -f take_screenshots=true -f build_ios=true -f build_macos=true -f build_linux=true
```

- **无签名处理**：macOS 工程已改成 `CODE_SIGN_STYLE = Manual` + `CODE_SIGN_IDENTITY = "-"`、关闭 hardened runtime，CI 里再对 `Pods.xcodeproj` 打一遍同样的补丁，所以不需要开发者账号也能出包；iOS 用 `flutter build ios --release --no-codesign` 出未签名 ipa
- **截图**：iOS 走模拟器 `xcrun simctl`，macOS 走 `screencapture`（启动后点掉「本地网络」授权弹窗、把窗口拉到 980×720 再截），Linux 走 Xvfb + `import`/`xwd`

---

- **1.0.7** —— 自动检查更新：启动后看一眼 GitHub，有新版就弹窗列出更新内容；电脑端点「确认更新」自动下载、解压覆盖，再点「重启更新」自动换版重启；安卓端可选立即更新 / 下次提醒 / 不再提醒；两端设置里都能关掉自动检查。同时补上 **iOS / macOS / Linux 三端**产物（iOS 未签名 ipa、macOS arm64/x64、Linux tar.xz）
- **1.0.6** —— 发送页加「点卡片直接发」开关：点设备卡片是直接发送，还是先选中、再点「发送」确认，由你自己定；同时简化软件名称：项目、程序、窗口标题、「发送到」菜单统一叫 **LocalSend S**，设置页底部显示 `LocalSend S 1.0.6`，设备名默认按本机型号命名（如 `MSI MS-7B93`），端口默认 53317
- **1.0.5** —— 资源管理器右键「发送到」能传文件了；静默启动不再闪一下窗口
- **1.0.4** —— 设置里新增开机自启动、静默启动；标题栏加窗口置顶；退到后台完全静默（不弹通知、不响提示）
- **1.0.3** —— 修复 Windows 任务栏/托盘图标黑块；安卓长按图标直达文件选择器
- **1.0.2** —— Windows 任务栏右键加「粘贴剪贴板并发送」；安卓长按图标发送剪贴板内容
- **1.0.1** —— 发送页六类入口合成一个「发送」按钮，拖入即自动识别类型；任务栏右键「选择文件并发送」
- **1.0.0** —— 首个版本

## 许可

- `android/` 源自 LocalSend（Apache-2.0），保留 `LICENSE` 与版权声明
- `desktop/` 为本仓库实现
