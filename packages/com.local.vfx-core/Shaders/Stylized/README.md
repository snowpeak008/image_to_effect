# Stylized URP 17 VFX Shader Family (`packages/com.local.vfx-core/Shaders/Stylized/`)

面向 **Unity 6 (`6000.0+` / `6000.3.24f1`) + URP 17 (`17.0+` / `17.3`)** 的 **8 个**现代多风格、100% 零序列帧、**亮白昼 / 中灰 / 暗室通吃** VFX Shader 族（涵盖日式赛璐璐、国风水墨飞白与宣纸晕染、赛博极坐标与 EMP 脉冲故障、暗黑写实黑体燃烧浓烟与哑光火山碎岩、地表深度重建贴花）。全部复用只读公共头文件 `../VFXCommon.hlsl`，严格兼容 **SRP Batcher (`UnityPerMaterial`)**，使用 `shader_feature_local` 局部变体，支持 Unity 6 `Color32` 顶点色输入，并提供默认关闭防污染的 `Custom1` (`TEXCOORD1`) 粒子流接口。

---

## 1. Shader 总览与风格定位（共 8 个）

| Shader 文件 | Inspector 菜单路径 | 核心视觉风格与用途 | 亮白昼适配策略 | 暗室适配策略 | 推荐载体 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `VFX_Stylized_CelExplosion.shader` | `VFXCore/Stylized Cel Explosion` | **日式二游 / 卡通** 3D 体积爆炸、沸腾火云、硬边烟球 | 默认 Alpha Blend + 3 阶离散色块 + 深暗外描边 `_RimOutlineColor` + 硬切溶解破洞 | 高亮白炽核 `_HighlightColor` (HDR) + 内焦灼边 `_EdgeColor` (HDR) + 影棚兜底光 | 球簇 Mesh / 粒子 Mesh 发射器 |
| `VFX_Stylized_InkSlash.shader` | `VFXCore/Stylized Ink Slash` | **国风水墨** 飞白斩击、焦墨拖尾、朱砂 / 鎏金刀脊点睛 | 默认 Alpha Blend + 极深焦墨 `_InkColor` (`#080A0E`) + 锐利硬边 `_CutoffThreshold` | 外轮廓银白/月光微边 `_InkRimGlowColor` + HDR 朱砂/鎏金刀脊点睛 `_AccentColor` | 刀光弧面 Mesh / TrailRenderer / Ribbon 粒子 |
| `VFX_Stylized_InkDiffusion.shader` *(v4 新增)* | `VFXCore/Stylized Ink Diffusion` | **国风水墨** 宣纸晕染、湿边聚墨、五色墨阶（清/淡/重/浓/焦）与柔和墨烟晕散 | 默认 Alpha Blend + 流场渗化 UV 扭曲 + 湿边聚墨 `_WetEdgeWidth` + 宣纸纤维肌理 `_PaperGrainTex` 去除塑料感 | 低密度外晕轻柔冷白雾托底 `_DarkroomMistRimColor`（无生硬铁丝描边）+ 克制朱砂/淡金核内蕴 `_AccentColor` | Billboard 墨烟粒子 / 地面贴地墨晕面片（默认关闭 `_USE_SOFT_PARTICLES` 防深度吃边） |
| `VFX_Stylized_CyberPolar.shader` | `VFXCore/Stylized Cyber Polar` | **赛博朋克 / 科幻** 极坐标冲击波、全息法阵、径向扫描线与故障色散 | 默认 Alpha Blend + 深青黑底衬 `_BackplateColor` 托底 + 清晰扫描线 | HDR 霓虹能量色 + 3 通道 RGB 色散 + 故障脉冲；可一键切 `_DstBlend=1` 纯 Additive | 冲击波圆盘 / 地面法阵 Quad / 柱体 Mesh |
| `VFX_Stylized_CyberEMP.shader` *(v4 新增)* | `VFXCore/Stylized Cyber EMP` | **硬核赛博** 高速扩张 EMP 折射球波、高压折线电弧、16fps 抽帧 RGB 故障切片 | 内置深海电蓝暗衬 `_DarkCoreTint` / `_DarkCoreOpacity` 保障强白昼天空下电弧与切条如刀锋清晰 | Fresnel 等离子电光 `_RimColor` (HDR) + 边缘六边形网格脉冲 `_HexTex` + 高频方波闪烁 + 可选 `_USE_SCREEN_REFRACT` 通透折射球波 | EMP 冲击波球体 Mesh / 高压电弧与故障切片 Billboard（支持 Alpha / Additive 切换） |
| `VFX_Stylized_VolumetricCombustion.shader` *(v4 新增)* | `VFXCore/Stylized Volumetric Combustion` | **暗黑写实** 外黑浓烟包裹内炽热火核 + 真实黑体辐射温度冷却（血红→熔岩橙→白热→浓烟吞没） | 立体受光炭黑/暖灰浓烟外层（`_SmokeLitColor` `#3A3330` → `_SmokeShadowColor` `#0D0B0B`），软边缘无卡通黑描边 | 无主光自动启用 3D 影棚兜底光 + 半球环境光防死黑，内部高 HDR 黑体火核随 `_CoolProgress` 冷却收缩并消散 | 3D 烟球簇 Mesh（可开 `_USE_VERTEX_DISP`）或 Quad Billboard（开启 `_USE_BILLBOARD_SPHERE_NORMAL` 自动映射 3D 球法线） |
| `VFX_Stylized_DarkRockLit.shader` *(v4 新增)* | `VFXCore/Stylized Dark Rock Lit` | **暗黑写实 / 通用** 轻量级 Opaque 哑光粗糙玄武岩碎石、焦黑火山碎岩 | 真实 Opaque `ZWrite On` + Lambert/Half-Lambert + `noise_fbm_cloud` 凹凸明暗调制 + 极低粗糙高光（告别发光橡皮泥） | 0 主光自动回退 3D 影棚兜底光 + 半球环境光，仅底面与缝隙允许克制暗红余烬微光 `_EmberGlowColor` 并随飞出迅速冷却 | 碎岩 / 碎石 Mesh 粒子发射器 / 刚体碎块 Mesh |
| `VFX_URP_Decal_GroundImpact.shader` | `VFXCore/URP Decal Ground Impact` | **全风格通用** 地表深度重建体积贴花（裂地焦痕 / 熔岩 / 霜冻 / 水墨地印） | 深色焦痕底色 `_CraterTint` 直接压暗起伏地面/斜坡，零 Z-Fighting | 裂缝内部 HDR 脉动自发光 `_EmissiveColor` + 冷却余烬曲线 `_CoolDownProgress` | 标准 Unity Cube（`Cull Front` + `ZTest Greater`，相机进盒不穿帮） |

