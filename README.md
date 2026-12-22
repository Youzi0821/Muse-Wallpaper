# Muse 壁纸伴侣（Muse-Wallpaper）

为 Windows **Muse 桌面端**（`Facebook.Muse`，WinUI 3 + WebView2）打造的轻量级 **Wallpaper Engine 动态壁纸伴侣**。

不修改 Muse 安装包、不需要开启调试端口，通过 Windows 底层合成将 Wallpaper Engine 动态壁纸铺满在 Muse 窗口下方，并附带一个**无托盘、静默驻留、可拖动和缩放的 Q 版人物挂件入口**。

<p align="center">
  <img src="assets/chibi.png" width="160" alt="Muse Wallpaper Chibi Mascot" />
</p>

> An independent Windows desktop wallpaper companion for the Muse desktop app (`Facebook.Muse`) powered by Wallpaper Engine. Preserves the unmodified MSIX app with a GPU-accelerated video stage (live blur/brightness/contrast/saturation, framing, darken scrim, and 0.25x–2.00x playback speed), a draggable, resizable chibi launcher with idle gestures, interactive head pats and customizable timed speech bubbles, tray-less silent residency, and optional in-memory text protection with automatic hide-on-scroll.

---

## ✨ 功能特性

- **零侵入保留原版 Muse**：不修改 `WindowsApps` 签名包，不依赖 CDP / WebView2 调试开关（Muse 官方已禁止 `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS` 等覆写项）。
- **直连 Wallpaper Engine 壁纸库**：自动读取 Steam 创意工坊 `431960`、本地制作（`myprojects`）及内置项目（`defaultprojects`）中的视频、动态场景（Scene）和网页（Web）壁纸，支持按名称或工坊 ID 搜索。
- **自动全屏铺满（无黑边）**：自动检测工坊网页壁纸的 `general.properties.fill` 布尔属性，通过 Wallpaper Engine CLI `RAW~({"fill":true})~END` 开启 `cover` 铺满，不改动工坊原文件。
- **GPU 实时画面调节与播放速度**（设置面板顶部切换 **「画面调节」**，所有滑块实时生效、双击标签单独复位、分组或一键重置，自动保存至 `options.ini`）：
  - **画面滤镜**（内建 HLSL `ps_2_0` GPU 着色器 + 高斯模糊）：壁纸模糊（`0–30 px`，带边缘防黑边补偿）、亮度（`30%–200%`）、对比度（`30%–200%`）、饱和度（`0%–200%`）；
  - **构图与适配**：适配模式（`覆盖 / 填充 / 居中 / 拉伸`）、水平翻转开关、水平/垂直位置（`0%–100%`）、缩放（`50%–200%`）；
  - **底色、遮罩与倍速**：壁纸透明度（`0%–100%`）、暗化遮罩（`0%–100%`）、播放速度（`0.25x–2.00x`，含 `0.5x / 0.75x / 1.0x / 1.25x / 1.5x / 2.0x` 快捷档位）；
  - 视频壁纸由内置 GPU 舞台原生硬件解码（支持 H.264 / HEVC 等，窗口隐藏自动暂停释放 GPU，解码异常自动回退 Wallpaper Engine）；动态场景与网页壁纸由 Wallpaper Engine 渲染，同时实时支持壁纸强度、壁纸透明度与暗化遮罩。
- **可拖动、缩放的 Q 版人物挂件**：在 Muse 窗口内显示透明底 Q 版形象（隶属于 Muse 主窗口，不会被 WebView2/WinUI 合成层遮挡）：
  - **轻点**（移动 `< 5px`）：打开壁纸设置面板；
  - **按住拖动**（移动 `≥ 5px`）：在 Muse 窗口内自由摆放并自动记住相对右下角位置（保存于 `%USERPROFILE%\.muse-wallpaper\dock_pos.txt`）；
  - **在人物上滚动滚轮**，向上放大、向下缩小，每格改变 8 个逻辑像素。人物高度为 48–192，保持原图比例。
  - **右键单击人物**可选预设大小，选「132 px（默认）」恢复原大小。
  - **动态预览**  鼠标在视频壁纸卡片上停留约 0.3 秒即可静音循环预览，移开、切换页签或隐藏窗口即停止。点击卡片选中后可用顶部大图右下角的放大按钮查看完整视频，按 Esc 返回。动态场景、网页和无法解码的视频使用封面图。预览不会更改当前壁纸。
  - **自动语录**  启动后小人首次空闲约 5 秒时会说一句，随后默认每 5 分钟显示一次，每次约 5 秒。气泡可穿透点击，拖动、缩放或隐藏 Muse 时收起。右键「换一句语录」可随时查看，取消勾选「自动语录」可停止定时显示。右键「语录设置…」可选 1、5、15 分钟，或自定 10 秒至 24 小时的间隔。可以逐行编辑语录（每句最多 48 字），恢复内置语录后点「保存」生效。每轮随机打乱，配置只保存在本机 `%USERPROFILE%\.muse-wallpaper\quotes.txt`，无需联网或读取聊天内容。
  - **摸摸头**  把鼠标移到头顶，无需按键，人物会轻轻低头、闭眼脸红，飘出爱心。左右来回摸会再次触发，停着不动不会循环。摸头与待机动画开关相互独立。
  - **待机动画**默认开启。人物会呼吸、眨眼，每隔约 5–8 秒随机挥手、抖耳朵、摆尾巴、晃脚或歪头眨单眼。每轮五个动作各出现一次。鼠标悬停、拖动、打开右键菜单或隐藏 Muse 时，动作会暂停。右键可关闭待机动画，开关状态与位置、大小一起保存。
