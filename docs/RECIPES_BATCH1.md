# 首批 4 套 Unity 6 无序列帧特效配方蓝图（`RECIPES_BATCH1`）

> **用途**：供下一阶段在 `vfx-lab-u6/` 中一键组装 Prefab、材质与多时刻截图验收的施工蓝图。  
> **合规确认**：100% 仅使用本仓自有程序化贴图（`_asset_inbox/proc-textures/`）、AI 单张贴图（`_asset_inbox/ai-textures/`）与 Brackeys 真 CC0 单张贴图（`_asset_inbox/brackeys/`），**零序列帧（Flipbook）**，**零 EULA 素材依赖**。  
> **精确性保证**：文中所有 Shader 菜单名与属性名均与 `packages/com.local.vfx-core/Shaders/*.shader` 源码逐字一致；所有 3D Mesh 均对应 `Assets/VFXCore/GeneratedMeshes/VFX_<Type>.asset`；所有贴图磁盘路径均已实测校验 100% 存在。

---

## 总览与统一施工约定

| # | Prefab 名称 | 定位与标杆题 | 覆盖核心 Shader | 覆盖标准 3D Mesh | 主元素 LUT（支持一键换色） | 推荐 `u6_cli` 机位 / 采样时刻 |
| :-: | :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | **`FX_U6_Fireball`** | 火球投射物（核心标杆） | `Uber Flow Dissolve`、`Ribbon Trail`、`Distortion Heat Haze` | `FlameDome`、`TaperedCone` | `lut_fire.png` | `camPos=(2.4, 1.5, -3.4)` 侧斜角看球核+彗尾，`t=0.2, 0.6, 1.2s` |
| 2 | **`FX_U6_IceSpikeBurst`** | 冰刺爆发（硬边模型+寒霜溶解） | `Mesh Fresnel Shield`、`Uber Flow Dissolve` | `IceSpikeCrystal`、`ShockwaveRing` | `lut_ice.png` | `camPos=(0, 1.8, -4.4)` 俯角含地面，`t=0.2, 0.6, 1.2s` |
| 3 | **`FX_U6_ArcSlash`** | 弧形刀光斩击（刀光拖尾+空间畸变） | `Ribbon Trail`、`Uber Flow Dissolve`、`Distortion Heat Haze` | `ArcSlash` | `lut_lightning.png` / 可切 `lut_fire.png` | `camPos=(0, 2.3, -3.4)` 俯角看完整弧面，`t=0.08, 0.20, 0.45s`（循环态兼容 `0.2, 0.6, 1.2s`） |
| 4 | **`FX_U6_EnergyShield`** | 能量护盾罩（持续模型+贴地交界高亮） | `Mesh Fresnel Shield`、`Ribbon Trail`、`Uber Flow Dissolve` | `HemisphereShield`、`TwistedRibbon`、`ShockwaveRing` | `lut_holy.png` / 可切 `lut_ice.png` | `camPos=(0, 1.7, -4.5)` 含地面看贴地亮边，`t=0.2, 0.6, 1.2s` |

### 组装前 4 条关键工程约定
1. **贴图导入规范**：将以下 `_asset_inbox/...` 路径拷入 `vfx-lab-u6/Assets/VFXLab/Textures/` 时，严格按 `docs/VFX_PIPELINE_U6.md` 第 2.2 节配置（溶解遮罩与灰阶噪声 **`sRGB = false`**；`distort_rg_turbulence.png` 以 `Default, sRGB = false, Compression = None/HQ` 导入配 `_IsNormalMap = 0`；256×4 LUT 设 `sRGB = true, Clamp, No Mipmap, Compression = None`）。
2. **`Custom1` 粒子流配置**：凡标明 `_UseCustomStreams = 1` 的粒子层，均在 `ParticleSystem -> Renderer -> Custom Vertex Streams` 中按序添加：`Position` → `Normal`（3D Mesh 粒子必选）→ `Color` → `UV` → `Custom1.xyzw`；注意关闭 `Custom1` 中未驱动的 `y` 通道不能留 `0`，须设为 Constant `1.0`（否则畸变/流纹乘数归零！）。
3. **闭环柱/锥体搭配 `VFX_Ribbon_Trail`**：`TaperedCone` 与 `CylinderBeam` 的 `U` 轴是 360° 闭环，开启 `_SwapUVAxis = 1` 后 `orientedUV.y` 为圆周方向，必须设 **`_EdgeFade = 0`** 避免出现纵向暗缝。
4. **`ShockwaveRing` 极坐标 UV 与 `mask_shockwave_ring.png` 的分工**：`ShockwaveRing` Mesh 采用极坐标展开（`U` 环周、`V` 径向），适配无缝噪声图；`mask_shockwave_ring.png` 为平面 `[0,1]` 径向环图，适配 Horizontal Billboard Quad 粒子。配方 2 与配方 4 均采用「3D 极坐标环壳 + 平面光环脉冲」双层协作以获最佳立体感。

---

## 配方 1：`FX_U6_Fireball`（火球投射物 — 核心标杆题）

- **形态与节奏**：持续循环型飞行火球（默认朝 `+Z` 前进，彗尾拖向 `-Z`），总长度约 `2.8 m`、球核直径约 `1.0 m`。视觉遵循 **「炽白高亮内核 → 焦灼撕裂外焰 → 拉丝流焰彗尾 → 飞散火星/黑烟对比 → 空间热浪折射 + 暖橙动态点光」** 六层结构。

### 层级拆分总表（6 层）

