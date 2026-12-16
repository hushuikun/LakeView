# 第三方依赖和数据

下列许可分别适用于对应的第三方文件。

| 文件 | 来源 | 许可 |
| --- | --- | --- |
| `astronomy.dll` | [Astronomy Engine](https://github.com/cosinekitty/astronomy)，NuGet 包 `CosineKitty.AstronomyEngine` 2.1.19 | [MIT，Don Cross](LICENSE.txt) |
| `HYG.bin` | [David Nash 的 HYG Stellar Database](https://github.com/astronexus/HYG-Database)，4.0 版的亮星子集 | [CC BY-SA 4.0，含数据转换说明](HYG-NOTICE.txt) |

构建时以上两个文件及授权说明都会嵌入程序。星表转换脚本见 [catalog.py](../tools/catalog.py)。

城市搜索和天气来自 [Open-Meteo](https://open-meteo.com/)，请求逻辑见 [DesktopWeather.cs](../src/Weather/DesktopWeather.cs)。仓库不包含个人天气配置或在线天气缓存。
