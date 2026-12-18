# 开发与测试

在 Windows x64 的 PowerShell 中从仓库根目录运行。使用 .NET Framework 4.8 自带的 64 位 C# 编译器，无需安装 Visual Studio 或下载 NuGet 包。保持源码与系统编译器支持的 C# 语法兼容。

## 构建

```powershell
.\build.ps1
.\build.ps1 -Stage -Package
```

第一条命令生成 `dist/FourSeasonsFishing.exe`。如果该文件正在运行，第二条命令改在 `dist/stage/` 生成独立 EXE 和 ZIP，避免覆盖运行中的文件。构建时会调用 `tools/Bake.cs` 生成噪声、地形和林木贴图。加 `-Bake` 可强制重新生成。

程序将贴图、鱼种表、着色器、星表和天文库嵌入 EXE。`src/App/Bootstrap.cs` 从嵌入资源解析天文库，并根据 `CHECKS` 编译标志进入应用或回归测试。新增资源时，检查 `build.ps1` 中的资源清单与代码读取的名称是否一致。

## 验证

| 命令 | 覆盖范围 |
| --- | --- |
| `.\build.ps1 -Test` | 离线天气、日月、星表、动物、场景设置、垂钓逻辑和软件绘制 |
| `.\build.ps1 -Test -Gpu` | 在有 OpenGL 支持的桌面上验证动态渲染、鱼跃、十分钟拉扯、纯湖景与雷雨 |
| `.\test-tray.ps1` | 默认离屏运行，检查三语面板、缩放、长文本和键盘购买，不显示窗口或激活桌面 |
| `.\test-tray.ps1 -Interactive` | 会显示窗口、抢占焦点并测试置顶卡片。仅在方便进行前台验收时运行，检查隐藏和正常启动时的天气、场景与钓鱼面板，以及提醒卡片、模拟定位授权和重试 |
| `.\build.ps1 -Test -Live` | 使用独立的长沙城市中心测试档，优先使用有效缓存。首次使用前由负责人阅读、理解并接受 [MET 服务条款](https://docs.api.met.no/doc/TermsOfService) |

手动测试桌面挂载时可以运行 `.\dist\FourSeasonsFishing.exe --verify`。程序将短暂挂载到桌面，约 12 秒后退出。第 3 至 9 秒按实际窗口遮挡自动暂停，其余时段强制绘制。对比第 4 秒和第 8 秒各屏的累计帧数，持续被遮挡的屏幕应停止增长，Terminal 后的帧数应持续增长。第 9 秒后检查恢复。此测试使用内存开关，不改写自动暂停偏好。报告 `desktop-check.txt` 默认保存在程序目录，目录只读时写入 `%LOCALAPPDATA%\LakeView`。报告列出桌面结构、各屏帧数和挂载结果，可能含有当地城市和显卡名称，分享前请检查内容。

运行 `.\dist\FourSeasonsFishing.exe --verify-power` 可在双屏实测电池策略。此模式使用独立的高画质和 24 FPS 上限，禁用遮挡暂停，第 3 至 9 秒模拟电池供电。比较第 4 秒与第 8 秒的绘制帧数。Terminal 屏应保持高画质，其他屏应切换到节能画质和 8 FPS 上限，第 9 秒后恢复。测试不改动系统电源设置、钓鱼进度和 `%LOCALAPPDATA%\LakeView\render.json`。

## 商店与进度模拟

编译测试程序后运行 `.\dist\Checks.exe --balance`。先执行原有的 180 局水域进度测试，再按三组假设各运行 90 局。每局使用独立内存存档，钓到 100 尾并卖完后结算，按顺序购买永久装备。下表为固定种子的中位数，均未购买浮漂外观。

| 错过咬钩 | 每批售出 | 有付费饵时尝试换饵 | 买齐装备所需尾数 | 模拟小时 | 饵费 | 余额 |
| --- | --- | --- | --- | --- | --- | --- |
| 0% | 1 | 仅免费饵 | 13 | 18.0 | 0 | 6,901 |
| 30% | 4 | 15% | 16 | 30.3 | 355 | 7,097 |
| 68% | 6 | 30% | 18 | 85.9 | 745 | 6,685 |

换饵率和售鱼批次是模拟参数。使用付费饵的两组在退回面团时会尝试重新选饵，鱼饵不足就按包购买。错过咬钩按 10 分钟后逃鱼处理，未模拟整夜离线。复查时保留原有装备价格，新增外观合计 5,100 湖币，全部自愿购买。

## 桌面恢复和常驻测试

`.\build.ps1 -Test -Recovery` 会临时挂载测试壁纸，工作时请使用不带 `-Recovery` 的离屏测试。只有增加 `-Interactive` 才会打开菜单、激活窗口和播放全屏收鱼动画。恢复测试在独立进程中运行，只向测试窗口发送锁屏、解锁、电源、显示与任务栏事件。测试会暂时改变测试画布的尺寸，模拟宿主不可用、显示器移除和恢复，重复重建 12 次。交互模式另用独立的分层子窗口模拟新版桌面，验证图标、四时闲钓和系统背景的前后顺序、隐藏后恢复和实际绘制。模拟测试仍需配合对应 Windows 版本的实机验证。第 2、6、12 轮回收托管垃圾后记录 GDI、USER、句柄和私有内存。此测试不操作系统电源、真实显示模式或 Explorer 进程。

使用 `Get-Process FourSeasonsFishing` 找到正式进程的 ID，运行 `.\tools\Watch-LakeView.ps1 -ProcessId 1234 -Minutes 480`（将 1234 换成该 ID）。脚本每 30 秒将私有内存、工作集、句柄、GDI、USER、累计 CPU 时间、占整机的区间 CPU 使用率和响应状态写入 `dist/stability-*.csv`。建议在相同的画质和双屏布局下比较预热后的多次采样，单次峰值不能确认泄漏。

加 `-Gpu` 会按进程采集 GPU 性能计数器。每次取相邻两次采样之间最忙引擎的使用率，跨显卡合计专用和共享显存（MiB）。第一行没有区间使用率。计数器不可用时保留空值，常规采样继续。进程退出后采样停止，换版本后应重新指定进程 ID 分开比较。

恢复测试还覆盖双屏交替出现 Terminal、显卡模式下平静水面与动态场景保持相同刷新间隔、软件模式下动物只对所在屏幕提速而雨雪和咬钩全屏提速，以及全部屏幕断开期间先解锁再唤醒。若要复测软件路径，可在独立 PowerShell 进程中设置 `$env:LAKEVIEW_SOFTWARE='1'` 后运行 `.\dist\Checks.exe --recovery`。

### 夜间稳定性检查

正式进程的采样脚本会同时生成 `.summary.json`，记录起止时间、峰值、无响应、锁屏和采样中断。全程锁屏时报告会标为 `Review`，请与独立渲染日志一起判断。GPU 优先读取 Windows 进程性能计数器，失败时尝试 CIM。

编译测试程序后运行 `.\dist\Checks.exe --soak-seconds 28800`，可独立进行 8 小时离屏 OpenGL 测试。使用隐藏窗口和 1280 × 720 的帧缓冲，接电时目标 8 帧/秒，电池时 2 帧/秒。每 5 分钟切换水域、天气、画质与收鱼鱼种，每 30 秒读取画面摘要及资源占用。超过 10 秒的间隔会标记为中断，连续三次采样画面完全相同会报错。只使用内存测试数据，无需真实位置或联网。系统休眠期间无法连续测试。

## 第四阶段体验回归

编译测试程序后运行 `.\dist\Checks.exe --balance`，在北纬 12、30、55 度各模拟 60 局。每局固定城市，使用免费面团、不买装备、不触发许愿，按模拟时间与天气选鱼，每次及时提竿并立即卖鱼。河中累计满 12 尾后，如江仍未开放就先回湖。江中满 12 尾后轮换三个淡水钓点。记录解锁尾数、累计买得起整套装备时的尾数和开海时长，不能代表玩家的实际在线时间。

## 重新生成素材

仓库已包含基础素材。仅在修改插画或制作预览时才需要 Python 3、Pillow 和 NumPy。运行下列命令会覆盖对应插画，提交前请检查差异。

```powershell
python -m pip install Pillow numpy
python tools/icons.py
python tools/shore.py
python tools/shore.py --sea
python tools/shore.py --seats
python tools/shore.py --rig 0
python tools/shore.py --rig 1
python tools/shore.py --rig 2
python tools/shore.py --rig 3
python tools/tackle.py
python tools/waters.py
.\build.ps1 -Test -Gpu
python tools/fish-art.py
```

鱼类插画可单独用 `python tools/fish-art.py --plates-only` 生成，不需先制作晴天横幅。

`shore.py` 同时生成不带装备的岸边，`--sea` 生成海岸，`--seats` 先按 WaterScene 顺序生成四款默认座钓箱，再生成三款商店钓箱。`--rig` 后的 0 至 3 分别生成默认款和三组独立装备。每张图的上半部为海竿、线轮和支架，下半部为手竿、支架和线组盘。生成四张图后再运行 `tackle.py` 生成三语商店共用的图集和饵碟。每格 160 像素。蚯蚓占图集第 25 格（从 0 起算），库存和饵碟使用索引 6。桌面渲染将四款淡水漂、海漂和探头绘入 128 × 256 贴图。运行 `dist\Checks.exe --rig-preview` 可导出四个水域的抛竿帧和装备组合。`waters.py` 生成江、河、海的远景。每幅图为 2048 × 1152 像素，末行红色通道记录各列水线相对第 611 行的偏移，供 OpenGL 和软件渲染计算倒影。

`fish-art.py` 读取 `assets/fish.txt`，并使用显卡测试生成的 `dist/day.png` 制作横幅。鱼种编号对应图集位置与存档索引，新增鱼种时要保留已有编号。末两列分别是允许的水域（逗号分隔的 WaterScene 名称）和稀有度（Common、Rare、Mythic）。每个水域只允许一个神话鱼种。补充三语名称、插画和存档迁移后，用离线回归验证每张地图的可达鱼种及海淡水隔离。

`icons.py` 生成正常和咬钩状态的多尺寸图标及 `dist/tray-preview.png`。托盘测试不读取设备位置，使用内存钓鱼存档。运行 `dist/TrayTests.exe alert en-US` 或 `dist/TrayTests.exe permission zh-TW` 可检查不同语言的卡片和授权窗口。

显卡测试将鱼跃和咬钩九分钟后的拉扯片段分别输出到 `jump-frames`（25 帧/秒）和 `run-frames`（20 帧/秒）。测试完成后，使用以下命令生成动态预览。所有帧和预览都位于 `dist/`。

```powershell
.\dist\Checks.exe --reel
python tools/preview.py
.\dist\Checks.exe --storm-reel
python tools/storm-preview.py
```

星表转换只需要 Python 标准库。按 [HYG 数据说明](../vendor/HYG-NOTICE.txt) 取得原始 4.0 压缩表后，运行 `python tools/catalog.py dist/hygdata_v40.csv.gz`。工具会重写 `vendor/HYG.bin`。

## 界面语言

`assets/ui.tsv` 随应用与测试程序一起嵌入。每行四列，使用制表符分隔键名、简中、繁中和英文。组内项目用 `|` 分隔，保留鱼种、天气、季节和商店物品的编号顺序。换行和末尾空格分别写作 `\n` 和 `\s`。使用 `Ui.S` 获取文案、`Ui.F` 填入参数、`Ui.Group` 读取列表。应在显示时读取，避免把翻译缓存为固定的界面文字。

语言偏好与城市、钓鱼存档分开。旧鱼获的地名和时间保持原样，显示时转换可识别的环境描述。新增语言相关交互时，检查 `Wallpaper.AddLanguages` 刷新已打开面板的流程。运行 `.\test-tray.ps1 -Interactive` 验证切换时保留城市选择、同步勾选、预览、鱼获和提竿期限。截图见 `dist/scene-en-US.png`、`dist/fishing-zh-TW-1.png` 等。语言测试使用隔离数据。

## 城市与天气

构建引用系统 Windows Runtime 元数据 `Windows.Devices.winmd`、`Windows.Foundation.winmd`。在 Windows x64 上运行 64 位 PowerShell。运行定位需用户主动点击并获得系统授权。离线回归不会请求设备位置。

重建城市库时，在 Windows 上将以下文件放在 `dist/city-source/`，运行 `python tools/cities.py` 后检查地名、ID、时区和语言测试。构建和运行无需下载原始数据。

- [GeoNames dump](https://download.geonames.org/export/dump/) 中的 `cities5000.zip`、`countryInfo.txt`、`admin1CodesASCII.txt`
- [CLDR windowsZones.xml](https://raw.githubusercontent.com/unicode-org/cldr/main/common/supplemental/windowsZones.xml)，更新时同步核对 [Unicode 许可](../vendor/UNICODE-LICENSE.txt)

联网测试和实际运行均须遵循 MET 缓存要求，避免同一位置重复请求。客户端本地限流不能保证所有设备的总速率。大规模发行前评估峰值流量，接近每秒 20 次前先与提供方协商或调整分发方式。不要在公开报告中附带玩家的位置、缓存文件或个人配置。

## 提交前

- 常规改动运行离线回归。改动着色器或交互窗口时，加跑相应的显卡或托盘测试。
- 确认 `git status --short` 中没有个人配置、存档、日志、原始数据集和构建产物。
- 检查 `git diff --check`，变更第三方数据时同步更新来源、版本和许可说明。
