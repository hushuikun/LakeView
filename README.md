# 湖光 · LakeView

[English guide](docs/weather.en.md) · [繁體中文使用指南](docs/weather.zh-Hant.md)

一款 Windows 动态风景壁纸，可在远山湖泊、长桥江面、林间河湾和灯塔海岸之间切换。选好城市并开启预报同步后，风景就会随当地天气和日照变化。晴夜能看到星空和流星，雷雨时能看到远山后的闪电。想在湖边等鱼，可以打开「钓鱼模式」。

![湖、江、河、海四种水域的晴天效果](docs/waters.jpg)

## 快速开始

在 Windows x64 上安装好 .NET Framework 4.8 后，在 PowerShell 中运行以下命令。编译器和构建依赖均由系统或仓库提供，构建过程可离线完成。

```powershell
git clone https://github.com/hushuikun/LakeView.git
cd LakeView
.\build.ps1
.\dist\LakeView.exe
```

按 **Win + D** 查看桌面。右键托盘图标，在「语言」中选择跟随系统、简体中文、繁體中文或 English，切换后立即生效。右键任务栏通知区域的湖光图标，选择「天气与位置…」搜索城市。用「自由设置…」选择水域，单独调整时间、天气或季节。选择「退出湖光」恢复原桌面。

- **多屏显示**　每台显示器都显示所选水域的完整画面。默认使用 OpenGL，无法初始化时回退到软件绘制。
- **湖畔垂钓**　开启后自动抛竿，咬钩后 10 分钟内点击倒计时或托盘图标提竿。30 种常规鱼、3 种稀有隐藏鱼和 1 种神话隐藏鱼共用一本图鉴。提竿后可观看或跳过全屏收鱼动画。关闭钓鱼模式会收起钓具和相关菜单。
- **本地存档**　天气位置、场景和垂钓进度保存在 `%LOCALAPPDATA%\LakeView`。搜索和附近城市匹配在本机完成。开启天气同步后，MET Norway 会收到 IP 和城市中心坐标。

[使用指南](docs/usage.md) · [开发与测试](docs/development.md) · [开发路线](docs/roadmap.md) · [第三方依赖和数据](vendor/README.md)

| 晴夜星空 | 鱼类图鉴（测试存档） |
| --- | --- |
| ![夜晚的湖面](docs/night.jpg) | ![鱼类图鉴与未发现的剪影](docs/fish-guide.png) |

## 代码结构

| 路径 | 内容 |
| --- | --- |
| `src/App/` | 启动、桌面挂载、托盘、场景设置 |
| `src/Rendering/` | OpenGL 着色器、软件绘制、日月星空、动态效果 |
| `src/Weather/` | 城市搜索、天气同步和位置设置 |
| `src/Fishing/` | 咬钩计时、鱼种权重、图鉴、商店和存档 |
| `assets/` | 图标、岸边插画、鱼类图集和鱼种表 |
| `tests/` | 离线回归、图像检查和窗口交互测试 |
| `tools/` | 地形、星表、插画和预览生成工具 |
| `vendor/` | 天文计算库、星表子集和相应许可 |

运行 `.\build.ps1 -Package` 可生成带使用指南和第三方声明的 `dist/LakeView-Windows.zip`。