| 层级节点 | 承载组件 & Mesh | Shader（混合模式） | 职责定位 |
| :--- | :--- | :--- | :--- |
| `01_Core_FlameShell` | `MeshFilter/MeshRenderer` (`VFX_FlameDome.asset`) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | 炽热火球球核，高速翻涌的炽白-亮黄核心 |
| `02_Outer_FlameMantle` | `MeshFilter/MeshRenderer` (`VFX_FlameDome.asset`) | `VFXCore/Uber Flow Dissolve` (`5/10` Alpha Blend) | 外层反相/高速滚动溶解焰罩，提供深红暗部与焦灼裂边 |
| `03_Comet_TailFlame` | `MeshFilter/MeshRenderer` (`VFX_TaperedCone.asset`) | `VFXCore/Ribbon Trail` (`5/1` Additive) | 彗尾高速流焰，沿尾部梯度递进溶解拉丝 |
| `04a_Particles_TongueLicks` | `ParticleSystem` (Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | 围绕球核剥离飞散的手绘焰舌，打破 3D 球体规整轮廓 |
| `04b_Particles_Embers` | `ParticleSystem` (Stretched Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | 高能飞溅火星，拉长速度感与 HDR Bloom 闪点 |
| `04c_Particles_SmokeTrail` | `ParticleSystem` (Billboard) | `VFXCore/Uber Flow Dissolve` (`5/10` Alpha Blend) | 尾部翻涌暗灰热烟，建立明暗反差与立体烟尘 |
| `05_HeatHaze_Distortion` | `ParticleSystem` (Billboard) | `VFXCore/Distortion Heat Haze` (`Transparent+50`) | 球核外围及尾流空间热浪折射 |
| `06_Light_FireCore` | `Light` (Point, No Shadows) | — | 局部暖橙点光，照亮周边地面与场景 |

### 逐层精确参数与贴图绑定

#### Layer 1：`01_Core_FlameShell`（炽热球核）
- **Transform**：`Pos = (0, 0.85, 0.35)`，`Rot = (-90, 0, 0)`（使 `FlameDome` 开口朝向球前、尖端指向 `-Z` 融入尾焰），`Scale = (0.95, 0.82, 0.95)`
- **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_FlameDome.asset`
- **Shader**：`VFXCore/Uber Flow Dissolve`
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/proc-textures/seamless/noise_warped_flame.png`（Tiling `(2.0, 1.5)`）
  - `_DistortTex`：`_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（Tiling `(1.5, 1.5)`）
  - `_DissolveTex`：`_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`（Tiling `(1.5, 1.2)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_fire.png`
- **关键参数初值**：
  - `_BaseColor = (1.0, 0.95, 0.85, 1.0)`，`_EmissionIntensity = 2.8`，`_UseMainRAsAlpha = 1`
  - `_MainScroll = (0.15, -1.6, 0, 0)`
  - `_UseDistortion = 1`，`_DistortScroll = (-0.2, -1.2, 0, 0)`，`_DistortStrength = 0.09`，`_DistortAffectDissolve = 0.4`
  - `_UseDissolve = 1`，`_DissolveScroll = (0, -1.0, 0, 0)`，`_DissolveAmount = 0.12`，`_DissolveSoftness = 0.14`，`_EdgeWidth = 0.10`，`_EdgeColor = (4.0, 1.8, 0.35, 1.0)`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 0.72`（压低幂次提亮球核进入炽白-亮黄段）
  - `_UseCustomStreams = 0`，`_UseSoftParticles = 1`，`_SoftParticleFade = 0.35`，`_SrcBlend = 5`，`_DstBlend = 1`，`_Cull = 0`，`_ZWrite = 0`

#### Layer 2：`02_Outer_FlameMantle`（外层反相高速滚动溶解焰罩）
- **Transform**：`Pos = (0, 0.85, 0.42)`，`Rot = (-90, 0, 25)`，`Scale = (1.22, 1.12, 1.22)`
- **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_FlameDome.asset`
- **Shader**：`VFXCore/Uber Flow Dissolve`
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/ai-textures/category_b_seamless/seamless_flame_flow.png`（Tiling `(2.0, 1.2)`）
  - `_DistortTex`：`_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（Tiling `(1.6, 1.6)`）
  - `_DissolveTex`：`_asset_inbox/ai-textures/category_c_dissolve/dissolve_organic_burn.png`（Tiling `(1.8, 1.4)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_fire.png`
- **关键参数初值**：
  - `_BaseColor = (1.0, 0.85, 0.7, 0.92)`，`_EmissionIntensity = 1.9`，`_UseMainRAsAlpha = 1`
  - `_MainScroll = (-0.35, -2.3, 0, 0)`（横向反相 + 更快纵向速度，与内核错层翻涌）
  - `_UseDistortion = 1`，`_DistortScroll = (0.28, -1.8, 0, 0)`，`_DistortStrength = 0.12`，`_DistortAffectDissolve = 0.55`
  - `_UseDissolve = 1`，`_DissolveScroll = (-0.15, -1.9, 0, 0)`，`_DissolveAmount = 0.34`（镂空约 34% 透出炽白内核），`_DissolveSoftness = 0.08`，`_EdgeWidth = 0.12`，`_EdgeColor = (4.5, 1.2, 0.15, 1.0)`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 1.15`（偏向暗红-烈橙形成外焰包裹感）
  - `_UseCustomStreams = 0`，`_UseSoftParticles = 1`，`_SoftParticleFade = 0.45`，`_SrcBlend = 5`，`_DstBlend = 10`，`_Cull = 0`，`_ZWrite = 0`

#### Layer 3：`03_Comet_TailFlame`（彗尾流焰）
- **Transform**：`Pos = (0, 0.85, 0.10)`，`Rot = (-90, 0, 0)`（使 `TaperedCone` 底口 `y=0` 衔接球心、窄尖 `y=2.0` 拖向 `-Z`），`Scale = (1.08, 1.30, 1.08)`
- **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_TaperedCone.asset`
- **Shader**：`VFXCore/Ribbon Trail`
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/ai-textures/category_b_seamless/seamless_flame_flow.png`（Tiling `(1.5, 2.0)`）
  - `_DistortTex`：`_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（Tiling `(1.2, 1.8)`）
  - `_DissolveTex`：`_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`（Tiling `(1.4, 2.0)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_fire.png`
- **关键参数初值**：
  - `_BaseColor = (1.0, 0.9, 0.75, 1.0)`，`_EmissionIntensity = 2.1`，`_UseMainRAsAlpha = 1`
  - **`_SwapUVAxis = 1`**（将锥体轴向 `V` 映射至拖尾轴 `orientedUV.x`），**`_FlipTrailDir = 1`**（使锥体底口 `V=0` 成为头部 `x=1`，窄尖 `V=1` 成为尾部 `x=0`）
  - `_MainScroll = (2.6, 0.25, 0, 0)`（正 X 速度驱动焰纹由头 `x=1` 向尾 `x=0` 高速喷射）
  - `_UseDistortion = 1`，`_DistortScroll = (1.8, -0.35, 0, 0)`，`_DistortStrength = 0.08`
  - `_HeadFade = 0.12`，`_TailFade = 0.38`，**`_EdgeFade = 0.0`**（闭环圆周禁侧边羽化防接缝）
  - `_UseDissolve = 1`，`_DissolveScroll = (2.1, 0.0, 0, 0)`，`_DissolveAmount = 0.05`，`_TailDissolveStrength = 0.92`，`_TailDissolvePower = 1.45`，`_DissolveSoftness = 0.12`，`_EdgeWidth = 0.09`，`_EdgeColor = (3.8, 1.1, 0.18, 1.0)`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 1.0`
  - `_UseSoftParticles = 1`，`_SoftParticleFade = 0.4`，`_UseCustomStreams = 0`，`_SrcBlend = 5`，`_DstBlend = 1`，`_Cull = 0`，`_ZWrite = 0`

#### Layer 4：`04a / 04b / 04c`（焰舌、飞散火星与烟缕粒子）
1. **`04a_Particles_TongueLicks`（剥离焰舌）**：
   - `ParticleSystem`：Sphere 半径 `0.38`，`Rate = 18/s`，`Lifetime = 0.35~0.55s`，`Start Speed = 0.4~1.0` + `Velocity over Lifetime Z = -3.8`（向后吹曳），`Start Size = 0.45~0.80`，`Start Rotation = 0~360°`，`Size over Lifetime = 0.6 → 1.15 → 0.4`
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/ai-textures/category_a_alpha/alpha_flame_tongue.png`（`_UseMainRAsAlpha = 0`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（`_DistortStrength = 0.05`），`_DissolveTex` = `_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_fire.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.9`），`_EmissionIntensity = 2.0`，`_DissolveAmount = 0.0`，`_EdgeWidth = 0.10`，`_EdgeColor = (3.5, 1.0, 0.15, 1.0)`
   - **`_UseCustomStreams = 1` 曲线意图**：
     - `Custom1.x`（溶解）：`0.0 (t=0) → 0.10 (t=0.35) → 0.95 (t=1.0)`，生命中后段丝缕烧尽；
     - `Custom1.y`（畸变乘数）：Constant `1.0`；
     - `Custom1.z`（HDR 亮度加成）：`+1.2 (t=0) → 0.0 (t=0.5)`，刚脱离球核时最亮；
     - `Custom1.w`（V 偏移）：`Random Between Two Constants (0, 1)` 打散重复感。
2. **`04b_Particles_Embers`（飞散火星）**：
   - `ParticleSystem`：Sphere 半径 `0.45`，`Rate = 40/s`，`Lifetime = 0.45~0.85s`，`Velocity Z = -4.8` + `Noise (Strength = 0.9, Freq = 1.6)`，`Start Size = 0.06~0.14`，Renderer 设 `Stretched Billboard (Velocity Scale = 0.08, Length Scale = 1.6)`
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/masks/mask_radial_sharp_core.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0`，`_UseDissolve = 0`，`_UseLut = 0`，`_BaseColor = (3.2, 1.45, 0.35, 1.0)`，`_EmissionIntensity = 2.4`，`_UseCustomStreams = 1`（`Custom1.z` 用高频脉冲 `0 → 1.5 → 0` 制造火星明灭闪烁，`Custom1.y = 1`）。
3. **`04c_Particles_SmokeTrail`（暗部烟缕）**：
   - `ParticleSystem`：位于球心后方 `(0, 0.85, -0.35)`，Cone 小张角 `18°` 朝 `-Z`，`Rate = 14/s`，`Lifetime = 0.85~1.25s`，`Start Speed = 2.4~3.4`，`Start Size = 0.55~1.05`，`Size over Lifetime = 0.7 → 1.8`，`Color over Lifetime` Alpha `0 → 0.55 → 0`
   - Shader：`VFXCore/Uber Flow Dissolve`（Alpha Blend `5/10`），`_MainTex` = `_asset_inbox/ai-textures/category_a_alpha/alpha_soft_smoke_puff.png`（`_UseMainRAsAlpha = 0`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_fbm_cloud.png`（`_DistortStrength = 0.04`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_cloud_erosion.png`，`_BaseColor = (0.20, 0.14, 0.12, 0.65)`，`_EmissionIntensity = 0.65`，`_UseLut = 0`，`_EdgeWidth = 0.04`，`_EdgeColor = (1.6, 0.45, 0.08, 1.0)`（烟雾初生残余一点余烬边），`_UseSoftParticles = 1`，`_SoftParticleFade = 0.8`
   - **`_UseCustomStreams = 1` 曲线意图**：`Custom1.x` 从 `0.05 → 0.92` 线性消散，`Custom1.y = 1.0`，`Custom1.z = 0.0`，`Custom1.w = Random(0, 1)`。

#### Layer 5 & Layer 6：`05_HeatHaze_Distortion` & `06_Light_FireCore`
- **`05_HeatHaze_Distortion`**：
  - `ParticleSystem`：Sphere 半径 `0.55`，`Rate = 8/s`，`Lifetime = 0.6~0.9s`，`Velocity = (0, 0.9, -2.5)`，`Start Size = 1.2~1.8`，Billboard
  - Shader：`VFXCore/Distortion Heat Haze`
  - `_DistortTex` = `_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（`_IsNormalMap = 0`），`_DistortScroll = (0.0, 0.55, 0.12, 0.35)`，`_DistortStrength = 0.032`
  - `_MaskTex` = `_asset_inbox/proc-textures/masks/mask_radial_soft_glow.png`（`_UseMaskRAsAlpha = 0`），`_UseRadialMask = 1`，`_RadialSoftness = 0.55`，`_MaskPower = 1.3`，`_DepthAwareDistortion = 1`，`_SoftParticleFade = 0.4`，`_TintColor = (1.05, 0.95, 0.85, 1.0)`，`_TintAmount = 0.04`，`_ChromaticAberration = 0.0`
  - `_UseCustomStreams = 1`：`Custom1.x` 钟形曲线 `0 → 1 → 0` 平滑淡入淡出，`Custom1.y` `1.0 → 0.45` 尾段减弱折射，`Custom1.w = Random(0, 1)`。
- **`06_Light_FireCore`**：
  - `Light`：`Type = Point`，`Pos = (0, 0.85, 0.20)`，`Color = #FF7A26`，`Intensity = 3.2`，`Range = 4.5`，`Shadows = None`。

### 多时刻预期视觉验收特征
- **`t = 0.2s`**：火球炽白-金黄球核（`Core_FlameShell`）与外层深红焦灼撕裂焰罩（`Outer_FlameMantle`）已清晰建立双层体积；彗尾（`Comet_TailFlame`）初具锥形流焰，首波焰舌与拉伸火星刚从球体表面甩出，地面可见暖橙点光照亮。
- **`t = 0.6s`**：球核与外焰因反相高速滚动呈现明显不同的火焰舌形分布；彗尾后段呈清晰的丝缕焦灼溶解；中段拖尾出现火星簇与暖灰烟缕的明暗对比；背景/地面边缘透过 `HeatHaze` 呈现细微空气热浪起伏，无方框硬边。
- **`t = 1.2s`**：整套投射物进入稳定满态循环——完整 2.8m 拖尾由炽白球头渐变过渡至橙红尾焰与消散暗烟，火星散落轨迹自然，HDR Bloom 仅在球心与焦灼边温和泛光，无过曝死白块。

---

## 配方 2：`FX_U6_IceSpikeBurst`（冰刺爆发 — 硬边模型 + 寒霜溶解标杆）

- **形态与节奏**：瞬发爆发型地面技能（`Duration = 1.6s`，可配置 `Loop = false` 或截屏测试时 `Duration = 1.8s`），模拟寒冰魔力在地面炸裂、多根棱面冰刺破土突刺后缓缓晶化融解的全过程。

### 层级拆分总表（6 层）

| 层级节点 | 承载组件 & Mesh | Shader（混合模式） | 职责定位 |
| :--- | :--- | :--- | :--- |
| `01_Crystal_Cluster` | `ParticleSystem` (Mesh 发射器，5 颗固定布局或 5 子节点) + `VFX_IceSpikeCrystal.asset` | `VFXCore/Mesh Fresnel Shield` (`5/10` Alpha Blend) | 1 主刺 + 4 放射副刺，硬边晶面 Fresnel + 贴地深度亮边 + 晶格溶解 |
| `02a_Ground_FrostRingMesh` | `ParticleSystem` (Mesh: `VFX_ShockwaveRing.asset`，单发扩增) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | 3D 贴地裂纹冲击霜环（极坐标 UV 配冰裂纹） |
| `02b_Ground_FrostRingQuad` | `ParticleSystem` (Horizontal Billboard，单发扩增) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | 平面清晰双羽化寒霜波环（完美匹配 `mask_shockwave_ring.png`） |
| `03_IceShards_Debris` | `ParticleSystem` (Billboard，重力抛射) | `VFXCore/Uber Flow Dissolve` (`5/10` Alpha Blend) | 爆发飞溅的冰晶碎屑残片 |
| `04_FrostMist_Cloud` | `ParticleSystem` (Billboard，贴地扩散) | `VFXCore/Uber Flow Dissolve` (`5/10` Alpha Blend) | 低空翻涌寒雾，强化冰刺根部层次与地面融合 |
| `05_Burst_ColdFlash` | `ParticleSystem` (Billboard，瞬发单颗) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | `0~0.28s` 瞬间冷光闪核，强化爆发打击感 |
| `06_Light_FrostBurst` | `Light` (Point, No Shadows) | — | 破土瞬间高亮冰青点光（随时间衰减） |

### 逐层精确参数与贴图绑定

#### Layer 1：`01_Crystal_Cluster`（多角度主/副冰刺晶簇）
- **布局方案**（推荐用 5 个子 `ParticleSystem` 或 1 主 + 4 副 `Mesh` 发射器，确保 `ParticleSystem.Simulate(t)` 在 `u6_cli.py capture` 离线截图中精确驱动突刺动画与 `Custom1` 溶解！）：
  - `MainSpike`：`Pos = (0, -0.05, 0)`，`Rot = (4, 0, -3)`，`Start Size3D = (1.15, 1.40, 1.15)`，`Lifetime = 1.45s`
  - `SubSpike_1..4`：绕圆心半径 `0.38m` 按 `0° / 95° / 185° / 275°` 分布，向外倾角 `24° ~ 34°`，`Start Size3D` 在 `(0.65, 0.85, 0.65) ~ (0.85, 1.05, 0.85)` 错落，延迟 `0.03s ~ 0.07s` 依次破土
  - 全部粒子：`Burst = 1`（`t=0`），`Start Speed = 0`，`Size over Lifetime`（Separate Axes）：Y 轴 `0.05 (t=0) → 1.05 (t=0.09) → 1.0 (t=0.14) → 0.96 (t=1.0)` 实现清脆破土感
- **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_IceSpikeCrystal.asset`
- **Shader**：`VFXCore/Mesh Fresnel Shield`
- **贴图绑定**：
  - `_FlowTex`：`_asset_inbox/proc-textures/seamless/noise_voronoi_cracks.png`（Tiling `(1.8, 2.2)`）
  - `_DissolveTex`：`_asset_inbox/proc-textures/masks/dissolve_crystalline_ice.png`（Tiling `(1.5, 1.8)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_ice.png`
- **关键参数初值**：
  - `_FresnelColor = (0.75, 2.1, 3.2, 1.0)`，`_CoreColor = (0.08, 0.32, 0.62, 0.78)`，`_FresnelPower = 3.2`，`_FresnelBias = 0.08`，`_InvertFresnel = 0`，`_EmissionIntensity = 1.45`
  - `_FlowScroll = (0.0, 0.14, 0.06, -0.10)`（缓慢晶体内流折射），`_FlowLayer2Tiling = (1.4, 1.4, 0, 0)`，`_FlowIntensity = 1.1`，`_FlowColor = (0.55, 1.55, 2.4, 1.0)`
  - `_UseDissolve = 1`，`_DissolveScroll = (0, 0.05, 0, 0)`，`_DissolveAmount = 0.0`，`_DissolveSoftness = 0.03`（锐利硬边结晶感），`_EdgeWidth = 0.09`，`_EdgeColor = (1.6, 3.2, 4.5, 1.0)`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 1.05`
  - `_UseVertexWave = 0`（冰刺为刚体硬边，关闭波纹）
  - **`_UseDepthIntersection = 1`**，`_IntersectionDepth = 0.45`，`_IntersectionPower = 2.2`，`_IntersectionColor = (0.95, 2.6, 4.0, 1.0)`（破土贴地寒霜亮环）
  - `_UseSoftParticles = 0`，`_SrcBlend = 5`，`_DstBlend = 10`，`_Cull = 0`，`_ZWrite = 0`
  - **`_UseCustomStreams = 1` 曲线意图**（务必在 Streams 中含 `Normal`）：
    - `Custom1.x`（溶解）：`0.0 (t=0..0.58) → 0.35 (t=0.78) → 1.0 (t=1.0)`（保持清晰冰刺形态至 ~0.85s 后快速棱面消解）；
    - `Custom1.y`（流纹乘数）：Constant `1.0`；
    - `Custom1.z`（HDR 亮度加成）：`+2.4 (t=0) → +0.4 (t=0.18) → 0.0 (t=0.45)`（破土瞬间迸发极寒高光）；
    - `Custom1.w`：`Random(0, 1)` 让每根冰刺裂纹分布不同。

#### Layer 2：`02a_Ground_FrostRingMesh` & `02b_Ground_FrostRingQuad`（地面冲击霜环）
1. **`02a_Ground_FrostRingMesh`（3D 裂纹波壳）**：
   - `ParticleSystem`：Mesh 发射器 `Assets/VFXCore/GeneratedMeshes/VFX_ShockwaveRing.asset`，`Pos = (0, 0.04, 0)`，`Burst = 1`，`Lifetime = 0.75s`，`Size over Lifetime = 0.35 → 2.35`（前快后慢缓出曲线）
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
   - `_MainTex` = `_asset_inbox/proc-textures/seamless/noise_voronoi_cracks.png`（Tiling `(4.0, 1.0)`, `_UseMainRAsAlpha = 1`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（`_DistortStrength = 0.03`），`_DissolveTex` = `_asset_inbox/proc-textures/masks/dissolve_crystalline_ice.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_ice.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4`）
   - `_MainScroll = (0.0, -0.8, 0, 0)`，`_EmissionIntensity = 2.2`，`_DissolveSoftness = 0.05`，`_EdgeWidth = 0.10`，`_EdgeColor = (1.2, 2.8, 4.2, 1.0)`，`_UseCustomStreams = 1`（`Custom1.x`: `0.0 → 0.98`，`Custom1.y = 1.0`）。
2. **`02b_Ground_FrostRingQuad`（平面寒霜冲击光环）**：
   - `ParticleSystem`：Render Mode = `Horizontal Billboard`，`Pos = (0, 0.05, 0)`，`Burst = 1`，`Lifetime = 0.55s`，`Start Size = 1.0`，`Size over Lifetime = 0.4 → 3.4`（爆发外扩）
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
   - `_MainTex` = `_asset_inbox/proc-textures/masks/mask_shockwave_ring.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 1`，`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_voronoi_cracks.png`（`_DistortStrength = 0.025`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_crystalline_crack.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_ice.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4`）
   - `_EmissionIntensity = 2.6`，`_UseCustomStreams = 1`（`Custom1.x`: `0.0 (t=0..0.2) → 1.0 (t=1.0)`，`Custom1.y = 1.0`）。

#### Layer 3 & Layer 4：`03_IceShards_Debris` & `04_FrostMist_Cloud`（冰晶碎屑与寒雾）
1. **`03_IceShards_Debris`（冰晶碎屑）**：
   - `ParticleSystem`：Cone（半径 `0.35`, 角度 `38°` 朝 `+Y`），`Burst = 28 (t=0.02s)`，`Lifetime = 0.55~1.05s`，`Start Speed = 2.8~5.6`，`Gravity Modifier = 1.35`，`Start Size = 0.08~0.22`，`Angular Velocity = -360~360°/s`
   - Shader：`VFXCore/Uber Flow Dissolve`（Alpha Blend `5/10`），`_MainTex` = `_asset_inbox/brackeys/extracted/brackeys_vfx_bundle/particles/alpha/dirt_01_a.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0`，`_DissolveTex` = `_asset_inbox/proc-textures/masks/dissolve_crystalline_ice.png`，`_BaseColor = (0.75, 1.45, 2.0, 1.0)`，`_EmissionIntensity = 1.3`，`_UseLut = 0`，`_UseCustomStreams = 1`（`Custom1.x`: `0 (t=0..0.55) → 1.0 (t=1.0)`，`Custom1.y = 1.0`）。
2. **`04_FrostMist_Cloud`（贴地寒雾）**：
   - `ParticleSystem`：Circle（半径 `0.65`, `Pos = (0, 0.15, 0)`），`Burst = 16 (t=0.04s)` + 持续 `Rate = 6/s` 至 `0.7s`，`Lifetime = 0.9~1.4s`，`Start Speed = 0.45~1.1`，`Start Size = 0.9~1.6`，`Size over Lifetime = 0.7 → 1.7`，`Color over Lifetime` Alpha `0 → 0.52 → 0`
   - Shader：`VFXCore/Uber Flow Dissolve`（Alpha Blend `5/10`），`_MainTex` = `_asset_inbox/brackeys/extracted/brackeys_vfx_bundle/particles/alpha/smoke_01_a.png`（`_UseMainRAsAlpha = 0`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_fbm_cloud.png`（`_DistortStrength = 0.04`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_cloud_erosion.png`，`_BaseColor = (0.52, 0.85, 1.08, 0.55)`，`_EmissionIntensity = 0.9`，`_UseSoftParticles = 1`，`_SoftParticleFade = 0.75`，`_UseCustomStreams = 1`（`Custom1.x`: `0.05 → 0.92`，`Custom1.y = 1.0`）。

#### Layer 5 & Layer 6：`05_Burst_ColdFlash` & `06_Light_FrostBurst`
- **`05_Burst_ColdFlash`**：
  - `ParticleSystem`：`Pos = (0, 0.35, 0)`，`Burst = 1 (t=0)`，`Lifetime = 0.28s`，`Start Size = 2.4`，`Size over Lifetime = 0.3 → 1.2 → 0.1`，Billboard
  - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/masks/mask_radial_sharp_core.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0`，`_UseDissolve = 0`，`_UseLut = 0`，`_BaseColor = (0.65, 1.85, 2.8, 1.0)`，`_EmissionIntensity = 3.2`。
- **`06_Light_FrostBurst`**：
  - `Light`：`Type = Point`，`Pos = (0, 0.55, 0)`，`Color = #66D9FF`，`Intensity = 3.8`（可选挂粒子 `Lights` 模块自动随闪核生命衰减），`Range = 5.0`，`Shadows = None`。

### 多时刻预期视觉验收特征
- **`t = 0.2s`（爆发破土峰值）**：5 根硬边棱面冰刺已完全突刺成型，晶面 Fresnel 锐边与贴地深度交界亮环高度清晰；地面 3D 裂纹霜环与平面冲击光环正高速外扩；瞬发冷光闪核临近收尾，大量冰晶碎屑呈抛物线飞溅至半空。
- **`t = 0.6s`（晶簇稳态寒雾期）**：地面冲击环消散完毕，冰刺晶簇稳立中央，双层 `noise_voronoi_cracks` 内流在晶面缓慢移位；碎屑落散，贴地蓝白寒雾柔和铺开且因软粒子无地面硬切线。
- **`t = 1.2s`（晶格溶解收尾）**：`Custom1.x` 推入高阈值，冰刺按 `dissolve_crystalline_ice` 呈多面体锐角镂空碎解并泛出亮青色冰晶边缘（`_EdgeColor`），余留稀疏淡寒雾平滑归零。

---

## 配方 3：`FX_U6_ArcSlash`（弧形刀光斩击 — 刀光拖尾 + 畸变标杆）

- **形态与节奏**：高速近战横斩（`Duration = 0.75s`；做标准 `0.2 / 0.6 / 1.2s` 批处理截图时可设 `Looping = true, Duration = 0.85s`）。默认提供 **雷霆电弧刀光（`lut_lightning.png`）**，且只需替换 2 处 `_LutTex` 与 `_EdgeColor` 即可零改动一键切为 **烈焰刀光（`lut_fire.png`）**。

### 层级拆分总表（4 视觉核心层）

| 层级节点 | 承载组件 & Mesh | Shader（混合模式） | 职责定位 |
| :--- | :--- | :--- | :--- |
| `01_Slash_MainArc` | `ParticleSystem` (Mesh: `VFX_ArcSlash.asset`) | `VFXCore/Ribbon Trail` (`5/1` Additive) | 主弧面刀光体，高速流纹 + 尾部梯度溶解拉丝 + 双元素 LUT 切换 |
| `02_Slash_OuterEdgeArc` | `ParticleSystem` (Mesh: `VFX_ArcSlash.asset`，微放大 `1.06×`) | `VFXCore/Ribbon Trail` (`5/1` Additive) | 外刃锐利电弧/能量高光带，突出刀锋切线与 Bloom 层次 |
| `03a_Slash_Sparks` | `ParticleSystem` (Stretched Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | 沿外弧切线甩出的高速火星/能量火花点 |
| `03b_Slash_JaggedArcs` | `ParticleSystem` (Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | 刀锋外缘伴生锯齿电弧闪现（精准复用 Brackeys `spark_01_a.png`） |
| `04_Slash_SpaceRift` | `ParticleSystem` (Mesh: `VFX_ArcSlash.asset`，放大 `1.12×`) | `VFXCore/Distortion Heat Haze` (`Transparent+50`) | 斩击空间切痕折射与轻微 3-tap 色散 |

### 逐层精确参数与贴图绑定

#### Layer 1：`01_Slash_MainArc`（主弧面刀光）
- **ParticleSystem**：`Pos = (0, 1.0, 0)`，`Rot = (12, 0, -18)`（微倾斩击面增强动势），`Burst = 1 (t=0)`，`Lifetime = 0.42s`，`Start Size = 1.35`，`Rotation over Lifetime Y = -180°/s`（前 0.15s 快速扫掠，后段减速停顿）
- **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_ArcSlash.asset`
- **Shader**：`VFXCore/Ribbon Trail`
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/proc-textures/seamless/noise_streak_vertical.png`（Tiling `(0.35, 1.8)`；注：`noise_streak_vertical` 原始纹路沿 V 轴，若需极致锐利的纯沿弧向拉丝，可在工程内另存一份 90° 旋转副本或降低 Tiling.x 配合强 `_DistortStrength` 形成斜切速度纹）
  - `_DistortTex`：`_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（Tiling `(1.5, 1.0)`）
  - `_DissolveTex`：`_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`（Tiling `(2.0, 1.2)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_lightning.png`（**切火焰斩时换为 `_asset_inbox/proc-textures/luts/lut_fire.png`**）
- **关键参数初值**：
  - `_BaseColor = (1.0, 1.0, 1.0, 1.0)`，`_EmissionIntensity = 2.4`，`_UseMainRAsAlpha = 1`
  - `_SwapUVAxis = 0`，`_FlipTrailDir = 0`，`_MainScroll = (2.8, 0.0, 0, 0)`
  - `_UseDistortion = 1`，`_DistortScroll = (1.9, 0.35, 0, 0)`，`_DistortStrength = 0.075`
  - `_HeadFade = 0.08`，`_TailFade = 0.34`，`_EdgeFade = 0.18`
  - `_UseDissolve = 1`，`_DissolveScroll = (2.2, 0.0, 0, 0)`，`_DissolveAmount = 0.0`，`_TailDissolveStrength = 0.85`，`_TailDissolvePower = 1.45`，`_DissolveSoftness = 0.10`，`_EdgeWidth = 0.09`，`_EdgeColor = (1.4, 2.2, 4.5, 1.0)`（火焰斩换为 `(4.0, 1.2, 0.18, 1.0)`）
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 0.88`
  - `_UseSoftParticles = 0`，`_SrcBlend = 5`，`_DstBlend = 1`，`_Cull = 0`，`_ZWrite = 0`
  - **`_UseCustomStreams = 1` 曲线意图**：
    - `Custom1.x`（溶解）：`0.0 (t=0..0.28) → 1.0 (t=1.0)`（斩出前 1/3 完整锐利，随后自尾向头快速撕裂消散）；
    - `Custom1.y`（畸变乘数）：`0.6 (t=0) → 1.4 (t=1.0)`（尾声扰动加大形成能量溃散）；
    - `Custom1.z`（HDR 亮度加成）：`+1.8 (t=0) → 0.0 (t=0.45)`；
    - `Custom1.w`（沿弧偏移）：`0.0 → 0.65` 配合旋转强化挥砍流速。

#### Layer 2：`02_Slash_OuterEdgeArc`（外缘锐利电弧/能量高光）
- **ParticleSystem**：与 Layer 1 同轴心，微抬 `Pos.y = +0.02` 防深度冲突，`Start Size = 1.43`（相对主刀光放大约 `1.06×`），`Lifetime = 0.48s`（略滞后于主刀光形成残影丝缕），同角速度曲线
- **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_ArcSlash.asset`
- **Shader**：`VFXCore/Ribbon Trail`
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/ai-textures/category_b_seamless/seamless_energy_wisps.png`（Tiling `(1.8, 1.0)`, `_UseMainRAsAlpha = 1`）
  - `_DistortTex`：`_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（Tiling `(1.5, 1.5)`）
  - `_DissolveTex`：`_asset_inbox/ai-textures/category_c_dissolve/dissolve_organic_burn.png`（Tiling `(2.2, 1.2)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_lightning.png`（与 Layer 1 同步换色）
- **关键参数初值**：
  - `_BaseColor = (0.9, 0.95, 1.0, 1.0)`，`_EmissionIntensity = 3.2`，`_SwapUVAxis = 0`，`_FlipTrailDir = 0`，`_MainScroll = (3.4, 0.15, 0, 0)`
  - `_UseDistortion = 1`，`_DistortScroll = (2.4, -0.4, 0, 0)`，`_DistortStrength = 0.06`
  - `_HeadFade = 0.06`，`_TailFade = 0.42`，`_EdgeFade = 0.12`
  - `_UseDissolve = 1`，`_DissolveAmount = 0.15`，`_TailDissolveStrength = 0.95`，`_TailDissolvePower = 1.3`，`_DissolveSoftness = 0.07`，`_EdgeWidth = 0.08`，`_EdgeColor = (2.2, 2.8, 4.8, 1.0)`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 0.80`
  - `_UseCustomStreams = 1`（`Custom1.x`: `0.05 (t=0..0.32) → 1.0 (t=1.0)`，`Custom1.y = 1.0`，`Custom1.z`: `+1.5 → 0`）。

#### Layer 3：`03a_Slash_Sparks` & `03b_Slash_JaggedArcs`（飞溅火花 + 伴生锯齿电弧）
> **Brackeys 避坑落位**：经实图核验，`spark_01_a.png` 实为分叉锯齿闪电，故专用于 `03b` 电弧闪现层；高速圆点/拉丝火花由 `mask_radial_sharp_core.png` 承担。
1. **`03a_Slash_Sparks`（飞溅火星/能量点）**：
   - `ParticleSystem`：Shape = `Circle`（半径 `1.45`, Arc `220°` 对齐 `ArcSlash` 外刃，Mode = `Loop` 沿弧扫射），`Burst = 26 (t=0.02..0.14s)`，`Lifetime = 0.25~0.50s`，`Start Speed = 3.8~7.2`，`Start Size = 0.06~0.13`，Renderer = `Stretched Billboard (Velocity Scale = 0.07, Length Scale = 1.8)`
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/masks/mask_radial_sharp_core.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0`，`_UseDissolve = 0`，`_UseLut = 0`，`_BaseColor = (0.85, 1.45, 3.2, 1.0)`（火焰斩切 `(3.2, 1.35, 0.35, 1.0)`），`_EmissionIntensity = 2.6`。
2. **`03b_Slash_JaggedArcs`（外缘锯齿电弧闪现）**：
   - `ParticleSystem`：Shape = `Circle`（半径 `1.52`, Arc `220°`），`Burst = 8 (t=0.04..0.18s)`，`Lifetime = 0.12~0.22s`，`Start Speed = 0.2~0.6`，`Start Size = 0.55~0.95`，`Start Rotation = 0~360°`，Billboard
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/brackeys/extracted/brackeys_vfx_bundle/particles/alpha/spark_01_a.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0`，`_UseDissolve = 0`，`_UseLut = 0`，`_BaseColor = (0.75, 1.35, 3.4, 1.0)`，`_EmissionIntensity = 2.8`。

#### Layer 4：`04_Slash_SpaceRift`（斩击空间切痕扭曲）
- **ParticleSystem**：与主刀光同位置/角度，滞后 `0.02s` 触发，`Burst = 1`，`Lifetime = 0.36s`，`Start Size = 1.52`（约主刀光 `1.12×`），同挥砍角速度
- **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_ArcSlash.asset`
- **Shader**：`VFXCore/Distortion Heat Haze`
- **贴图与关键参数**：
  - `_DistortTex` = `_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（`_IsNormalMap = 0`, Tiling `(2.0, 1.2)`），`_DistortScroll = (2.0, 0.0, 1.2, 0.4)`，`_DistortStrength = 0.045`
  - `_MaskTex` = `_asset_inbox/proc-textures/masks/mask_trail_taper.png`（`_UseMaskRAsAlpha = 0`，其 `X=尾→头峰, Y=侧边归零` 与 `ArcSlash` UV 完全同向！）
  - **`_UseRadialMask = 0`**（弧面带非圆形，交由 `_MaskTex` 与顶点色控边），`_MaskPower = 1.1`，`_DepthAwareDistortion = 1`，`_SoftParticleFade = 0.25`
  - **`_ChromaticAberration = 0.005`**（赋予刀锋空间切裂的高级 3-tap 红蓝微色散），`_TintAmount = 0.0`
  - `_UseCustomStreams = 1`：`Custom1.x` 从 `1.0 (t=0..0.2) → 0.0 (t=1.0)` 迅速回稳，`Custom1.y = 1.0`。

### 多时刻预期视觉验收特征
- **`t = 0.08s`（斩击峰值）**：主弧面刀光全弧点亮，外刃高光丝带与锯齿电弧紧贴外圈爆闪，空间切痕带清晰微色散折射。
- **`t = 0.20s`（展开与飞溅期）**：刀光尾部已开始按 `_TailDissolveStrength` 出现拉丝侵蚀，外刃高光拉出灵动流丝，数十颗拉伸火星沿切线向外高速飞散。
- **`t = 0.45s`（丝缕消散残影）**：主弧面完成向刀尖收束溶解，仅留外刃零星能量残丝与末段减速火星，空间折射归零复原（循环模式下 `t=0.6 / 1.2s` 可连续复检二次斩击全周期）。

---

## 配方 4：`FX_U6_EnergyShield`（能量护盾罩 — 持续型模型 + 交界高亮标杆）

- **形态与节奏**：持续环绕型防御结界（`Looping = true`，穹顶直径约 `2.9 m`，高 `1.45 m`）。默认呈现 **圣光黄金护盾（`lut_holy.png`）**，替换 LUT 与交界色即可瞬切 **寒冰结界（`lut_ice.png`）**。

### 层级拆分总表（5 层）

| 层级节点 | 承载组件 & Mesh | Shader（混合模式） | 职责定位 |
| :--- | :--- | :--- | :--- |
| `01_Shield_MainDome` | `MeshFilter/MeshRenderer` (`VFX_HemisphereShield.asset`) | `VFXCore/Mesh Fresnel Shield` (`5/10` Alpha Blend) | 半球主盾罩：顶点脉动 + 双层蜂窝流纹 + 贴地深度交界亮边 |
| `02_Shield_OrbitRibbons` | 2× `MeshFilter/MeshRenderer` (`VFX_TwistedRibbon.asset`，错相 `180°`) | `VFXCore/Ribbon Trail` (`5/1` Additive) | 贴盾外侧盘旋上升的双螺旋能量丝带 |
| `03a_Ground_RingMesh` | `MeshFilter/MeshRenderer` (`VFX_ShockwaveRing.asset`) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | 底部常驻聚能光环壳（极坐标蜂窝能量流动） |
| `03b_Ground_RingPulse` | `ParticleSystem` (Horizontal Billboard，周期外扩脉冲) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | 底部周期扩散聚能波环（`mask_shockwave_ring.png`） |
| `04_Shield_RisingMotes` | `ParticleSystem` (Billboard，沿底缘缓慢上浮) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive) | 上浮圣光星芒与光点粒子，增强呼吸生命力 |
| `05_Light_ShieldCore` | `Light` (Point, No Shadows) | — | 护盾中心暖金氛围点光 |

### 逐层精确参数与贴图绑定

#### Layer 1：`01_Shield_MainDome`（半球主盾罩）
- **Transform**：`Pos = (0, 0, 0)`，`Rot = (0, 0, 0)`，`Scale = (1.45, 1.45, 1.45)`（底部严密贴合地面 `y=0` 以触发深度交界亮边！）
- **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_HemisphereShield.asset`
- **Shader**：`VFXCore/Mesh Fresnel Shield`
- **贴图绑定**：
  - `_FlowTex`：`_asset_inbox/proc-textures/seamless/noise_voronoi_cells.png`（Tiling `(4.0, 2.2)`）
  - `_DissolveTex`：`_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`（Tiling `(2.5, 2.0)`，常驻态 `_DissolveAmount = 0`，展开/破盾动画直接驱动该值 `1 → 0` / `0 → 1`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_holy.png`（**切寒冰盾时换为 `_asset_inbox/proc-textures/luts/lut_ice.png`**）
- **关键参数初值**：
  - `_FresnelColor = (2.6, 1.85, 0.55, 0.92)`，`_CoreColor = (0.18, 0.12, 0.03, 0.16)`，`_FresnelPower = 3.4`，`_FresnelBias = 0.06`，`_InvertFresnel = 0`，`_EmissionIntensity = 1.25`
  - `_FlowScroll = (0.08, 0.28, -0.14, -0.20)`（双层反向斜切干涉），`_FlowLayer2Tiling = (1.45, 1.45, 0, 0)`，`_FlowIntensity = 0.95`，`_FlowColor = (2.2, 1.65, 0.55, 0.85)`
  - `_UseDissolve = 1`，`_DissolveScroll = (0.0, 0.22, 0, 0)`，`_DissolveAmount = 0.0`，`_DissolveSoftness = 0.08`，`_EdgeWidth = 0.08`，`_EdgeColor = (3.6, 2.4, 0.7, 1.0)`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 1.0`
  - **`_UseVertexWave = 1`**，`_VertexWaveAmp = 0.018`，`_VertexWaveFreq = 4.5`，`_VertexWaveSpeed = 2.6`（细腻沿法线呼吸脉动）
  - **`_UseDepthIntersection = 1`**，`_IntersectionDepth = 0.55`，`_IntersectionPower = 2.4`，`_IntersectionColor = (3.2, 2.2, 0.72, 1.0)`（冰盾模式切 `(0.7, 2.2, 3.6, 1.0)`）
  - `_UseSoftParticles = 0`，`_UseCustomStreams = 0`，`_SrcBlend = 5`，`_DstBlend = 10`，`_Cull = 0`，`_ZWrite = 0`

#### Layer 2：`02_Shield_OrbitRibbons`（双螺旋环绕能量带）
- **Transform**：2 条同配置子节点 `Ribbon_A`（`Rot.y = 0°`）与 `Ribbon_B`（`Rot.y = 180°`），`Pos = (0, 0.05, 0)`，`Scale = (2.78, 0.65, 2.78)`（`TwistedRibbon` 底径 `0.55 × 2.78 ≈ 1.53m`，贴合盾罩外缘盘旋上升至高 `1.43m`）
  - 注：若用单发常驻 `ParticleSystem`（Mesh 模式）承载，可通过 `Rotation over Lifetime Y = 45°/s` 实现免脚本离线旋转；或直接依赖高速 `_MainScroll` 在静止螺旋带上产生流动轨迹。
- **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_TwistedRibbon.asset`
- **Shader**：`VFXCore/Ribbon Trail`
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/ai-textures/category_b_seamless/seamless_energy_wisps.png`（Tiling `(3.0, 1.0)`, `_UseMainRAsAlpha = 1`）
  - `_DistortTex`：`_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（Tiling `(2.0, 1.0)`）
  - `_DissolveTex`：`_asset_inbox/ai-textures/category_c_dissolve/dissolve_cloud_erosion.png`（Tiling `(2.5, 1.0)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_holy.png`
- **关键参数初值**：
  - `_BaseColor = (1.0, 0.95, 0.85, 0.9)`，`_EmissionIntensity = 2.1`，`_SwapUVAxis = 0`，`_FlipTrailDir = 0`，`_MainScroll = (-1.15, 0.0, 0, 0)`（沿丝带向上盘旋流动）
  - `_UseDistortion = 1`，`_DistortScroll = (-0.8, 0.25, 0, 0)`，`_DistortStrength = 0.045`
  - `_HeadFade = 0.16`，`_TailFade = 0.24`，`_EdgeFade = 0.26`
  - `_UseDissolve = 1`，`_DissolveScroll = (-0.9, 0.0, 0, 0)`，`_DissolveAmount = 0.08`，`_TailDissolveStrength = 0.45`，`_TailDissolvePower = 1.8`，`_DissolveSoftness = 0.12`，`_EdgeWidth = 0.06`，`_EdgeColor = (3.4, 2.3, 0.75, 1.0)`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 0.92`
  - `_UseSoftParticles = 1`，`_SoftParticleFade = 0.35`，`_UseCustomStreams = 0`，`_SrcBlend = 5`，`_DstBlend = 1`，`_Cull = 0`，`_ZWrite = 0`

#### Layer 3：`03a_Ground_RingMesh` & `03b_Ground_RingPulse`（底部聚能光环）
1. **`03a_Ground_RingMesh`（常驻 3D 聚能环）**：
   - `Transform`：`Pos = (0, 0.03, 0)`，`Scale = (1.62, 1.0, 1.62)`
   - Mesh：`Assets/VFXCore/GeneratedMeshes/VFX_ShockwaveRing.asset`
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
   - `_MainTex` = `_asset_inbox/proc-textures/seamless/noise_voronoi_cells.png`（Tiling `(6.0, 1.0)`, `_UseMainRAsAlpha = 1`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（`_DistortStrength = 0.03`），`_DissolveTex` = `_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_holy.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4`）
   - `_MainScroll = (0.18, -0.38, 0, 0)`，`_EmissionIntensity = 1.9`，`_DissolveAmount = 0.14`，`_DissolveSoftness = 0.14`，`_EdgeWidth = 0.06`，`_EdgeColor = (3.0, 2.1, 0.6, 1.0)`，`_UseSoftParticles = 0`，`_UseCustomStreams = 0`。
2. **`03b_Ground_RingPulse`（周期聚能脉冲环）**：
   - `ParticleSystem`：Render Mode = `Horizontal Billboard`，`Pos = (0, 0.04, 0)`，`Rate = 1.1/s`，`Lifetime = 1.1s`，`Start Size = 2.9`，`Size over Lifetime = 0.92 → 1.28`，`Color over Lifetime` Alpha `0 → 0.85 → 0`
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/masks/mask_shockwave_ring.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0`，`_UseDissolve = 0`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_holy.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4`），`_EmissionIntensity = 2.0`，`_UseCustomStreams = 0`。

#### Layer 4 & Layer 5：`04_Shield_RisingMotes` & `05_Light_ShieldCore`
- **`04_Shield_RisingMotes`（上浮能量光点）**：
  - `ParticleSystem`：Shape = `Circle`（半径 `1.44`, `Radius Thickness = 0.12`, `Pos = (0, 0.08, 0)`），`Rate = 24/s`，`Lifetime = 1.1~1.8s`，`Start Speed = 0.45~0.95`（沿 `+Y` 上浮），`Noise (Strength = 0.25, Freq = 0.8)`，`Start Size = 0.10~0.24`，`Color over Lifetime` Alpha `0 → 1 → 0`，Billboard
  - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/ai-textures/category_a_alpha/alpha_energy_spark.png`（`_UseMainRAsAlpha = 0`；可按需再叠一层 `mask_radial_sharp_core.png` 丰富小光尘），`_UseDistortion = 0`，`_UseDissolve = 0`，`_UseLut = 0`，`_BaseColor = (2.8, 2.1, 0.85, 1.0)`，`_EmissionIntensity = 2.0`，`_UseSoftParticles = 1`，`_SoftParticleFade = 0.3`，`_UseCustomStreams = 1`（`Custom1.z` 正弦脉冲 `0 → 1.4 → 0` 呼吸闪烁，`Custom1.y = 1.0`）。
- **`05_Light_ShieldCore`**：
  - `Light`：`Type = Point`，`Pos = (0, 0.75, 0)`，`Color = #FFD166`，`Intensity = 2.2`，`Range = 4.2`，`Shadows = None`。

### 多时刻预期视觉验收特征
- **`t = 0.2s`**：半透明圣金球罩已立住干净轮廓，边缘 Fresnel 柔和发光、中心低不透明度透出背侧结构；地面相交处可见一圈耀眼金白深度交界亮边；双螺旋丝带初显盘旋能量流，底环首波脉冲起势。
- **`t = 0.6s`**：双层 `noise_voronoi_cells` 蜂窝纹理产生清晰交错干涉运动，半球表面随 `_UseVertexWave` 呈现柔和起伏；螺旋带流纹上升推进，上浮星芒光点遍布护盾中下半部。
- **`t = 1.2s`**：上浮光点升至穹顶并自然淡出，新一轮底部聚能脉冲无缝接续，整套持续型护盾在多时刻呈现稳定高级的呼吸感与贴地融合度，无穿帮黑边与过曝死白。

---

## 附录：批次总装资产清单与 `u6_cli` 验收命令模板

### 1. 本批 4 套配方引用资产覆盖核对
- **核心 Shader（4/4 全覆盖）**：`VFXCore/Uber Flow Dissolve`、`VFXCore/Mesh Fresnel Shield`、`VFXCore/Ribbon Trail`、`VFXCore/Distortion Heat Haze`。
- **标准 3D Mesh（7/8 直接使用，另 1 种 `CylinderBeam` 留作后续光柱/龙卷配方）**：`VFX_FlameDome.asset`、`VFX_TaperedCone.asset`、`VFX_ArcSlash.asset`、`VFX_ShockwaveRing.asset`、`VFX_TwistedRibbon.asset`、`VFX_IceSpikeCrystal.asset`、`VFX_HemisphereShield.asset`。
- **三路贴图磁盘路径汇总（共 28 张实配贴图，全部零拼写错误）**：
  - **程序化无缝（`_asset_inbox/proc-textures/seamless/`，7 张）**：`noise_warped_flame.png`、`noise_fbm_cloud.png`、`noise_voronoi_cells.png`、`noise_voronoi_cracks.png`、`noise_streak_vertical.png`、`noise_curl_turbulence.png`、`distort_rg_turbulence.png`（全 7 张 100% 用满）
  - **程序化遮罩（`_asset_inbox/proc-textures/masks/`，6 张）**：`dissolve_organic_fire.png`、`dissolve_crystalline_ice.png`、`mask_radial_soft_glow.png`、`mask_radial_sharp_core.png`、`mask_shockwave_ring.png`、`mask_trail_taper.png`（全 6 张 100% 用满）
  - **程序化 LUT（`_asset_inbox/proc-textures/luts/`，4 张）**：`lut_fire.png`、`lut_ice.png`、`lut_lightning.png`、`lut_holy.png`（`lut_poison.png` / `lut_shadow.png` 亦可一键替换任意配方）
  - **AI 单张贴图（`_asset_inbox/ai-textures/`，8 张）**：`category_a_alpha/alpha_flame_tongue.png`、`category_a_alpha/alpha_energy_spark.png`、`category_a_alpha/alpha_soft_smoke_puff.png`、`category_b_seamless/seamless_flame_flow.png`、`category_b_seamless/seamless_energy_wisps.png`、`category_c_dissolve/dissolve_organic_burn.png`、`category_c_dissolve/dissolve_crystalline_crack.png`、`category_c_dissolve/dissolve_cloud_erosion.png`
  - **Brackeys 真 CC0（`_asset_inbox/brackeys/extracted/brackeys_vfx_bundle/particles/alpha/`，3 张）**：`dirt_01_a.png`、`smoke_01_a.png`、`spark_01_a.png`

### 2. 下一阶段 `vfx-lab-u6/` 批量验收命令模板
```powershell
# 拿 unity 锁后依次执行（需先完成 4 套 Prefab 组装）
python vfx-lab-u6/Tools/u6_cli.py capture --prefab "Assets/VFXLab/Prefabs/FX_U6_Fireball.prefab"      --times "0.2,0.6,1.2" --cam-pos "2.4,1.5,-3.4" --cam-target "0,0.85,-0.3" --out-dir "Reports/captures/fx_u6_fireball"
python vfx-lab-u6/Tools/u6_cli.py capture --prefab "Assets/VFXLab/Prefabs/FX_U6_IceSpikeBurst.prefab" --times "0.2,0.6,1.2" --cam-pos "0,1.8,-4.4"   --cam-target "0,0.75,0"    --out-dir "Reports/captures/fx_u6_icespike"
python vfx-lab-u6/Tools/u6_cli.py capture --prefab "Assets/VFXLab/Prefabs/FX_U6_ArcSlash.prefab"      --times "0.08,0.20,0.45" --cam-pos "0,2.3,-3.4" --cam-target "0,1.0,0"    --out-dir "Reports/captures/fx_u6_arcslash"
python vfx-lab-u6/Tools/u6_cli.py capture --prefab "Assets/VFXLab/Prefabs/FX_U6_EnergyShield.prefab"  --times "0.2,0.6,1.2" --cam-pos "0,1.7,-4.5"   --cam-target "0,0.8,0"     --out-dir "Reports/captures/fx_u6_shield"
```
