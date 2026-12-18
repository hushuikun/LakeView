# 四时闲钓 · Steam 发行准备

当前为本地候选包和商店草稿。未登记实际 AppID 或 DepotID，未连接 Steamworks、上传、送审或发布。按后台实际检查表及发行日期限制安排。

## 本地复现

在仓库根目录用 Windows x64、.NET Framework 4.8 和 PowerShell 执行。运行中的普通版本无需退出。

```powershell
.\build.ps1 -Test -Gpu
.\test-tray.ps1
.\build-steam.ps1
.\build-steam.ps1 -VerifyOnly
```

- 从源码编译到 `dist/stage`，核对 Windows ZIP 的完整条目，再提取至 `dist/steam/content`。只分发游戏主程序、三份指南和四份许可或来源说明。`dist/steam/SHA256SUMS` 放在内容目录外。校验文件名、数量、哈希、x64 GUI 入口、产品名和关键嵌入资源。出现意外文件或缺失时，先保留并检查旧目录，再使用空目录重建。
- `dist/steam/scripts/preview.vdf` 只映射上述 8 个文件。默认 ID 是不可用占位符。取得后台真实数值后，用 `.\build-steam.ps1 -AppId $appId -DepotId $depotId` 重建并再次校验。两项参数须同时提供。脚本只生成文件，`Preview=1`，无自动上线分支。SteamPipe 输出放在 `output/`，勿上传整个 `dist`。
- 排除旧版 EXE、存档、位置设置、缓存、截图、日志、构建工具、Steam 凭据及 `steam_appid.txt`。当前版本不依赖 Steam API，未接入 Steam 云、成就、创意工坊或 DRM。

## 商店素材

使用上面的 GPU 构建生成 `Checks.exe`。需要 Python 3、Pillow、Georgia 粗体和粗斜体、楷体，以及支持 libx264 的 FFmpeg。编码器可放在 PATH，或用下列命令仅安装在忽略目录。游戏不依赖这些工具。

```powershell
py -3 -m pip install --only-binary=:all: --no-deps --target dist/video-deps imageio-ffmpeg==0.6.0
.\dist\Checks.exe --store-media
py -3 tools/steam-art.py
py -3 tools/steam-trailer.py en-US zh-CN zh-TW
py -3 tools/steam-media-pack.py
```

素材输出到 `dist/steam/media`。逐个视频完整解码后，再打包为 `dist/steam/FourSeasonsFishing-Store.zip`。只用于商店编辑，包含 43 个文件。文案见[三语商店草案](steam-store.md)。

| 文件 | 用途 |
| --- | --- |
| store-header / small / main / vertical | 920×430、462×174、1232×706、748×896，各三语 |
| library-capsule / header / logo | 600×900、920×430、宽 1280 的透明标志，各三语 |
| library-hero / shortcut / app-icon | 无字背景 3840×1240、PNG 256×256、JPG 184×184，共用 |
| screenshots | 1920×1080。6 张通用风景和每种语言各 3 张界面，共 15 张。每种语言选 9 张，避免重复上传同一画面的不同译本 |
| gameplay.mp4 | 每种语言各 29 秒、1080p、30 fps、H.264、无声。英文为基础版。按实际动作速度剪接，省略等待，末尾叠加标题 |

导出使用游戏渲染器、固定时间和内存测试存档。图鉴及商店将面板客户区绘制在场景上，省略 Windows 边框和任务栏。未录制用户屏幕。截图 01–07 为场景和收鱼画面，08–09 展示界面。发布前核对游戏实机观感、库标志叠放、小图可读性、三语标题及视频处理结果。

## Steamworks 待办

- [ ] 发行人确认产品名称与权利、开发者及发行商显示名称、支持联系方式、定价和计划日期。确认合作伙伴注册、协议、税务、银行资料和应用费用状态。新发行人预留应用费等待期及至少两周公开「即将推出」页面。商店页预留至少七个工作日处理审核和修改。
- [ ] 建议按单人放置钓鱼游戏申报，明确动态桌面行为。界面支持 English、简体中文、繁體中文。确认控制器、VR、年龄分级和内容问卷。逐项核对 AI 辅助的玩家可见插画、文案和本地化来源。程序化天气、抽鱼和着色器未调用运行时生成式 AI。由发行人核实实际使用并提交。
- [ ] 复核[第三方来源](../vendor/README.md)、字体与商店美术使用权、名称冲突、各地区隐私及商用条款。Astronomy Engine 的 MIT 许可只适用于该库。星表改编数据遵循 CC BY-SA 4.0，预报和城市库标明 CC BY 4.0，另附 Unicode 许可。批量分发前复核 MET 流量和缓存策略。同步默认关闭，启用时服务方会收到 IP 和城市中心坐标。
- [ ] 建立 Windows x64 depot，确认测试包及商店包均挂载。启动文件为根目录的 `FourSeasonsFishing.exe`，默认参数留空，普通用户权限。确认后台可选的 .NET Framework 4.8 运行库，在干净系统上验证。最低配置草案为 Windows 10/11 x64、.NET Framework 4.8、键鼠、可选联网。高画质需要可用的 OpenGL 驱动，另有软件模式。CPU、显卡、内存及磁盘余量实测后再填。
- [ ] 获得正式 ID 后，在授权环境中用 SteamPipe 预览清单，与本地 8 项核对。正式上传前单独确认目标应用和权限，再从预览脚本另存上传配置，去掉预览选项。先验证私有测试分支，单独确认默认分支。商店页、构建审核及最终发布分别跟踪。
- [ ] 用干净账户验证首启、离线、双击托盘和提醒。实测 Steam 启动、再次启动、停止、更新、卸载重装以及重启 Steam 后的桌面恢复。独立版与 Steam 版共用单实例及当前 Windows 用户的 `%LOCALAPPDATA%\LakeView`，已有进程可能接收启动请求，需检查 Steam 运行状态及多账号存档预期。
- [ ] 检查旧存档迁移与损坏恢复、关闭壁纸继续钓鱼、关闭钓鱼继续显示风景、混合 DPI、真实剪贴板和 PNG 另存。补齐[路线图](roadmap.md)中的显示器、休眠和持续可见 8 小时验收。

## 给审核人员的英文说明草稿

Four Seasons Fishing is a single-player idle fishing game that runs in the Windows system tray. On first launch, close the guide and press Win+D to see the animated desktop. Double-click the tray icon to open the fishing dock. The first cast is automatic. Bites take 10 minutes to 10 hours. Use the tray's Fishing options to preview the alert and catch animation without changing progression. Open Environment settings to try different seasons and weather or to search for a city. Other waters unlock through fishing.

Turn off Live wallpaper under More settings to restore the usual desktop while fishing continues. Exit Four Seasons Fishing in the tray closes the game. If the separate CyberPlants companion is running, its plant is temporarily hidden while this wallpaper is active. Online weather is optional. No separate game account is required.

## Steamworks 官方参考

[入驻](https://partner.steamgames.com/doc/gettingstarted/onboarding) · [素材规格](https://partner.steamgames.com/doc/store/assets) · [预告片](https://partner.steamgames.com/doc/store/trailer) · [商店描述](https://partner.steamgames.com/doc/store/page/description) · [内容调查](https://partner.steamgames.com/doc/gettingstarted/contentsurvey) · [SteamPipe](https://partner.steamgames.com/doc/sdk/uploading) · [公共运行库](https://partner.steamgames.com/doc/features/common_redist) · [审核](https://partner.steamgames.com/doc/store/review_process)
