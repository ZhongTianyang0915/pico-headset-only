# PICO Headset Only

Keep working inside PICO Space Pro while your Windows laptop screen is off. Use it at a shared desk, in a library or on a train when you want to keep your desktop out of sight or avoid powering an unused laptop panel.

[〔↓ Download the Windows ZIP〕](https://github.com/ZhongTianyang0915/pico-headset-only/releases/latest/download/PICO-Headset-Only-Windows-x64.zip) · [〔→ 简体中文〕](#简体中文)

**One laptop, one USB headset, one virtual display.** Windows moves the desktop to the PICO display and disables output to the built-in panel. Keep typing and moving the mouse in the headset. The tool does not draw a black overlay, change your lock policy or turn off external monitors.

> **Before using private content** — Try it with a harmless window first. The laptop can light up during setup, recovery, a cable disconnect or an app failure. Lock Windows with **Win + L** before removing the headset or disconnecting it. Actual battery savings have not been measured.

## First run

1. Use **Windows 11 x64**, a laptop, PICO Space Pro and a USB data cable. Start desktop streaming in PICO Connect. Disconnect external monitors. Leave the laptop lid open.
2. In the headset, **add one extended virtual display** at **2560 × 1440**. Keep the original desktop open. Confirm that you can use both screens. Mirroring alone is insufficient.
3. Extract the entire release ZIP to a permanent folder. Run **Check.cmd** for a read-only readiness check. If you downloaded the source instead, run **Build.cmd** first. This uses the Windows .NET Framework 4.x C# compiler.
4. Run **Test-30s.cmd**. A brief blank interval and window rearrangement are possible. Confirm that the laptop panel stays dark while the desktop responds to mouse and keyboard input inside the headset. The trial requests restoration after 30 seconds in headset-only mode.
5. Run **Toggle.cmd** for ongoing use. Run it again to restore. Optionally run **Install-Shortcuts.cmd** once for Start menu shortcuts and **Ctrl + Alt + F7**. Keep the extracted folder in place.

### Controls

| Action | How |
| --- | --- |
| Enter or leave headset-only mode | **PICO Headset Only** in Start, **Ctrl + Alt + F7** after shortcut setup, or **Toggle.cmd**. All invoke the same toggle. |
| Emergency restore | Hold **Ctrl + Alt + F9** for one second while running. You can also run **Restore.cmd**. |
| Change language or resolution | Open **Settings.cmd** or **PICO Headset Only - Settings**. Save your choices. |
| Restore automatically | The tool checks for USB removal, display changes and stale stream activity. Recovery may take a few seconds. If the headset is unusable, unplug it. If the laptop stays dark, use **Win + P** to select **PC screen only**. |

The switch needs the laptop panel and exactly one recognized PICO extension at 1440p or 4K. It leaves unsupported starting layouts alone. PICO Connect may discard the extension after restoring the laptop. If so, add it again before the next switch. Windows may reposition app windows.

### Language

Settings offers **Windows**, **English**, **简体中文**, and **繁體中文** (Traditional Chinese). **Windows** follows your Windows display language and uses English when the language is unsupported. Choose another language to preview the settings dialog, then select Save to use it for future prompts. To rename existing Start menu shortcuts, run **Install-Shortcuts.cmd** again from the same folder. **Remove-Shortcuts.cmd** recognizes all three languages and the original English names.

### Choose a target

| Preference | Behavior |
| --- | --- |
| Keep current (default) | Aim for the resolution the virtual display had before you toggled. |
| 1440p | Use 2560 × 1440 for a lighter workload. |
| 4K | Request 3840 × 2160 after the stream resumes. Start at 1440p for the most tested route. |

The setting applies to **headset-only mode**. PICO Connect still decides how a new screen starts. If Windows rejects the 4K request, the extension may stay at 1440p. If you already have a 4K extension, the tool first tries to lower it with the panel still active. This path needs more testing.

## Why switch in stages?

On the development laptop, switching straight from two displays to the 4K extension alone led to three failed restarts of the stream. Direct 1440p switching also failed intermittently. This version first makes PICO primary while both screens are active, waits for streaming, then disables the internal panel. A 4K request follows after at least 3.5 seconds if two render markers follow a new stream start, or if three distinct markers span at least two seconds of continuous rendering. With live video but insufficient evidence it waits 12 seconds. Stale stream activity can trigger restoration after a reconnection grace period.

In an earlier 30-second trial, the app requested 4K **4.0 seconds after the panel went off**. The complete transition took about 14 seconds, including the primary display change. Hardware testing used Windows 11, Intel Arc B390, PICO Connect 20.6.7 and Space Pro over USB. Windows and PICO logs confirmed 4K streaming and timed restoration. **Dual 4K, physical unplug recovery and long-duration stability of this build remain unverified.**

### Before the laptop screen goes dark

Keep the virtual display visible in the headset. After making PICO primary, the tool waits at least five seconds and checks for repeated live 2560 × 1440 desktop video reports, even when the target is 4K. It also checks for recent rendering and validates the display layout again. If PICO is already primary, the checks begin after one second.

If the tool cannot confirm virtual display video within about 15 seconds, it leaves the laptop screen on and attempts to restore the previous layout. Reconnect the virtual display in PICO Connect, verify the picture moves, then try again. If the laptop panel itself runs at 2560 × 1440, choose a different resolution on that panel first. The tool cannot safely distinguish two matching video sizes. Missing or incompatible PICO logs can also block a switch.

This check reduces premature switches. It cannot restart a missing stream or verify what is visible inside your headset. The updated check was tested with synthetic events and offline replays.

### When the desktop is still

After a real frame establishes the stream, a still desktop may produce no new render markers. The monitor now checks for recent clock replies and repeated, current desktop statistics from the same display at the active resolution. When both continue, the laptop panel stays off. A clock reply alone only covers a short gap. Statistics cannot trigger the initial switch or the 4K upgrade.

USB loss, explicit stream termination and a loss of activity still lead to recovery. The 30-second **Test-30s.cmd** trial still ends on schedule. These signals cannot prove that the headset is displaying the right pixels. If the image freezes while both indicators keep updating, hold **Ctrl + Alt + F9** for a second to restore the laptop screen.

## Troubleshooting and removal

- If Check fails, confirm USB data mode and extended display mode. This build recognizes the PICO virtual monitor ID `BTD0001`, USB vendor `2D40` and product IDs `00C1`, `00C5`, `00CE`. Other headsets, Wi-Fi-only streaming and extra displays are outside the tested setup.
- The tool checks system-wide `%PROGRAMDATA%\PICO Connect\logs\ps_server\ps_service.log` first and supports the older `%LOCALAPPDATA%` location. It uses timestamps in complete streaming events and keeps a single source for the entire switch. A recent stop in the shared log blocks fallback to an old session. It checks local desktop statistics in `%APPDATA%\PICO Connect TMP\logs\pico_connect_sdk.log` or the equivalent PICO Connect folder. The utility does not transmit these logs. A PICO update, missing logs or delayed log writes may prevent switching or cause early restoration.
- If F7 is taken, use **Toggle.cmd**. The optional shortcut script checks common shortcut locations and skips the hotkey on a detected conflict. The two shortcut launchers use Windows PowerShell with process-only execution policy bypass. They do not change the system policy.
- The app and its recovery helper exit on restore. No administrator rights, network service or ADB login are required by this utility. The executable is unsigned. To build and test locally, run **Build.cmd** and **Run-Tests.cmd**. The offline tests never change the display layout.
- To uninstall, restore the laptop, run **Remove-Shortcuts.cmd**, then delete the extracted folder. Settings and a local diagnostic log live in `%LOCALAPPDATA%\PicoHeadsetOnly`. Delete that folder only if you want to discard them.

Independent utility. No affiliation with PICO or Microsoft.

---

## 简体中文

**戴上 PICO Space Pro 继续使用电脑，让笔记本内屏真正停止显示。** 在图书馆、共享工位或列车上，你可以减少旁人看到桌面内容的机会，也可以关掉用不到的内屏，减少屏幕耗电。整机续航改善尚未测量。

[〔↓ 下载 Windows 版 ZIP〕](https://github.com/ZhongTianyang0915/pico-headset-only/releases/latest/download/PICO-Headset-Only-Windows-x64.zip) · [〔→ English〕](#pico-headset-only)

工具把 Windows 桌面移到 PICO 虚拟屏幕上并停用笔记本内屏输出。你可以在头显里继续移动鼠标、输入中文。无需黑色遮罩，不修改系统锁屏策略，也不控制其他外接显示器的电源。

> **隐私提醒**　先用不含敏感内容的窗口测试。切换、拔线、串流中断或程序异常时，笔记本可能重新亮屏。摘下头显或拔线前，请先按 **Win + L** 锁定电脑。

### 第一次使用

1. 准备 Windows 11 x64 笔记本、PICO Space Pro 和 USB 数据线。在 PICO 互联中开启桌面串流。断开其他外接显示器，保持笔记本开盖。
2. 在头显里保留原桌面，**新增一块 2560 × 1440 扩展屏**。确认两块屏幕都能操作。只镜像笔记本屏幕无法切换。
3. 把发布版 ZIP 完整解压到固定文件夹，双击 **Check.cmd** 做只读检查。如果下载的是源代码，先运行 **Build.cmd**，使用 Windows 自带的 .NET Framework 4.x C# 编译器构建。
4. 双击 **Test-30s.cmd**。切换时可能短暂黑屏，窗口也可能重新排列。确认笔记本保持熄屏，头显里能正常操作键盘和鼠标。进入仅头显模式 30 秒后，工具会尝试恢复原来的显示配置。
5. 日常使用双击 **Toggle.cmd**，再次双击即可恢复。也可运行一次 **Install-Shortcuts.cmd** 添加开始菜单快捷方式和 **Ctrl + Alt + F7**。之后请勿移走解压文件夹。

### 操作方式

| 操作 | 方法 |
| --- | --- |
| 开启或退出 | 开始菜单里的 **PICO 仅头显显示**、安装快捷方式后的 **Ctrl + Alt + F7** 和 **Toggle.cmd** 效果相同。 |
| 紧急恢复 | 运行期间按住 **Ctrl + Alt + F9** 一秒，或运行 **Restore.cmd**。 |
| 更改语言或分辨率 | 打开 **Settings.cmd** 或 **PICO 仅头显显示 - 设置**，选择选项后保存。 |
| 自动恢复 | 工具会检测 USB 拔出、显示配置变化和串流停止。恢复可能需要几秒。如果头显失去画面，可拔掉数据线。若内屏仍未亮起，用 **Win + P** 选择“仅电脑屏幕”。 |

只支持笔记本内屏加一块可识别的 1440p 或 4K 虚拟扩展屏。遇到不支持的初始配置，工具会取消切换。恢复后 PICO 互联有时会移除扩展屏，下次使用前需要重新添加。

### 语言

设置里可以选择 **Windows**、**English**、**简体中文** 或 **繁體中文**。默认的 **Windows** 跟随 Windows 显示语言，不支持时使用英文。选中语言即可预览，点“保存”后后续提示会使用该语言。如需更新开始菜单里的快捷方式名称，请在原安装文件夹重新运行 **Install-Shortcuts.cmd**。**Remove-Shortcuts.cmd** 可以识别三种语言和旧版英文名称。

### 目标分辨率

| 选项 | 效果 |
| --- | --- |
| 沿用原分辨率（默认） | 尝试恢复切换前虚拟屏幕的分辨率。 |
| 1440p | 使用 2560 × 1440，降低渲染负担。 |
| 4K | 串流恢复后请求 3840 × 2160。建议先在头显添加 1440p 扩展屏，再让工具自动升至 4K。 |

选项仅影响进入仅头显模式后的分辨率，不修改 PICO 互联新建屏幕的默认值。若 Windows 拒绝 4K 请求，画面可能保持在 1440p。若初始扩展屏已是 4K，工具会尝试在关内屏前先降至 1440p，这条路径还需进一步验证。

### 测试范围和工作原理

开发机上，直接从双屏切到仅保留 4K 虚拟屏时，三次未能及时重建串流。直接切到 1440p 也曾失败。新版先在两块屏幕都亮着时将 PICO 设为主屏，等待串流恢复后再关内屏。升至 4K 前至少等待 3.5 秒，检测到新串流启动后的两次画面更新，或至少两秒内持续出现三次画面更新，即可发出请求。画面仍有更新但不满足快速切换条件时，等待约 12 秒。重连宽限期后长时间没有画面更新，工具会尝试恢复内屏。

此前在 Windows 11、Intel Arc B390、PICO 互联 20.6.7 和 Space Pro USB 连接环境下进行的 30 秒测试中，关内屏后约 **4 秒**发出 4K 请求。算上切换主屏，从启动到 4K 生效共约 14 秒。Windows 和 PICO 日志确认 4K 串流成功，计时结束后内屏恢复。**尚未验证双 4K、此版本的实际拔线恢复与长时间稳定性。**

#### 内屏关闭前的检查

请让虚拟屏在头显中保持可见。将 PICO 设为主屏后，工具会等待至少 5 秒。即使目标为 4K，也会先确认连续收到 2560 × 1440 虚拟屏的有效视频统计，同时核对近期渲染记录和显示布局。如果 PICO 已经是主屏，1 秒后开始检查。

约 15 秒内无法确认时，工具会保留内屏，尝试还原原来的布局。请在 PICO 互联中重新连接虚拟屏，确认画面能更新后再试。内屏本身如果也是 2560 × 1440，请先把内屏改为其他分辨率，以免无法区分两路视频。PICO 日志缺失或格式不兼容也可能阻止切换。

此项保护用于减少过早关屏，不能重启已经停止的串流，也无法验证头显里实际看到的画面。新版检查已通过模拟事件和离线回放测试。

### 画面静止时

确认串流已经产生画面后，如果桌面静止，可能长时间没有新的画面更新记录。工具会检查近期的时钟响应，以及同一显示器、同一分辨率的桌面串流统计是否持续更新。两项条件都满足时，笔记本内屏会保持关闭。仅有时钟响应只能短暂延长等待。统计数据不能单独触发首次切换或升至 4K。

USB 断开、明确停止串流或活动信号失效时仍会恢复内屏。**Test-30s.cmd** 仍会在 30 秒后自动结束。程序无法直接验证头显最终显示的画面。如果画面卡死但两类信号仍在更新，请按住 **Ctrl + Alt + F9** 一秒，手动恢复内屏。

### 排查和卸载

- 请确认使用 USB 数据连接与扩展模式。当前识别虚拟屏幕型号 `BTD0001`，USB 厂商 ID 为 `2D40`，产品 ID 为 `00C1`、`00C5` 或 `00CE`。其他头显、纯无线串流及额外显示器不在测试范围内。
- 工具优先检查 `%PROGRAMDATA%\PICO Connect\logs\ps_server\ps_service.log`，同时兼容旧版 `%LOCALAPPDATA%` 目录。根据完整事件的时间判断是否正在串流，本次切换和后续监测使用同一份服务日志。若共享日志显示刚刚停止串流，工具不会借用旧会话的画面记录。工具还会检查 `%APPDATA%\PICO Connect TMP\logs\pico_connect_sdk.log` 或 PICO Connect 同名目录中的桌面串流统计，不上传这些日志。PICO 互联升级、日志缺失或延迟写入都可能导致无法切换或提前恢复。
- F7 被占用时请用 **Toggle.cmd**。快捷方式脚本检查常用位置，发现冲突时会跳过快捷键。安装和移除脚本仅为当前 Windows PowerShell 进程临时指定执行策略，不更改系统策略。
- 恢复后程序和辅助进程都会退出。工具无需管理员权限、网络服务或 ADB 登录。程序未签名，可运行 **Build.cmd** 和 **Run-Tests.cmd** 在本地编译和测试。离线测试不会更改显示配置。
- 卸载时先恢复内屏，运行 **Remove-Shortcuts.cmd**，再删除解压文件夹。偏好和诊断日志保存在 `%LOCALAPPDATA%\PicoHeadsetOnly`，如需清除可自行删除该文件夹。

本项目由个人独立开发，与 PICO 和 Microsoft 无隶属关系。