- **无系统托盘图标 + 开机静默驻留**：支持 `--silent` 参数后台等待，不占用系统托盘；打开 Muse 即自动挂载挂件并恢复上次壁纸设置；点击设置面板右上角的电源按钮可**退出伴侣**。
- **液态玻璃** 在「画面调节」顶部开关并实时预览磨砂模糊、边缘折射、高光强度和主题染色。仅对内置 GPU 视频壁纸生效，壁纸强度较低时效果较淡。通过本机内存中的窗口画面识别搜索框、顶部按钮、选中项、输入框和设置卡片的边界，只处理下方的视频。聊天消息气泡不参与玻璃渲染，打开设置时保留主界面的玻璃效果和侧栏光条。切换设置选项时会短时加快刷新。用滚轮滚动设置内容时，窗口主体保留玻璃，内部卡片暂时隐藏玻璃，停滚约 150 毫秒后重新定位。滚动、遮挡、非标准布局或界面颜色变化可能导致短暂延迟或漏识别。双击参数名称可单独复位，设置自动保存于 `%USERPROFILE%\.muse-wallpaper\glass.txt`。
- **主题配色** 在控制页顶部打开「主题配色」，从八套主题中选择一套。控制面板、侧栏光条和输入框流光同步换色，旧版配色不同时沿用侧栏颜色。点击即生效，自动保存在 `%USERPROFILE%\.muse-wallpaper\glow-colors.txt`。「恢复默认主题」切回落日霞光，不修改壁纸设置。
- **对话选中动效** 左侧选中行有渐变光条和圆角高亮，切换时高亮滑动并扫光。右键人物可独立开关，关闭系统动画后只保留静态高亮。与输入框流光共用本机内存中的窗口画面，通过行边缘和底色定位，不读取对话内容。
- **输入框流光** 默认开启。右键 Q 版人物，点击「输入框流光」可关闭或重新开启。插件通过 `PrintWindow` 在本机内存中获取 Muse 窗口画面，按底部圆角和颜色差异定位输入框，不识别文字、不保存画面、不上传。流光层允许点击穿透，未识别到输入框时隐藏。关闭系统动画时显示静态渐变边框。
- **可选「文字保护」与滚动避让**：通过 `PrintWindow` 在本机内存中逐像素补偿文字与图标（平滑距离渐变 Alpha，侧栏与主背景自然透出壁纸，文字保持 100% 原始亮度）；监听滚轮与大面积帧跳变，**滚动时自动隐藏避让消除重影**，停稳约 `130ms` 后恢复清晰。
- **资源自动释放**：最小化或隐藏 Muse 立即隐藏壁纸并还原窗口透明度；持续隐藏约 5 秒后自动关闭播放器窗口，还原后自动重建并跟随。

---

## 📦 环境要求

- Windows 10 / 11（64 位）
- 已安装并运行 **Wallpaper Engine**（Steam 版）
- 已安装 **Muse 桌面端**（`Facebook.Muse`）
- .NET Framework 4.x（Windows 10/11 默认自带，源码编译使用系统内置 `csc.exe`，**零第三方依赖**）

---

## 🚀 快速安装（推荐：Release 预编译包）

**从旧版升级**　先单击人物，在设置面板选择「退出伴侣」。将新版 ZIP 中的文件解压到原安装目录，替换同名文件，然后双击 `MuseWallpaper.exe`。无需卸载，原来的位置和壁纸设置会保留。