---

## 2. URP 17 工程前置要求

1. **URP Asset 开关**：
   - `Depth Texture`：**必须开启**（供 `VFX_URP_Decal_GroundImpact` 重建地表局部坐标，以及透明 Shader 的软粒子 `_SOFT_PARTICLES` / `_USE_SOFT_PARTICLES`）。
   - `Opaque Texture`：仅当 `VFX_Stylized_CyberEMP` 开启 `_USE_SCREEN_REFRACT`（EMP 脉冲球波空间折射）时需要开启；关闭该变体时无需采样 `_CameraOpaqueTexture`。
   - `DBuffer Decals` Renderer Feature：**不需要开启**！`VFX_URP_Decal_GroundImpact` 采用 Depth-Reconstructed Volume Decal 方案，直接在默认 `PC_RPAsset` / `UniversalForward` 下开箱贴合任意地形、斜坡与 Mesh。
2. **SRP Batcher 兼容性**：
   - 全部 8 个 Shader 的非贴图材质属性与 `_ST` 变量均 100% 声明于 `CBUFFER_START(UnityPerMaterial) ... CBUFFER_END`，无 Built-in 管线遗留 API（无 `UNITY_MATRIX_MVP` 等废弃宏），所有 Pass 均严格标注 `Tags { "LightMode" = "UniversalForward" }`，可在 Unity 6 Shader Inspector 中获得 `SRP Batcher: compatible`。
