# 开发与测试

在 Windows x64 的 PowerShell 中从仓库根目录运行。使用 .NET Framework 4.8 自带的 64 位 C# 编译器，无需安装 Visual Studio 或下载 NuGet 包。保持源码与系统编译器支持的 C# 语法兼容。

## 构建

```powershell
.\build.ps1
.\build.ps1 -Stage -Package
```

第一条命令生成 `dist/LakeView.exe`。如果该文件正在运行，第二条命令改在 `dist/stage/` 生成独立 EXE 和 ZIP，避免覆盖运行中的文件。构建时会调用 `tools/Bake.cs` 生成噪声、地形和林木贴图。加 `-Bake` 可强制重新生成。

程序将贴图、鱼种表、着色器、星表和天文库嵌入 EXE。`src/App/Bootstrap.cs` 从嵌入资源解析天文库，并根据 `CHECKS` 编译标志进入应用或回归测试。新增资源时，检查 `build.ps1` 中的资源清单与代码读取的名称是否一致。

## 验证

| 命令 | 覆盖范围 |
| --- | --- |
| `.\build.ps1 -Test` | 离线天气、日月、星表、动物、场景设置、垂钓逻辑和软件绘制 |
| `.\build.ps1 -Test -Gpu` | 在有 OpenGL 支持的桌面上验证动态渲染、浮漂、纯湖景与雷雨 |
| `.\test-tray.ps1` | 短暂显示测试窗口，检查隐藏和正常启动时的天气、场景与钓鱼面板 |
| `.\build.ps1 -Test -Live` | 额外连接天气服务，需要先在湖光中选好城市 |

手动测试桌面挂载时可以运行 `.\dist\LakeView.exe --verify`。程序将短暂挂载到桌面，约 12 秒后退出。报告 `dist/desktop-check.txt` 可能含有当地城市和显卡名称，分享前请检查内容。

## 重新生成素材

仓库已包含基础素材。仅在修改插画或制作预览时才需要 Python 3、Pillow 和 NumPy。运行下列命令会覆盖对应插画，提交前请检查差异。

```powershell
python -m pip install Pillow numpy
python tools/shore.py
.\build.ps1 -Test -Gpu
python tools/fish-art.py
```

`shore.py` 同时绘制带钓具和不带钓具的岸边。`fish-art.py` 读取 `assets/fish.txt`，并使用显卡测试生成的 `dist/day.png` 制作横幅。鱼种编号对应图集位置与存档索引，新增鱼种时要保留已有编号。

在显卡回归测试完成后，使用以下命令生成动态预览。所有帧和预览都位于 `dist/`。

```powershell
.\dist\Checks.exe --reel
python tools/preview.py
.\dist\Checks.exe --storm-reel
python tools/storm-preview.py
```

星表转换只需要 Python 标准库。按 [HYG 数据说明](../vendor/HYG-NOTICE.txt) 取得原始 4.0 压缩表后，运行 `python tools/catalog.py dist/hygdata_v40.csv.gz`。工具会重写 `vendor/HYG.bin`。

## 提交前

- 常规改动运行离线回归。改动着色器或交互窗口时，加跑相应的显卡或托盘测试。
- 确认 `git status --short` 中没有个人配置、存档、日志、原始数据集和构建产物。
- 检查 `git diff --check`，变更第三方数据时同步更新来源、版本和许可说明。