1. 从 [Releases](https://github.com/Youzi0821/Muse-Wallpaper/releases/latest) 下载 [Muse-Wallpaper-v1.4.1-win-x64.zip](https://github.com/Youzi0821/Muse-Wallpaper/releases/download/v1.4.1/Muse-Wallpaper-v1.4.1-win-x64.zip)，完整解压到固定目录。
2. 在解压目录打开 PowerShell，运行：
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
   ```
   脚本会自动：
   - 创建桌面快捷方式 `Muse 壁纸伴侣.lnk`；
   - 配置当前用户开机静默自启（`HKCU\Software\Microsoft\Windows\CurrentVersion\Run\MuseWallpaper`，带 `--silent` 参数）；
   - 立即在后台静默启动（无窗口、无托盘）。
   > 如不想启用开机自启，可加参数 `-NoAutoStart`。
3. 打开 Muse，点击右下角（可拖动）的 **Q 版人物挂件**，选择壁纸、调整强度、按需勾选 **「文字保护」**，点击 **「应用到 Muse」** 即可。

---

## 🛠️ 从源码构建与测试

仓库不依赖任何 NuGet 包或第三方 SDK，直接用 Windows 自带 `.NET Framework 4.0+` 编译器构建：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

`build.ps1` 会：
1. 生成应用图标 `MuseWall.ico`（若不存在）；
2. 编译内嵌 `Panel.xaml`、`Quotes.xaml` 与 `assets\chibi.png` 的单文件 `MuseWallpaper.exe`；
3. 自动运行模拟窗口与像素保护测试（结果输出至 `checks.txt` 与 `panel-test.png`）。

> 若 `MuseWallpaper.exe` 正在运行，重新编译前请先在设置面板点击 **「退出伴侣」**。

---

## 🔒 隐私与安全说明

- **「文字保护」默认关闭**：仅在你手动勾选并应用后启用；`PrintWindow` 画面处理**完全在本机内存中完成**，不写磁盘、不截图落盘、不访问剪贴板、不联网、不做 OCR。
- **网页壁纸提示**：选择 `Web` 类型壁纸时，首次手动应用会弹出信任确认提示（由 Wallpaper Engine 渲染）。
- **无网络监听**：本程序不开放任何本地 HTTP / WebSocket 调试端口，不安装系统服务，不修改系统壁纸或 Muse 客户端文件。
- **本地配置位置**：
  - 启用状态、强度与文字保护选项：`%USERPROFILE%\.muse-wallpaper\enabled.txt`
  - 挂件位置、高度与动画开关：`%USERPROFILE%\.muse-wallpaper\dock_pos.txt`
  - 画面滤镜、构图、暗化与播放速度参数：`%USERPROFILE%\.muse-wallpaper\options.ini`
  - 上次选择缓存：`%LOCALAPPDATA%\MuseWallpaper\choice.txt`（及 `options.ini`）

---

## 🧹 停用与卸载

- **临时停用壁纸**：点击 Q 版挂件 → **「恢复默认」**（停止播放并还原 Muse 原始外观）。
- **彻底退出后台**：点击 Q 版挂件 → 设置面板右上角的电源按钮 **「退出伴侣」**。
- **一键卸载**（清理后台进程、开机自启、桌面快捷方式与本地配置）：
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1
  ```
  完成后直接删除程序目录即可。

---

## 📁 目录结构

| 文件 | 说明 |
| :--- | :--- |
| `Main.cs` | 程序入口、单实例互斥锁、`--silent` 静默模式与自动化/像素测试 |
| `Panel.xaml` / `Panel.cs` | WPF 壁纸库与「画面调节」双页签设置面板、搜索筛选、实时调参与退出控制 |
| `WallOptions.cs` | 滤镜、构图、暗化与播放速度参数模型、边界校验与 `options.ini` 持久化 |
| `VideoStage.cs` | 内置 GPU 视频播放舞台、HLSL `ps_2_0` 色彩滤镜着色器、高斯模糊与构图变换 |
| `DesktopExtension.cs` | 隶属于 Muse 主窗口的 Q 版挂件，支持拖动、缩放和保存偏好 |
| `Quotes.cs` / `Quotes.xaml` / `QuoteBubble.cs` | 语录设置、定时抽取与鼠标穿透气泡 |
| `Mascot.cs` / `Pose.cs` / `HeadPat.cs` | Q 版人物的表情、呼吸和随机动作 |
| `Library.cs` | Steam 库、创意工坊 `431960` 与 Wallpaper Engine 项目元数据扫描 |
| `WindowLink.cs` | `Muse.Root` 主窗口识别、播放器启动、Z 序对齐与 `fill` 自动铺满 |
| `Underlay.cs` | `WS_EX_LAYERED` 透明底板管理、主背景色识别与状态无损还原 |
| `Ink.cs` | 平滑逐像素 Alpha 文字保护层、滚轮/帧跳变自动避让消除重影 |
| `assets/chibi.png` | 内嵌的 Q 版透明人物挂件素材 |
| `icon.ps1` / `build.ps1` | 图标生成与一键编译测试脚本 |
| `install.ps1` / `uninstall.ps1` | 一键安装（快捷方式 + 静默自启）与卸载脚本 |

---

## 📄 开源协议与说明

- 本项目以 [MIT License](LICENSE) 开源。
- 仅调用 Wallpaper Engine 官方公开命令行接口（[CLI 文档](https://help.wallpaperengine.io/en/functionality/cli.html)）；与 Meta / Muse 或 Wallpaper Engine 官方无隶属关系。
- 欢迎替换 `assets/chibi.png` 自定义你喜欢的透明底挂件形象（重新运行 `.\build.ps1` 即可内嵌打包）。