3. **关键用法提示**：
   - **贴地水墨晕染（`VFX_Stylized_InkDiffusion`）**：默认关闭 `_USE_SOFT_PARTICLES`（`0`），防止紧贴地面的水墨散开面片被深度软粒子淡出吃掉。
   - **EMP 透明折射球波（`VFX_Stylized_CyberEMP`）**：用于 3D 冲击波球体时开启 `_USE_SCREEN_REFRACT` 与 `_GlitchUseWorldY`，球心透出扭曲折射的真实场景而非实心塑料青球；用于平面电弧/故障切片时保持 `_USE_SCREEN_REFRACT = 0`，依靠 `_DarkCoreTint` 在亮白昼下保持锐利对比。
   - **黑体体积浓烟（`VFX_Stylized_VolumetricCombustion`）**：挂在普通粒子 Quad Billboard 上时开启 `_USE_BILLBOARD_SPHERE_NORMAL`，自动将平面 UV 映射为光滑 3D 球面法线；挂在 3D 球体簇 Mesh 上时关闭该开关并可开启 `_USE_VERTEX_DISP` 增加沸腾鼓泡感。
   - **哑光玄武岩碎石（`VFX_Stylized_DarkRockLit`）**：纯 `Opaque` 着色器（`Queue=Geometry`, `ZWrite On`, `Cull Back`），切勿用于透明面片；通过 `Custom1.x` 驱动碎石飞出后的暗红余烬快速冷却熄灭。
   - **贴花投影盒摆放（`VFX_URP_Decal_GroundImpact`）**：挂载到标准 `Cube` 缩放覆盖受击地面（如 `(4, 1.5, 4)`），默认 `Cull Front` + `ZTest Greater`，相机进盒不穿帮。

---

## 3. `Custom1` (`TEXCOORD1`) 粒子流统一约定

全部 8 个 Shader 均以 `[Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams`（**默认关闭 `0`**）控制，关闭时不声明 `TEXCOORD1` 输入，彻底避免普通 `MeshRenderer` 的 UV2 / Lightmap UV 污染。

### 3.1 原有 4 个 Stylized Shader

| 通道 | `CelExplosion` | `InkSlash` | `CyberPolar` | `Decal_GroundImpact` | 关闭时默认值 |
| :---: | :--- | :--- | :--- | :--- | :---: |
| `Custom1.x` | 溶解进度叠加 (`0..1`) | 溶解进度叠加 (`0..1`) | 溶解进度叠加 (`0..1`) | 贴花淡出/溶解叠加 (`0..1`) | `0.0` |
| `Custom1.y` | 顶点膨胀振幅倍率 | 飞白拉丝 / 畸变倍率 | 故障与色散倍率 | 裂缝自发光倍率 | `1.0` |
| `Custom1.z` | 整体亮度加成 | 点睛层 HDR 亮度加成 | 整体亮度加成 | 熔岩冷却进度叠加 (`0..1`) | `0.0` |
| `Custom1.w` | 主贴图与位移 V 轴偏移 | 沿斩击轴 UV 偏移 | 极坐标径向 / U 轴偏移 | 裂缝贴图 U 轴偏移 | `0.0` |

### 3.2 v4 新增 4 个专职 Shader

| 通道 | `InkDiffusion` | `CyberEMP` | `VolumetricCombustion` | `DarkRockLit` | 关闭时默认值 |
| :---: | :--- | :--- | :--- | :--- | :---: |
| `Custom1.x` | 宣纸渗化扩张与软溶解进度 (`0..1`) | 数字溶解进度叠加 (`0..1`) | 黑体冷却与末段浓烟消散进度 (`0..1`) | 底面/缝隙余烬冷却进度 (`0..1`) | `0.0` |
| `Custom1.y` | 流场渗化扭曲倍率 | 故障切片、RGB 色散与折射倍率 | 3D 顶点湍流鼓泡振幅倍率 | 余烬微光强度倍率 | `1.0` |
| `Custom1.z` | 朱砂/淡金核内蕴快速衰减 (`0..1`) | 等离子外缘与电光 HDR 亮度加成 | 内部黑体热核强度加成 | 岩石表面焦黑压暗增量 (`0..1`) | `0.0` |
| `Custom1.w` | 流场与纸纹随机相位 UV 偏移 | 主电弧与六边形网格 UV 偏移 | 双层浓烟噪波 UV 偏移 | 岩石 FBM 表面噪波 UV 偏移 | `0.0` |
