# Stylized URP 17 VFX Shader Family (`packages/com.local.vfx-core/Shaders/Stylized/`)

面向 **Unity 6 (`6000.0+` / `6000.3.24f1`) + URP 17 (`17.0+` / `17.3`)** 的 4 个现代多风格、100% 零序列帧、**亮白昼 / 中灰 / 暗室通吃** VFX Shader 族。全部复用只读公共头文件 `../VFXCommon.hlsl`，严格兼容 **SRP Batcher (`UnityPerMaterial`)**，使用 `shader_feature_local` 局部变体，并提供默认关闭防污染的 `Custom1` (`TEXCOORD1`) 粒子流接口。

---

## 1. Shader 总览与风格定位

| Shader 文件 | Inspector 菜单路径 | 核心视觉风格 | 亮白昼适配策略 | 暗室适配策略 | 推荐载体 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `VFX_Stylized_CelExplosion.shader` | `VFXCore/Stylized Cel Explosion` | 二游 / 卡通 3D 体积爆炸、沸腾火云、硬边烟球 | 默认 Alpha Blend + 3 阶离散色块 + 深暗外描边 `_RimOutlineColor` + 硬切溶解破洞 | 高亮白炽核 `_HighlightColor` (HDR) + 内焦灼边 `_EdgeColor` (HDR) 触发克制 Bloom | 球簇 Mesh / 粒子 Mesh 发射器 |
| `VFX_Stylized_InkSlash.shader` | `VFXCore/Stylized Ink Slash` | 国风水墨飞白斩击、焦墨晕染、朱砂 / 鎏金点睛 | 默认 Alpha Blend + 极深焦墨 `_InkColor` (`#080A0E`) + 锐利硬边 `_CutoffThreshold` | 外轮廓银白/月光微边 `_InkRimGlowColor` + HDR 朱砂/鎏金刀脊点睛 `_AccentColor` | 刀光弧面 Mesh / TrailRenderer / Ribbon 粒子 |
| `VFX_Stylized_CyberPolar.shader` | `VFXCore/Stylized Cyber Polar` | 赛博朋克 / 科幻极坐标冲击波、全息法阵、故障色散 | 默认 Alpha Blend + 深青黑底衬 `_BackplateColor` 托底 + 清晰扫描线 | HDR 霓虹能量色 + 3 通道 RGB 色散 + 故障脉冲；可一键切 `_DstBlend=1` 纯 Additive | 冲击波圆盘 / 地面法阵 Quad / 柱体 Mesh |
| `VFX_URP_Decal_GroundImpact.shader` | `VFXCore/URP Decal Ground Impact` | 地表深度重建体积贴花（裂地焦痕 / 熔岩 / 霜冻 / 水墨地印） | 深色焦痕底色 `_CraterTint` 直接压暗起伏地面/斜坡，零 Z-Fighting | 裂缝内部 HDR 脉动自发光 `_EmissiveColor` + 冷却余烬曲线 `_CoolDownProgress` | 标准 Unity Cube（`Cull Front` + `ZTest Greater`，相机进盒不穿帮） |

---

## 2. URP 17 工程前置要求

1. **URP Asset 开关**：
   - `Depth Texture`：**必须开启**（供 `VFX_URP_Decal_GroundImpact` 重建地表局部坐标，以及其余 3 个 Shader 的 `_SOFT_PARTICLES`）。
   - `DBuffer Decals` Renderer Feature：**不需要开启**！`VFX_URP_Decal_GroundImpact` 采用 Depth-Reconstructed Volume Decal 方案，直接在默认 `PC_RPAsset` / `UniversalForward` 下开箱贴合任意地形、斜坡与 Mesh。
2. **SRP Batcher 兼容性**：
   - 全部 4 个 Shader 的非贴图参数与 `_ST` 变量均 100% 声明于 `CBUFFER_START(UnityPerMaterial) ... CBUFFER_END`，无 Built-in 管线遗留 API，可在 Shader Inspector 中直接获得 `SRP Batcher: compatible`。
3. **贴花投影盒摆放提示（`VFX_URP_Decal_GroundImpact`）**：
   - 挂载到任意标准 `Cube`（或粒子系统发射 `Cube` Mesh），将 Cube 缩放覆盖受击地面范围（例如 `(4, 1.5, 4)`），使地面穿过 Cube 的 Y 轴中间区域即可。
   - 默认 `_Cull = 1 (Front)` 配合 `ZTest Greater`，即使相机走进投影盒内部也不会裁切穿帮；默认开启 `_USE_SLOPE_FADE` 自动衰减陡峭垂直墙面上的拉伸。

---

## 3. `Custom1` (`TEXCOORD1`) 粒子流统一约定

所有 4 个 Shader 均以 `[Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams`（默认关闭 `0`）控制，关闭时不声明 `TEXCOORD1` 输入，彻底避免普通 `MeshRenderer` 的 UV2 / Lightmap UV 污染。

| 通道 | `CelExplosion` | `InkSlash` | `CyberPolar` | `Decal_GroundImpact` | 关闭时默认值 |
| :---: | :--- | :--- | :--- | :--- | :---: |
| `Custom1.x` | 溶解进度叠加 (`0..1`) | 溶解进度叠加 (`0..1`) | 溶解进度叠加 (`0..1`) | 贴花淡出/溶解叠加 (`0..1`) | `0.0` |
| `Custom1.y` | 顶点膨胀振幅倍率 | 飞白拉丝 / 畸变倍率 | 故障与色散倍率 | 裂缝自发光倍率 | `1.0` |
| `Custom1.z` | 整体亮度加成 | 点睛层 HDR 亮度加成 | 整体亮度加成 | 熔岩冷却进度叠加 (`0..1`) | `0.0` |
| `Custom1.w` | 主贴图与位移 V 轴偏移 | 沿斩击轴 UV 偏移 | 极坐标径向 / U 轴偏移 | 裂缝贴图 U 轴偏移 | `0.0` |
