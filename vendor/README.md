# 第三方依赖和数据

下列许可分别适用于对应的第三方文件。

| 文件 | 来源 | 许可 |
| --- | --- | --- |
| `astronomy.dll` | [Astronomy Engine](https://github.com/cosinekitty/astronomy)，NuGet 包 `CosineKitty.AstronomyEngine` 2.1.19 | [MIT，Don Cross](LICENSE.txt) |
| `HYG.bin` | [David Nash 的 HYG Stellar Database](https://github.com/astronexus/HYG-Database)，4.0 版的亮星子集 | [CC BY-SA 4.0，含数据转换说明](HYG-NOTICE.txt) |

构建时以上两个文件及授权说明都会嵌入程序。星表转换脚本见 [catalog.py](../tools/catalog.py)。

城市库改编自 [GeoNames](https://www.geonames.org/)，天气预报来自 [MET Norway](https://docs.api.met.no/doc/TermsOfService)。数据变更和 CC BY 4.0 许可见 [天气数据说明](WEATHER-NOTICE.txt)。Windows 时区映射使用 [Unicode CLDR](UNICODE-LICENSE.txt)。请求逻辑见 [DesktopWeather.cs](../src/Weather/DesktopWeather.cs)。仓库不包含个人天气配置或在线天气缓存。
