# 第 2 页 4 套进阶 Unity 6 无序列帧特效蓝图与第 1 页英雄贴图升级方案（`RECIPES_BATCH2`）

> **用途**：供下一阶段在 `vfx-lab-u6/` 中一键组装第 2 页 4 套进阶无序列帧 Prefab（`Assets/VFXCore/Batch2/`）、同步升级第 1 页 4 套 Prefab 的英雄主视觉贴图、并接入 8 套 2×2 翻页展厅与高清动态 GIF 验收的施工级技术蓝图。  
> **合规确认**：100% 仅使用本仓自有 **AAA 级 1024×1024 英雄单张贴图**（`_asset_inbox/hero-textures/`）、**程序化贴图**（`_asset_inbox/proc-textures/`）、**AI 单张贴图**（`_asset_inbox/ai-textures/`）与 **Brackeys 真 CC0 单张贴图**（`_asset_inbox/brackeys/`），**零序列帧（Flipbook）**，**零 EULA 素材依赖**。  
> **零错误验证承诺**：文中引用的每一张贴图磁盘路径均已通过自动化脚本逐一校验真实存在；文中引用的每一个 Shader 菜单名与属性名均与 `packages/com.local.vfx-core/Shaders/*.shader` 源码 100% 逐字一致；文中全部 3D Mesh 均对应 `Assets/VFXCore/GeneratedMeshes/VFX_<Type>.asset` 及其 Shuriken 专用的 UNorm8 `Color32` 副本。

---

## 8 套全无序列帧特效展厅矩阵（2×2 翻页画廊全景）

| 展厅页码 | 槽位 | Prefab 名称 | 玩法原型 | 核心视觉元素 | 主元素 LUT / 一键换色 LUT | 循环节拍模式 |
| :---: | :---: | :--- | :--- | :--- | :--- | :--- |
| **第 1 页** | 1-1 | `FX_U6_Fireball` | 投射物（Projectile） | 烈焰（Fire） | `lut_fire.png` / `lut_ice.png` | 持续飞行循环 |
| **第 1 页** | 1-2 | `FX_U6_IceSpikeBurst` | 地面爆发（Burst） | 寒冰（Ice）+ `hero_frost_sigil` | `lut_ice.png` | 瞬发爆发（`1.8s`） |
| **第 1 页** | 1-3 | `FX_U6_ArcSlash` | 近战斩击（Slash） | 雷/火 + `hero_slash_arc_core` + `hero_lightning_core_burst` | `lut_lightning.png` / `lut_fire.png` | 高速斩击循环（`0.9s`） |
| **第 1 页** | 1-4 | `FX_U6_EnergyShield` | 环绕护盾（Shield） | 圣光/冰 + `hero_magic_circle` | `lut_holy.png` / `lut_ice.png` | 持续结界循环 |
| **第 2 页** | 2-1 | **`FX_U6_LightningStrike`** | 天降落雷（Smite/Beam） | 雷霆（Lightning）+ `hero_lightning_core_burst` | `lut_lightning.png` | 爆发循环（`2.4s`） |
| **第 2 页** | 2-2 | **`FX_U6_MagicCircleAura`** | 施法法阵（Aura/Zone） | 圣光/暗影/寒冰 + `hero_magic_circle` | `lut_holy.png` / `lut_shadow.png` / `lut_ice.png` | 持续施法循环（`4.0s`） |
| **第 2 页** | 2-3 | **`FX_U6_MeteorImpact`** | 陨石轰击（Meteor/AoE） | 烈焰/暗影（Fire/Shadow） | `lut_fire.png` / `lut_shadow.png` | 爆发循环（`2.6s`） |
| **第 2 页** | 2-4 | **`FX_U6_PoisonVortex`** | 持续领域（Vortex/DoT） | 剧毒/暗影（Poison/Shadow） | `lut_poison.png` / `lut_shadow.png` | 持续旋涡循环（`4.0s`） |

---

## 总览与 Unity 6 实战施工纪律（第 1 页血泪坑总复盘）

### 第 2 页 4 套特效施工总表

| # | Prefab 名称 | 节拍周期与节奏结构 | 覆盖核心 Shader | 覆盖标准 3D Mesh | 主 / 切换 LUT | 推荐 `u6_cli` 机位与多时刻采样 |
| :-: | :--- | :--- | :--- | :--- | :--- | :--- |
| 5 | **`FX_U6_LightningStrike`** | Burst 循环 `2.4s`（`0~0.20s` 预兆 → `0.20~0.55s` 雷柱爆裂 → `0.55~1.80s` 残弧电烟） | `Ribbon Trail`、`Uber Flow Dissolve`、`Distortion Heat Haze` | `CylinderBeam`、`TwistedRibbon`、`ShockwaveRing` | `lut_lightning.png` | `camPos=(0, 2.3, -5.2)`, `target=(0, 1.4, 0)`, `t=0.14, 0.28, 0.75, 1.35s` |
| 6 | **`FX_U6_MagicCircleAura`** | 持续循环 `4.0s`（`prewarm=true`，双层反向旋转法阵 + 圣光柱 + 螺旋带 + 星芒） | `Uber Flow Dissolve`、`Ribbon Trail` | `CylinderBeam`、`TwistedRibbon`、`ShockwaveRing` | `lut_holy.png`（可切 `lut_shadow.png` / `lut_ice.png`） | `camPos=(0, 2.6, -4.3)`, `target=(0, 0.85, 0)`, `t=0.2, 0.8, 1.6s` |
| 7 | **`FX_U6_MeteorImpact`** | Burst 循环 `2.6s`（`0~0.45s` 斜坠火陨 → `0.45~0.90s` 触地爆燃双波 → `0.90~2.40s` 余焰浓烟） | `Uber Flow Dissolve`、`Ribbon Trail`、`Distortion Heat Haze` | `FlameDome`、`TaperedCone`、`ShockwaveRing` | `lut_fire.png`（可切 `lut_shadow.png`） | `camPos=(2.6, 2.4, -4.8)`, `target=(0, 1.0, 0)`, `t=0.25, 0.52, 0.85, 1.65s` |
| 8 | **`FX_U6_PoisonVortex`** | 持续循环 `4.0s`（`prewarm=true`，沸腾毒池 + 倒置漏斗旋涡 + 双螺旋 + 毒泡烟雾 + 毒气折射） | `Uber Flow Dissolve`、`Ribbon Trail`、`Mesh Fresnel Shield`、`Distortion Heat Haze` | `TaperedCone`（倒置）、`TwistedRibbon`、`ShockwaveRing` | `lut_poison.png`（可切 `lut_shadow.png`） | `camPos=(0, 2.2, -4.6)`, `target=(0, 1.05, 0)`, `t=0.2, 0.8, 1.6s` |

### 英雄贴图（`_asset_inbox/hero-textures/`）导入与使用规范
1. **入库路径**：将 `_asset_inbox/hero-textures/` 下 4 张 1024×1024 Straight-Alpha 成品图（`hero_magic_circle.png`、`hero_frost_sigil.png`、`hero_slash_arc_core.png`、`hero_lightning_core_burst.png`）拷入 `vfx-lab-u6/Assets/VFXCore/Textures/Hero/`，在 `VfxTextureImportRules` 中按 `AlphaParticle` 规则扩展匹配 `/Hero/` 目录：
   - `TextureType = Default`，`sRGBTexture = true`，`alphaIsTransparency = true`，`wrapMode = Clamp`，`mipmapEnabled = true`，`filterMode = Bilinear`，`maxTextureSize = 1024`，`textureCompression = CompressedHQ`（或 `Uncompressed` 保精密符文锐度）。
2. **Shader 采样铁律**：4 张英雄贴图均已做 Straight-Alpha 与 `BorderMax = 0`（四边安全留白 ≥ 107px）验证，使用时务必设 **`_UseMainRAsAlpha = 0`**，且保持 **`_MainScroll = (0, 0, 0, 0)`** 与 **`Custom1.w = 0`**（防止 Clamp 贴图在滚动或 V 偏移时边缘像素被拉伸成方框硬边！）。

### Unity 6 `ParticleSystemRenderer` 实战避坑红线（务必逐条执行）

> 以下两条核心红线与两条配套补充均从 Batch 1（Round 1~3）Unity 6 URP 实机渲染审核中踩坑沉淀，Batch 2 组装脚本（`VfxBatch2Builder`）及 Batch 1 升级必须 100% 遵守：

1. **【红线 1】Mesh 粒子务必关闭 `enableGPUInstancing = false`（并设 `alignment = ParticleSystemRenderSpace.Local`）**：
   - 在 Unity 6 URP 中，自定义 `VFXCore/*` Shader 挂在 `ParticleSystemRenderer`（`RenderMode.Mesh`）上时，若开启 `enableGPUInstancing = true`，Shuriken 的 GPU Instancing 路径会导致自定义顶点流/粒子旋转变换错乱甚至整层不显示。
   - **强制规范**：所有粒子渲染器（尤其是 Mesh 粒子）显式设置 `psr.enableGPUInstancing = false`，Mesh 粒子同时设置 `psr.alignment = ParticleSystemRenderSpace.Local`，走 CPU 批处理确保 100% 精确尊重父级 Tilt/Rotation 及离线 `ParticleSystem.Simulate(t)` 截图。
2. **【红线 2】使用 `Custom1XYZW` 粒子流时必须配置 `UV2` 对齐 `TEXCOORD1`**：
   - 全部 4 个 `VFXCore/*` Shader 都在 `struct Attributes` 中将 `custom1` 声明在 **`TEXCOORD1`**（`float4 custom1 : TEXCOORD1;`），而 `uv` 仅占 `float2 : TEXCOORD0`。
   - Unity 6 Shuriken 默认会对相邻的 `float2` 与 `float4` 做紧凑打包——如果 `SetActiveVertexStreams(...)` 在 `UV` 后直接放 `Custom1XYZW` 而遗漏 `UV2`，Unity 会把 `Custom1.xy` 塞进 `TEXCOORD0.zw`、把 `Custom1.zw` 塞进 `TEXCOORD1.xy`，导致 Shader 读到的 `custom1` 发生 2 通道错位（溶解阈值、畸变乘数、HDR 加成全线失灵）！
   - **强制标准流顺序**（在 `ParticleSystemRenderer.SetActiveVertexStreams` 中严格按序配置）：
     - `VFXCore/Uber Flow Dissolve` / `VFXCore/Ribbon Trail` / `VFXCore/Distortion Heat Haze`：`Position` → `Color` → `UV` → **`UV2`** → `Custom1XYZW`
     - `VFXCore/Mesh Fresnel Shield`（需法线计算 Fresnel 与顶点波纹）：`Position` → `Normal` → `Color` → `UV` → **`UV2`** → `Custom1XYZW`
   - **配套校验**：开启 `_UseCustomStreams = 1` 时，`Custom1.y`（畸变/流纹/折射强度乘数）绝不能留默认值 `0`，未动态驱动时必须设为 Constant `1.0`。
3. **【配套补充 3】Shuriken Mesh 粒子必须使用 UNorm8 `Color32` Mesh 副本**：
   - `VfxMeshBuilders` 生成的 `Assets/VFXCore/GeneratedMeshes/VFX_*.asset` 以 `Float32x4` 存储顶点色，Unity 6 Shuriken `RenderMode.Mesh` 会按 UNorm8 强行读取（将 `1.0f = 0x3F800000` 误读为 `Color32(0, 0, 128, 63)` 品蓝色！）。
   - **强制规范**：凡供 `ParticleSystemRenderer`（`RenderMode.Mesh`）引用的 Mesh，须经 `EnsureColor32MeshCopy()` 导出至 `Assets/VFXCore/Batch2/Meshes/VFX_<Type>_C32.asset`；静态 `MeshFilter/MeshRenderer` 节点可直接引用 `GeneratedMeshes/VFX_<Type>.asset`。
4. **【配套补充 4】闭环柱/锥体与 `VFXCore/Ribbon Trail` 配合规范**：
   - `VFX_CylinderBeam` 与 `VFX_TaperedCone` 的 `U` 轴是 360° 闭环，使用 `VFXCore/Ribbon Trail` 且设 `_SwapUVAxis = 1` 时，`orientedUV.y` 为圆周方向，必须设 **`_EdgeFade = 0.0`**，避免柱身出现纵向暗缝。

---

## 第一部分：第 2 页 4 套进阶无序列帧商业特效多层蓝图

---

## 配方 5：`FX_U6_LightningStrike`（天雷轰击 / 雷柱爆发）

- **形态与节奏**：高能爆发循环型落雷技能（`Duration = 2.40s`, `Looping = true`, `Prewarm = false`），总柱高约 `5.4 m`、地面爆裂覆盖直径约 `3.6 m`。
- **精确视觉节拍时序**：
  - **`0.00 ~ 0.20s`（地面聚电预兆）**：地面 `hero_lightning_core_burst.png` 亮蓝电纹高速顺时针旋转并急速向心收缩（`Scale 1.65 → 0.42`），伴随细微电火花向心汇集，清晰预告落雷落点。
  - **`0.20 ~ 0.55s`（天雷劈落 + 爆裂峰值）**：`t=0.20s` 高空炽白主雷柱（`CylinderBeam`）与包裹蓝紫电浆外晕瞬间贯穿天地；双条 `TwistedRibbon` 锯齿电弧紧贴主柱自上而下疯狂缠绕；地面 `hero_lightning_core_burst.png` 爆裂扩张（`0.45 → 2.65`）与 `ShockwaveRing` 电流冲击波急速扩散；Brackeys `spark_01_a.png` 分叉电弧与拉伸电火花四射；`Distortion Heat Haze` 触发 3-tap 红蓝微色散空间电离震荡。
  - **`0.55 ~ 1.80s`（残余电弧跳动 + 电烟升腾 + 衰减）**：主雷柱在 `0.58s` 前完成撕裂溶解，残留双螺旋电弧分段跳闪至 `0.95s`；地面 `spark_01_a.png` 在 `0.58 ~ 1.45s` 随机低频闪烁跳动；焦黑泛蓝的电击滚烟（`alpha_soft_smoke_puff.png`）在 `0.35 ~ 1.80s` 缓慢翻涌升腾；地面点光由峰值 `8.0` 阶梯抖动衰减归零。
  - **`1.80 ~ 2.40s`（静默收尾缓冲）**：烟缕消散归零，为下一轮 `2.40s` 循环蓄力留白。

### 层级拆分总表（8 层）

| 层级节点 | 承载组件 & Mesh | Shader（混合模式 / Queue） | 激活时段 | 职责定位 |
| :--- | :--- | :--- | :---: | :--- |
| `01_PreSign_GroundCharge` | `ParticleSystem` (Horizontal Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3001`) | `0.00~0.24s` | 地面聚电预兆：`hero_lightning_core_burst` 旋转向心收缩 |
| `02a_MainBolt_CoreBeam` | `ParticleSystem` (Mesh: `VFX_CylinderBeam_C32.asset`) | `VFXCore/Ribbon Trail` (`5/1` Additive / `3005`) | `0.20~0.58s` | 高空直劈主雷柱，超高 HDR 炽白核心 + 纵向速度电纹 |
| `02b_MainBolt_PlasmaSheath` | `ParticleSystem` (Mesh: `VFX_CylinderBeam_C32.asset`) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3003`) | `0.20~0.64s` | 包裹主柱的电浆蓝紫光晕外壳，强化体积与电离感 |
| `03_Coil_HelixArcs` | 2× `ParticleSystem` (Mesh: `VFX_TwistedRibbon_C32.asset`，错相 `180°`) | `VFXCore/Ribbon Trail` (`5/1` Additive / `3006`) | `0.20~0.95s` | 缠绕主雷柱的锯齿电弧丝带，劈落后残余跳动撕裂 |
| `04a_Ground_HeroBurst` | `ParticleSystem` (Horizontal Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3004`) | `0.20~0.80s` | 触地核心爆裂：`hero_lightning_core_burst` 急速张开 + 电蚀消散 |
| `04b_Ground_ShockwaveRing` | `ParticleSystem` (Mesh: `VFX_ShockwaveRing_C32.asset`) + 平面辅环 | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3002`) | `0.21~0.88s` | 地面扩张高压电流冲击波环 |
| `05a_Sparks_ForkedAndPoints` | 2× `ParticleSystem` (Billboard + Stretched Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3007`) | `0.21~1.45s` | 主爆飞溅电火花 + Brackeys `spark_01_a` 残余电弧跳动 |
| `05b_Aftermath_ElectricSmoke` | `ParticleSystem` (Billboard) | `VFXCore/Uber Flow Dissolve` (`5/10` Alpha Blend / `2998`) | `0.35~1.85s` | 雷击焦糊残烟缓慢升腾，提供明暗层次对比 |
| `06_SpaceShock_Distortion` | `ParticleSystem` (Billboard) | `VFXCore/Distortion Heat Haze` (`Transparent+50` / `3050`) | `0.20~0.68s` | 落雷中心空间震荡折射 + 3-tap 电离微色散 |
| `07_Light_LightningFlash` | `Light` (Point, No Shadows) / `ParticleSystem` Lights 模块 | — | `0.20~1.80s` | 触地瞬间高亮电青点光，随残弧颤动衰减 |

### 逐层精确参数与贴图绑定

#### Layer 1：`01_PreSign_GroundCharge`（地面聚电预兆）
- **ParticleSystem**：`Pos = (0, 0.03, 0)`，`Duration = 2.40s, Loop = true`，`Burst = 1 (t = 0.00s)`，`Lifetime = 0.24s`，`Start Speed = 0`，`Start Size = 2.40`，`Size over Lifetime = 1.0 (t=0) → 0.85 (t=0.55) → 0.22 (t=1.0)`（向心收缩），`Rotation over Lifetime Z = +240°/s`，`Color over Lifetime` Alpha `0 → 1.0 (t=0.45) → 0.95 (t=0.88) → 0 (t=1.0)`
- **Renderer**：`HorizontalBillboard`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
- **Shader**：`VFXCore/Uber Flow Dissolve`
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/hero-textures/hero_lightning_core_burst.png`（Tiling `(1, 1)`，`_UseMainRAsAlpha = 0`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_lightning.png`
- **关键参数初值**：
  - `_BaseColor = (0.78, 0.92, 1.0, 1.0)`，`_EmissionIntensity = 2.6`，`_MainScroll = (0, 0, 0, 0)`
  - `_UseDistortion = 0`，`_UseDissolve = 0`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 0.85`
  - `_UseCustomStreams = 1`：`Custom1.x = 0`，`Custom1.y = 1.0`，`Custom1.z = 0.0 (t=0) → +3.2 (t=0.85) → 0 (t=1.0)`（收拢前极亮蓄能），`Custom1.w = 0`
  - `_UseSoftParticles = 0`，`_SrcBlend = 5`，`_DstBlend = 1`，`_Cull = 0`，`_ZWrite = 0`

#### Layer 2：`02a_MainBolt_CoreBeam` & `02b_MainBolt_PlasmaSheath`（高空主雷柱 + 电浆外晕）
1. **`02a_MainBolt_CoreBeam`（炽白主雷柱）**：
   - **ParticleSystem**：`Pos = (0, 0.0, 0)`，`Duration = 2.40s, Loop = true`，`Burst = 1 (t = 0.20s)`，`Lifetime = 0.38s`，`Start Size3D = (0.85, 1.80, 0.85)`（`CylinderBeam` 原高 `3.0m` × `1.80 = 5.4m`，半径 `0.40 × 0.85 = 0.34m`），`Size over Lifetime` Separate Axes：`X/Z = 0.35 (t=0) → 1.25 (t=0.12) → 0.88 (t=0.55) → 0.15 (t=1.0)`（瞬间粗暴劈下后迅速收细撕裂），`Y = 1.0` Constant
   - **Mesh & Renderer**：`Assets/VFXCore/Batch2/Meshes/VFX_CylinderBeam_C32.asset`（源自 `Assets/VFXCore/GeneratedMeshes/VFX_CylinderBeam.asset`），`RenderMode = Mesh`，`alignment = Local`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - **Shader**：`VFXCore/Ribbon Trail`
   - **贴图绑定**：
     - `_MainTex`：`_asset_inbox/proc-textures/seamless/noise_streak_vertical.png`（Tiling `(1.0, 2.2)`，`_UseMainRAsAlpha = 1`）
     - `_DistortTex`：`_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（Tiling `(1.5, 2.0)`）
     - `_DissolveTex`：`_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`（Tiling `(1.6, 2.0)`）
     - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_lightning.png`
   - **关键参数初值**：
     - `_BaseColor = (1.0, 1.0, 1.0, 1.0)`，`_EmissionIntensity = 7.5`（超高 HDR 炽白雷核）
     - **`_SwapUVAxis = 1`**（将柱体高度 `V` 映射为 `orientedUV.x`），**`_FlipTrailDir = 1`**（使柱底接地 `V=0` 为 `x=1`、高空 `V=1` 为 `x=0`，配合 `_MainScroll.x > 0` 实现自高空向地面急速劈落）
     - `_MainScroll = (4.8, 0.6, 0, 0)`
     - `_UseDistortion = 1`，`_DistortScroll = (3.6, -1.2, 0, 0)`，`_DistortStrength = 0.14`（制造狂暴锯齿折线感）
     - `_HeadFade = 0.04`，`_TailFade = 0.22`，**`_EdgeFade = 0.0`**（闭环柱禁侧边羽化防接缝）
     - `_UseDissolve = 1`，`_DissolveScroll = (3.0, 0.4, 0, 0)`，`_DissolveAmount = 0.05`，`_TailDissolveStrength = 0.55`，`_TailDissolvePower = 1.6`，`_DissolveSoftness = 0.06`，`_EdgeWidth = 0.10`，`_EdgeColor = (2.4, 3.6, 7.5, 1.0)`
     - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 0.42`（压低幂次冲入纯炽白-电青段）
     - `_UseSoftParticles = 1`，`_SoftParticleFade = 0.30`，`_SrcBlend = 5`，`_DstBlend = 1`，`_Cull = 0`，`_ZWrite = 0`
     - **`_UseCustomStreams = 1`**：`Custom1.x`（溶解）`0.0 (t=0..0.38) → 1.0 (t=1.0)`；`Custom1.y`（畸变乘数）`0.7 (t=0) → 1.8 (t=1.0)`（消散时扭曲剧烈撕裂）；`Custom1.z`（发光脉冲）`+5.5 (t=0) → +1.0 (t=0.25) → +3.5 (t=0.42) → 0.0 (t=0.75)`（二次频闪感）；`Custom1.w = 0`。
2. **`02b_MainBolt_PlasmaSheath`（电浆蓝紫外晕柱）**：
   - **ParticleSystem**：`Pos = (0, 0, 0)`，`Burst = 1 (t = 0.20s)`，`Lifetime = 0.44s`，`Start Size3D = (1.35, 1.85, 1.35)`，`Size over Lifetime` X/Z：`0.6 → 1.25 → 0.7`
   - **Mesh & Renderer**：`VFX_CylinderBeam_C32.asset`，`alignment = Local`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - **Shader**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
   - **贴图绑定**：`_MainTex` = `_asset_inbox/ai-textures/category_b_seamless/seamless_energy_wisps.png`（Tiling `(2.2, 2.0)`, `_UseMainRAsAlpha = 1`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（`_DistortStrength = 0.11`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_organic_burn.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_lightning.png`
   - **关键参数**：`_EmissionIntensity = 3.2`，`_MainScroll = (0.4, 3.4, 0, 0)`，`_DissolveAmount = 0.28`，`_DissolveSoftness = 0.14`，`_EdgeWidth = 0.08`，`_EdgeColor = (1.6, 2.5, 6.0, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 1.15`，`_UseSoftParticles = 1, _SoftParticleFade = 0.4`，`_UseCustomStreams = 1`（`Custom1.x`: `0 → 0.95`，`Custom1.y = 1.0`，`Custom1.z`: `+2.0 → 0`，`Custom1.w = 0`）。

#### Layer 3：`03_Coil_HelixArcs`（缠绕锯齿电弧双螺旋）
- **布局**：2 个子发射器 `HelixArc_A`（`Rot.y = 0°`）与 `HelixArc_B`（`Rot.y = 180°`, 延迟 `0.03s`），`Pos = (0, 0.05, 0)`，`Burst = 1 (t = 0.20s / 0.23s)`，`Lifetime = 0.72s`，`Start Size3D = (1.35, 2.20, 1.35)`（高 `2.2 × 2.2 = 4.84m` 缠绕主雷柱），`Rotation over Lifetime Y = +210°/s`
- **Mesh & Renderer**：`Assets/VFXCore/Batch2/Meshes/VFX_TwistedRibbon_C32.asset`（源自 `Assets/VFXCore/GeneratedMeshes/VFX_TwistedRibbon.asset`），`alignment = Local`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
- **Shader**：`VFXCore/Ribbon Trail`（Additive `5/1`）
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/ai-textures/category_b_seamless/seamless_energy_wisps.png`（Tiling `(3.0, 1.0)`，`_UseMainRAsAlpha = 1`）
  - `_DistortTex`：`_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（Tiling `(2.4, 1.2)`）
  - `_DissolveTex`：`_asset_inbox/proc-textures/masks/dissolve_crystalline_ice.png`（棱角锯齿感极佳，Tiling `(2.8, 1.0)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_lightning.png`
- **关键参数**：`_EmissionIntensity = 4.8`，`_SwapUVAxis = 0`，`_FlipTrailDir = 0`，`_MainScroll = (4.2, 0.0, 0, 0)`，`_UseDistortion = 1, _DistortScroll = (3.2, 0.8, 0, 0), _DistortStrength = 0.16`，`_HeadFade = 0.10, _TailFade = 0.22, _EdgeFade = 0.16`，`_UseDissolve = 1, _DissolveAmount = 0.12, _TailDissolveStrength = 0.70, _TailDissolvePower = 1.4, _DissolveSoftness = 0.04, _EdgeWidth = 0.10, _EdgeColor = (2.8, 4.0, 8.0, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.65`，`_UseCustomStreams = 1`（`Custom1.x`: `0 (t=0..0.35) → 0.55 (t=0.6) → 1.0 (t=1.0)`，`Custom1.y`: `1.2 → 2.0`，`Custom1.z`: 脉冲波 `+3.0 → 0 → +2.4 → 0` 制造残弧跳闪，`Custom1.w = 0`）。

#### Layer 4：`04a_Ground_HeroBurst` & `04b_Ground_ShockwaveRing`（地面爆裂核心 + 电流冲击波）
1. **`04a_Ground_HeroBurst`（地面雷爆主视觉核）**：
   - **ParticleSystem**：`Pos = (0, 0.045, 0)`，`Burst = 1 (t = 0.20s)`，`Lifetime = 0.60s`，`Start Size = 3.20`，`Size over Lifetime = 0.28 (t=0) → 1.05 (t=0.16) → 1.18 (t=1.0)`，`Rotation over Lifetime Z = -18°/s`
   - **Renderer**：`HorizontalBillboard`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - **Shader**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
   - **贴图绑定**：`_MainTex` = `_asset_inbox/hero-textures/hero_lightning_core_burst.png`（`_UseMainRAsAlpha = 0`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_crystalline_crack.png`（Tiling `(1.8, 1.8)`），`_LutTex` = `_asset_inbox/proc-textures/luts/lut_lightning.png`
   - **关键参数**：`_BaseColor = (1.0, 1.0, 1.0, 1.0)`，`_EmissionIntensity = 5.4`，`_MainScroll = (0, 0, 0, 0)`，`_UseDistortion = 0`，`_UseDissolve = 1, _DissolveScroll = (0, 0, 0, 0), _DissolveAmount = 0.0, _DissolveSoftness = 0.05, _EdgeWidth = 0.11, _EdgeColor = (2.6, 4.2, 8.0, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.58`，`_UseCustomStreams = 1`（`Custom1.x`: `0 (t=0..0.32) → 1.0 (t=1.0)`，`Custom1.y = 1.0`，`Custom1.z`: `+4.0 (t=0) → 0 (t=0.28) → +1.8 (t=0.45) → 0 (t=0.8)`，`Custom1.w = 0`）。
2. **`04b_Ground_ShockwaveRing`（3D 电流冲击波环）**：
   - **ParticleSystem**：`Pos = (0, 0.05, 0)`，`Burst = 1 (t = 0.21s)`，`Lifetime = 0.66s`，`Start Size = 1.0`，`Size over Lifetime = 0.45 (t=0) → 2.40 (t=0.35) → 3.30 (t=1.0)`
   - **Mesh & Renderer**：`Assets/VFXCore/Batch2/Meshes/VFX_ShockwaveRing_C32.asset`（源自 `Assets/VFXCore/GeneratedMeshes/VFX_ShockwaveRing.asset`），`alignment = Local`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - **Shader**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
   - **贴图绑定**：`_MainTex` = `_asset_inbox/proc-textures/seamless/noise_voronoi_cracks.png`（Tiling `(5.0, 1.0)`, `_UseMainRAsAlpha = 1`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（`_DistortStrength = 0.05`），`_DissolveTex` = `_asset_inbox/proc-textures/masks/dissolve_crystalline_ice.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_lightning.png`
   - **关键参数**：`_EmissionIntensity = 4.2`，`_MainScroll = (0.35, -1.6, 0, 0)`，`_DissolveSoftness = 0.06, _EdgeWidth = 0.12, _EdgeColor = (1.8, 3.4, 7.2, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.72`，`_UseCustomStreams = 1`（`Custom1.x`: `0 → 0.98`，`Custom1.y = 1.0`，`Custom1.z`: `+2.5 → 0`，`Custom1.w = 0`）。

#### Layer 5：`05a_Sparks_ForkedAndPoints` & `05b_Aftermath_ElectricSmoke`（电弧粒子 + 残烟）
1. **`05a_1_ForkedArcs`（Brackeys 分叉电弧爆发 + 残余跳闪）**：
   - **ParticleSystem**：Shape = `Cylinder`（半径 `0.65`, 高度 `2.4`, 位于 `(0, 1.2, 0)`），`Bursts`：`t=0.21s` 爆 `14` 颗 + `t=0.58s` 残弧 `5` 颗 + `t=0.88s` 残弧 `4` 颗 + `t=1.22s` 残弧 `3` 颗，`Lifetime = 0.10~0.24s`，`Start Speed = 0.2~0.8`，`Start Size = 0.55~1.25`，`Start Rotation = 0~360°`，Billboard，`enableGPUInstancing = false`
   - **Shader**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/brackeys/extracted/brackeys_vfx_bundle/particles/alpha/spark_01_a.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0, _UseDissolve = 0`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_lightning.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.55`），`_EmissionIntensity = 5.5`。
2. **`05a_2_FlyingSparks`（高速放射拉伸火花）**：
   - **ParticleSystem**：Shape = `Hemisphere`（半径 `0.45`, 位于 `(0, 0.15, 0)`），`Burst = 42 (t = 0.21s)`，`Lifetime = 0.35~0.85s`，`Start Speed = 4.2~8.8`，`Gravity Modifier = 1.2`，`Start Size = 0.06~0.14`，Renderer = `Stretched Billboard (Velocity Scale = 0.08, Length Scale = 1.9)`，`enableGPUInstancing = false`
   - **Shader**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/masks/mask_radial_sharp_core.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0, _UseDissolve = 0`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_lightning.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.45`），`_EmissionIntensity = 6.0`。
3. **`05b_Aftermath_ElectricSmoke`（焦糊电烟升腾）**：
   - **ParticleSystem**：Shape = `Circle`（半径 `0.95`, 位于 `(0, 0.12, 0)`），`Bursts`：`t=0.35s` 发射 `14` 颗 + `t=0.65s` 发射 `8` 颗，`Lifetime = 0.95~1.25s`，`Start Speed = 0.45~1.15`（沿 `+Y` 上升），`Start Size = 0.95~1.65`，`Size over Lifetime = 0.65 → 1.75`，`Color over Lifetime` Alpha `0 → 0.56 (t=0.22) → 0`，Billboard，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - **Shader**：`VFXCore/Uber Flow Dissolve`（Alpha Blend `5/10`），`_MainTex` = `_asset_inbox/ai-textures/category_a_alpha/alpha_soft_smoke_puff.png`（`_UseMainRAsAlpha = 0`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_fbm_cloud.png`（`_DistortStrength = 0.035`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_cloud_erosion.png`，`_BaseColor = (0.16, 0.20, 0.30, 0.72)`，`_EmissionIntensity = 0.85`，`_UseLut = 0`，`_EdgeWidth = 0.05`，`_EdgeColor = (0.85, 1.85, 4.2, 1.0)`（残烟初生带淡淡电弧余边），`_UseSoftParticles = 1, _SoftParticleFade = 0.75`，`_UseCustomStreams = 1`（`Custom1.x`: `0.05 → 0.94`，`Custom1.y = 1.0`，`Custom1.z = 0`，`Custom1.w = 0`）。

#### Layer 6 & Layer 7：`06_SpaceShock_Distortion` & `07_Light_LightningFlash`
- **`06_SpaceShock_Distortion`**：
  - `ParticleSystem`：`Pos = (0, 0.95, 0)`，`Burst = 1 (t = 0.20s)`，`Lifetime = 0.46s`，`Start Size = 3.6`，`Size over Lifetime = 0.4 → 1.35`，Billboard，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
  - Shader：`VFXCore/Distortion Heat Haze`
  - `_DistortTex` = `_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（`_IsNormalMap = 0`, Tiling `(1.8, 1.8)`），`_DistortScroll = (0.0, 1.4, -0.6, 0.9)`，`_DistortStrength = 0.052`
  - `_MaskTex` = `_asset_inbox/proc-textures/masks/mask_shockwave_ring.png`（`_UseMaskRAsAlpha = 0`），`_UseRadialMask = 1, _RadialSoftness = 0.45, _MaskPower = 1.1`，`_DepthAwareDistortion = 1, _SoftParticleFade = 0.35`，`_TintColor = (0.82, 0.94, 1.25, 1.0), _TintAmount = 0.05`，**`_ChromaticAberration = 0.008`**
  - `_UseCustomStreams = 1`：`Custom1.x`: `1.0 (t=0..0.25) → 0.0 (t=1.0)`，`Custom1.y`: `1.2 → 0.3`，`Custom1.w = 0`。
- **`07_Light_LightningFlash`**：
  - `Light`：`Type = Point`，`Pos = (0, 1.10, 0)`，`Color = #7CCBFF`，`Intensity = 5.5`（推荐挂 1 个单发无渲染粒子 `Lights` 模块配强度曲线：`0 (t<0.20) → 8.0 (t=0.22) → 2.4 (t=0.55) → 3.6 (t=0.62) → 0.0 (t=1.75)`，保证 `u6_cli` 离线截图下亮度严格贴合节拍！），`Range = 7.5`，`Shadows = None`。

### 多时刻预期视觉验收特征
- **`t = 0.14s`（聚电预兆期）**：地面可见清晰收缩中的 `hero_lightning_core_burst.png` 蓝白电纹，尚未劈柱，悬念感拉满。
- **`t = 0.28s`（天雷轰击峰值）**：炽白 `CylinderBeam` 主雷柱顶天立地，双螺旋 `TwistedRibbon` 狂暴缠绕，地面英雄爆裂核与 3D 电流波环全力扩张，Brackeys `spark_01_a` 锯齿电弧与拉伸火花四散，背景在中心呈现微色散电离折射。
- **`t = 0.75s`（残弧跳闪与电烟期）**：主雷柱已撕裂消散，地面残余锯齿电弧零星跳动，暗蓝焦糊电烟自雷坑缓缓升起。
- **`t = 1.35s`（衰减尾声）**：仅余零星残弧微闪与稀薄淡烟随 `dissolve_cloud_erosion.png` 自然消解，点光趋近归零。

---

## 配方 6：`FX_U6_MagicCircleAura`（高精符文魔法阵光环 — 持续循环型）

- **形态与节奏**：持续循环型高端施法领域（`Duration = 4.0s, Looping = true, Prewarm = true`），法阵直径约 `3.6 m`，能量柱高度约 `3.2 m`。充分利用 1024×1024 `hero_magic_circle.png` 的极致几何符文精度，通过 **「主副双层反向旋转视差 + 半透明上升能量柱 + 双螺旋星轨丝带 + 上浮星芒光尘」** 打造压迫感与华丽度并存的商业级领域特效。
- **一键元素换色方案**：所有主要材质统一启用 `_UseLut = 1` 并按亮度映射到 256×4 LUT，只需批量替换 `_LutTex` 与 `_EdgeColor` / 点光色即可秒切 3 大主题：
  - **默认圣光黄金阵**：`_asset_inbox/proc-textures/luts/lut_holy.png`，点光 `#FFCC55`
  - **暗影虚空法阵**：`_asset_inbox/proc-textures/luts/lut_shadow.png`，点光 `#A855F7`
  - **极寒冰霜圣域**：`_asset_inbox/proc-textures/luts/lut_ice.png`，点光 `#5CE1FF`

### 层级拆分总表（7 层）

| 层级节点 | 承载组件 & Mesh | Shader（混合模式 / Queue） | 职责定位 |
| :--- | :--- | :--- | :--- |
| `01_Base_HeroMagicCircle` | `ParticleSystem` (Horizontal Billboard，单发常驻旋转) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3001`) | 底层主法阵：`hero_magic_circle.png` 顺时针慢旋 + HDR 呼吸脉冲 |
| `02_Float_SubMagicCircle` | `ParticleSystem` (Horizontal Billboard，单发常驻反旋) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3003`) | 悬浮副法阵：`y=0.18`、缩放 `0.72×`、逆时针反旋制造强烈立体层次 |
| `03_Outer_SacredPillar` | `MeshFilter/MeshRenderer` (`VFX_CylinderBeam.asset`) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3002`) | 外围半透明圣光能量柱，`noise_streak_vertical` 向上流淌 + 上下羽化 |
| `04_Orbit_DualRibbons` | 2× `ParticleSystem` (Mesh: `VFX_TwistedRibbon_C32.asset`，错相 `180°`) | `VFXCore/Ribbon Trail` (`5/1` Additive / `3004`) | 环绕法阵外沿盘旋上升的双能量丝带 |
| `05_Ground_OuterPulseRing` | `MeshFilter/MeshRenderer` (`VFX_ShockwaveRing.asset`) + 平面脉冲环 | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3000`) | 贴地外圈能量护环与周期扩散光波 |
| `06a_Rising_StarMotes` | `ParticleSystem` (Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3006`) | 上浮星芒光尘（`alpha_energy_spark.png`） |
| `06b_Rising_RuneSparks` | `ParticleSystem` (Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3007`) | 细密高能符文火花点（`mask_radial_sharp_core.png`） |
| `07_Light_ArcaneCore` | `Light` (Point, No Shadows) | — | 温暖圣光 / 奥术氛围点光 |

### 逐层精确参数与贴图绑定

#### Layer 1：`01_Base_HeroMagicCircle`（底层旋转主法阵）
- **ParticleSystem**：`Pos = (0, 0.03, 0)`，`Duration = 4.0s, Loop = true, Prewarm = true`，`Rate = 0.25/s` + `Burst = 1 (t=0)`，`Lifetime = 4.0s`（单颗无缝循环，避免双帧叠加），`Start Speed = 0`，`Start Size = 3.60`，`Rotation over Lifetime Z = +16°/s`（慢速顺时针旋转）
- **Renderer**：`HorizontalBillboard`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
- **Shader**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/hero-textures/hero_magic_circle.png`（Tiling `(1, 1)`，`_UseMainRAsAlpha = 0`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_holy.png`（一键换色：`lut_shadow.png` / `lut_ice.png`）
- **关键参数初值**：
  - `_BaseColor = (1.0, 0.96, 0.88, 0.95)`，`_EmissionIntensity = 2.6`，`_MainScroll = (0, 0, 0, 0)`
  - `_UseDistortion = 0`，`_UseDissolve = 0`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 0.82`（保留精密符文金白层次与中心高光）
  - **`_UseCustomStreams = 1`**：`Custom1.x = 0`，`Custom1.y = 1.0`，`Custom1.z`（HDR 脉冲呼吸）：正弦曲线 `0.0 (t=0) → +1.35 (t=0.25) → 0.0 (t=0.50) → +1.35 (t=0.75) → 0.0 (t=1.0)`，`Custom1.w = 0`
  - `_UseSoftParticles = 0`，`_SrcBlend = 5`，`_DstBlend = 1`，`_Cull = 0`，`_ZWrite = 0`

#### Layer 2：`02_Float_SubMagicCircle`（悬浮反向副法阵）
- **ParticleSystem**：**`Pos = (0, 0.18, 0)`**（微抬高 `0.18m`），`Duration = 4.0s, Loop = true, Prewarm = true`，`Rate = 0.25/s` + `Burst = 1 (t=0)`，`Lifetime = 4.0s`，`Start Speed = 0`，**`Start Size = 2.59`**（精确为底层 `3.60 × 0.72`），**`Rotation over Lifetime Z = -28°/s`**（反向逆时针旋转，与主阵形成强烈立体视差！）
- **Renderer**：`HorizontalBillboard`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
- **Shader**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/hero-textures/hero_magic_circle.png`（Tiling `(1, 1)`，`_UseMainRAsAlpha = 0`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_holy.png`
- **关键参数初值**：
  - `_BaseColor = (1.0, 0.98, 0.90, 0.78)`，`_EmissionIntensity = 3.2`，`_MainScroll = (0, 0, 0, 0)`
  - `_UseDistortion = 0`，`_UseDissolve = 0`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 0.65`（较底层略偏亮白，突出悬浮前景感）
  - **`_UseCustomStreams = 1`**：`Custom1.x = 0`，`Custom1.y = 1.0`，`Custom1.z`（反相呼吸脉冲）：`+1.2 (t=0) → 0.0 (t=0.25) → +1.2 (t=0.50) → 0.0 (t=0.75) → +1.2 (t=1.0)`，`Custom1.w = 0`
  - `_UseSoftParticles = 0`，`_SrcBlend = 5`，`_DstBlend = 1`，`_Cull = 0`，`_ZWrite = 0`

#### Layer 3：`03_Outer_SacredPillar`（外围半透明圣光能量柱）
- **Transform**：`Pos = (0, 0.0, 0)`，`Rot = (0, 0, 0)`，`Scale = (3.85, 1.08, 3.85)`（`CylinderBeam` 半径 `0.40 × 3.85 = 1.54m`，高 `3.0 × 1.08 = 3.24m`，精准环抱法阵主圆周；其顶点色自带上下 `0.12` 平滑 Alpha 羽化）
- **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_CylinderBeam.asset`（静态 `MeshFilter/MeshRenderer`）
- **Shader**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/proc-textures/seamless/noise_streak_vertical.png`（Tiling `(3.5, 1.2)`，`_UseMainRAsAlpha = 1`）
  - `_DistortTex`：`_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（Tiling `(2.5, 1.5)`）
  - `_DissolveTex`：`_asset_inbox/ai-textures/category_c_dissolve/dissolve_cloud_erosion.png`（Tiling `(2.5, 1.2)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_holy.png`
- **关键参数初值**：
  - `_BaseColor = (1.0, 0.94, 0.80, 0.34)`（保持清透半透明，绝不遮挡法阵主体！），`_EmissionIntensity = 1.85`
  - `_MainScroll = (0.06, -0.58, 0, 0)`（负 V 速度使光柱拉丝纹理稳健向上流淌）
  - `_UseDistortion = 1`，`_DistortScroll = (-0.12, -0.42, 0, 0)`，`_DistortStrength = 0.045`，`_DistortAffectDissolve = 0.4`
  - `_UseDissolve = 1`，`_DissolveScroll = (0.04, -0.35, 0, 0)`，`_DissolveAmount = 0.36`（镂空形成束状流光帘），`_DissolveSoftness = 0.22`，`_EdgeWidth = 0.06`，`_EdgeColor = (3.0, 2.2, 0.75, 1.0)`
  - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 1.05`
  - `_UseCustomStreams = 0`，`_UseSoftParticles = 1`，`_SoftParticleFade = 0.55`，`_SrcBlend = 5`，`_DstBlend = 1`，`_Cull = 0`，`_ZWrite = 0`

#### Layer 4：`04_Orbit_DualRibbons`（环绕盘旋上升双丝带）
- **布局**：2 条同配置子节点 `OrbitRibbon_A`（`Rot.y = 0°`）与 `OrbitRibbon_B`（`Rot.y = 180°`），`Pos = (0, 0.08, 0)`，`Duration = 4.0s, Loop = true, Prewarm = true`，`Lifetime = 4.0s`，`Start Size3D = (2.95, 1.15, 2.95)`（底半径 `0.55 × 2.95 = 1.62m`，盘旋升至高 `2.53m`），`Rotation over Lifetime Y = +36°/s`
- **Mesh & Renderer**：`Assets/VFXCore/Batch2/Meshes/VFX_TwistedRibbon_C32.asset`（源自 `Assets/VFXCore/GeneratedMeshes/VFX_TwistedRibbon.asset`），`alignment = Local`，`enableGPUInstancing = false`
- **Shader**：`VFXCore/Ribbon Trail`（Additive `5/1`）
- **贴图绑定**：
  - `_MainTex`：`_asset_inbox/ai-textures/category_b_seamless/seamless_energy_wisps.png`（Tiling `(3.2, 1.0)`，`_UseMainRAsAlpha = 1`）
  - `_DistortTex`：`_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（Tiling `(2.2, 1.0)`）
  - `_DissolveTex`：`_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`（Tiling `(2.4, 1.0)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_holy.png`
- **关键参数**：`_BaseColor = (1.0, 0.96, 0.86, 0.88)`，`_EmissionIntensity = 2.6`，`_SwapUVAxis = 0`，`_FlipTrailDir = 0`，`_MainScroll = (-1.15, 0.0, 0, 0)`（沿丝带向上盘旋流动），`_UseDistortion = 1, _DistortScroll = (-0.75, 0.25, 0, 0), _DistortStrength = 0.05`，`_HeadFade = 0.16, _TailFade = 0.22, _EdgeFade = 0.24`，`_UseDissolve = 1, _DissolveScroll = (-0.85, 0, 0, 0), _DissolveAmount = 0.14, _TailDissolveStrength = 0.45, _TailDissolvePower = 1.7, _DissolveSoftness = 0.14, _EdgeWidth = 0.07, _EdgeColor = (3.4, 2.4, 0.80, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.85`，`_UseSoftParticles = 1, _SoftParticleFade = 0.35`，`_UseCustomStreams = 0`。

#### Layer 5：`05_Ground_OuterPulseRing`（贴地外圈法阵护环 + 周期脉冲波）
1. **`05a_Outer_RingMesh`**：静态 `MeshFilter/MeshRenderer`（`Assets/VFXCore/GeneratedMeshes/VFX_ShockwaveRing.asset`），`Pos = (0, 0.02, 0)`, `Scale = (1.82, 0.75, 1.82)`；`VFXCore/Uber Flow Dissolve`（Additive `5/1`）；`_MainTex` = `_asset_inbox/proc-textures/seamless/noise_voronoi_cells.png`（Tiling `(7.0, 1.0)`, `_UseMainRAsAlpha = 1`），`_MainScroll = (0.14, -0.30, 0, 0)`，`_UseDistortion = 0`，`_UseDissolve = 0`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_holy.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4`），`_BaseColor = (1.0, 0.95, 0.85, 0.55)`，`_EmissionIntensity = 1.65`。
2. **`05b_Outer_PulseQuad`**：Horizontal Billboard `ParticleSystem`，`Pos = (0, 0.035, 0)`，`Rate = 0.75/s`，`Lifetime = 1.45s`，`Start Size = 3.25`，`Size over Lifetime = 0.85 → 1.38`，`Color over Lifetime` Alpha `0 → 0.62 → 0`，`enableGPUInstancing = false`；`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/masks/mask_shockwave_ring.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0, _UseDissolve = 0`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_holy.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4`），`_EmissionIntensity = 2.0`。

#### Layer 6 & Layer 7：`06a / 06b`（星芒光尘 + 符文火花）& `07_Light_ArcaneCore`
1. **`06a_Rising_StarMotes`（上浮星芒光尘）**：
   - `ParticleSystem`：Shape = `Circle`（半径 `1.58`, `Radius Thickness = 0.55`, `Pos = (0, 0.12, 0)`, `Rot = (-90, 0, 0)`），`Rate = 22/s`，`Lifetime = 1.4~2.2s`，`Start Speed = 0.65~1.25`，`Velocity over Lifetime Orbital Y = 0.55`（微弱盘旋上浮），`Start Size = 0.16~0.34`，`Color over Lifetime` Alpha `0 → 1.0 → 0`，Billboard，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/ai-textures/category_a_alpha/alpha_energy_spark.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0, _UseDissolve = 0`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_holy.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.65`），`_EmissionIntensity = 3.2`，`_UseCustomStreams = 1`（`Custom1.x = 0, Custom1.y = 1.0, Custom1.z` 正弦闪烁 `0 → +1.8 → 0, Custom1.w = 0`）。
2. **`06b_Rising_RuneSparks`（细密符文火花）**：
   - `ParticleSystem`：Shape = `Circle`（半径 `1.45`, `Radius Thickness = 0.85`, `Pos = (0, 0.08, 0)`, `Rot = (-90, 0, 0)`），`Rate = 38/s`，`Lifetime = 1.1~1.9s`，`Start Speed = 0.9~1.7`，`Noise (Strength = 0.35, Freq = 1.2)`，`Start Size = 0.05~0.11`，Billboard，`enableGPUInstancing = false`
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/masks/mask_radial_sharp_core.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0, _UseDissolve = 0`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_holy.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.48`），`_EmissionIntensity = 4.2`。
3. **`07_Light_ArcaneCore`**：
   - `Light`：`Type = Point`，`Pos = (0, 0.85, 0)`，`Color = #FFCC55`（暗影切 `#A855F7`、寒冰切 `#5CE1FF`），`Intensity = 3.4`，`Range = 5.8`，`Shadows = None`。

### 多时刻预期视觉验收特征
- **`t = 0.2s`**：Prewarm 态下双层八芒符文法阵清晰锐利、彼此反旋错落出立体纵深；半透明圣光能量柱柔和包裹外圈且贴地自然羽化；双螺旋丝带清晰可见。
- **`t = 0.8s`**：底层与悬浮副法阵相对旋转错位约 `26°`，脉冲呼吸亮度交替起伏；光柱竖向流纹持续上涌，星芒与细密火花在法阵中上空均匀漂浮。
- **`t = 1.6s`**：外圈周期扩散波环无缝衔接，整体呈现稳定华丽的 AAA 级持续施法领域感，无任何 Clamp 边缘方框或过曝死白。

---

## 配方 7：`FX_U6_MeteorImpact`（烈焰 / 暗影陨石冲击波）

- **形态与节奏**：史诗级大招爆发循环特效（`Duration = 2.60s, Looping = true, Prewarm = false`），呈现高空斜坠火陨 → 触地双层爆炸冲击波 + 上冲熔岩火柱 + 火星碎屑飞溅 → 地面余焰灼烧与浓厚滚烟升散的完整三幕式演出。
- **精确视觉节拍时序**：
  - **`0.00 ~ 0.45s`（高空斜向坠落）**：炽热陨石核（`FlameDome`）与锥形曳尾流焰（`TaperedCone`）自高空 `(-2.2, 4.2, 1.4)` 以 `60°` 俯角高速砸向原点 `(0, 0.10, 0)`，沿途甩出燃烧焰舌与火星。
  - **`0.45 ~ 0.90s`（触地剧烈爆燃）**：`t=0.45s` 陨石触地消隐并瞬发四重爆发——内层高速烈焰 `ShockwaveRing`、外层 `Distortion Heat Haze` 空间冲击折射波、中心上冲熔岩火柱（`FlameDome` + `TaperedCone` 高速溶解翻涌）、以及大量拉伸火星与 Brackeys `dirt_01_a.png` 焦黑碎石块抛射飞溅！
  - **`0.90 ~ 2.40s`（余焰灼烧与浓厚滚烟）**：熔岩火柱按 `dissolve_organic_burn.png` 撕裂收束，地面 `alpha_flame_tongue.png` 余焰持续灼烧至 `2.10s`；大片浓厚暗灰滚烟（`alpha_soft_smoke_puff.png` + `noise_fbm_cloud.png`）自弹坑翻涌升散至 `2.45s`。
  - **`2.40 ~ 2.60s`（循环重置缓冲）**。
- **一键暗影灾陨换色**：将以下所有 `_LutTex` 从 `lut_fire.png` 切换为 **`_asset_inbox/proc-textures/luts/lut_shadow.png`**、`_EdgeColor` 切为紫红高光 `(3.6, 0.65, 5.8, 1.0)`、点光切 `#9333EA`，即可零结构改动变身暗影陨石！

### 层级拆分总表（8 层）

| 层级节点 | 承载组件 & Mesh | Shader（混合模式 / Queue） | 激活时段 | 职责定位 |
| :--- | :--- | :--- | :---: | :--- |
| `01a_Meteor_FallingCore` | `ParticleSystem` (Mesh: `VFX_FlameDome_C32.asset`) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3005`) | `0.00~0.46s` | 高空斜坠炽热陨石火球核心 |
| `01b_Meteor_DescentTrail` | `ParticleSystem` (Mesh: `VFX_TaperedCone_C32.asset`) + 伴生焰舌 | `VFXCore/Ribbon Trail` (`5/1` Additive / `3004`) | `0.00~0.52s` | 陨石高空高速俯冲的烈焰长尾与脱落火舌 |
| `02a_Impact_FlameWave` | `ParticleSystem` (Mesh: `VFX_ShockwaveRing_C32.asset`) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3003`) | `0.45~1.05s` | 触地内层急速扩张的烈焰冲击波环 |
| `02b_Impact_SpaceShockDistort` | `ParticleSystem` (Horizontal Billboard / `VFX_ShockwaveRing_C32`) | `VFXCore/Distortion Heat Haze` (`Transparent+50` / `3050`) | `0.46~1.00s` | 外层空间冲击折射波 + 3-tap 热浪微色散 |
| `03_Impact_LavaPillar` | 2× `ParticleSystem` (Mesh: `VFX_FlameDome_C32` + `VFX_TaperedCone_C32`) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3006`) | `0.45~1.35s` | 触地中心上冲熔岩火冠与高速翻涌溶解火柱 |
| `04a_Impact_BlazingEmbers` | `ParticleSystem` (Stretched Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3007`) | `0.45~1.55s` | 爆裂四散的炽热拉伸火星 |
| `04b_Impact_CharredDebris` | `ParticleSystem` (Billboard，带重力抛物线) | `VFXCore/Uber Flow Dissolve` (`5/10` Alpha Blend / `2999`) | `0.45~1.50s` | 炸飞的焦黑岩石碎屑（Brackeys `dirt_01_a.png`） |
| `05a_Aftermath_ResidualFlames` | `ParticleSystem` (Billboard) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3002`) | `0.55~2.15s` | 弹坑地面余焰灼烧舔舐 |
| `05b_Aftermath_RollingSmoke` | `ParticleSystem` (Billboard) | `VFXCore/Uber Flow Dissolve` (`5/10` Alpha Blend / `2997`) | `0.55~2.48s` | 触地后浓厚暗灰滚烟缓慢翻涌升散 |
| `06_Light_MeteorImpact` | `Light` (Point, No Shadows) / `ParticleSystem` Lights 模块 | — | `0.00~2.20s` | 坠落预照 + 触地爆亮暖橙点光（暗影模式切深紫） |

### 逐层精确参数与贴图绑定

#### Layer 1：`01a_Meteor_FallingCore` & `01b_Meteor_DescentTrail`（高空斜坠火陨与曳尾）
- **运动学对齐**：坠落起点 `P0 = (-2.20, 4.20, 1.40)`，落点 `P1 = (0.0, 0.10, 0.0)`，位移向量 `ΔP = (+2.20, -4.10, -1.40)`（距离 `4.86m`）；历时 `0.45s`，故恒定速度 `V = (+4.89, -9.11, -3.11) m/s`（速率 `10.80 m/s`）。建立父节点 `Meteor_Trajectory_Pivot`，位于 `P0`，朝向 `LookRotation(ΔP)` 并使局部 `+Y` 沿逆速度方向（尖端拖尾朝高空），确保 `u6_cli.py capture` 的离线模拟精确在 `t = 0.45s` 触地！
1. **`01a_Meteor_FallingCore`（陨石炽热火核）**：
   - **ParticleSystem**：位于 `Meteor_Trajectory_Pivot` 下，`Duration = 2.60s, Loop = true`，`Burst = 1 (t = 0.00s)`，`Lifetime = 0.45s`，沿落点方向 `Start Speed = 10.80`，`Start Size3D = (1.15, 1.05, 1.15)`
   - **Mesh & Renderer**：`Assets/VFXCore/Batch2/Meshes/VFX_FlameDome_C32.asset`（源自 `Assets/VFXCore/GeneratedMeshes/VFX_FlameDome.asset`），`alignment = Local`，`enableGPUInstancing = false`
   - **Shader**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
   - **贴图绑定**：`_MainTex` = `_asset_inbox/proc-textures/seamless/noise_warped_flame.png`（Tiling `(2.2, 1.6)`, `_UseMainRAsAlpha = 1`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（`_DistortStrength = 0.18`），`_DissolveTex` = `_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_fire.png`
   - **关键参数**：`_EmissionIntensity = 6.2`，`_MainScroll = (0.2, -2.4, 0, 0)`，`_DissolveAmount = 0.32, _DissolveSoftness = 0.18, _EdgeWidth = 0.14, _EdgeColor = (8.0, 3.2, 0.55, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.48`，`_UseCustomStreams = 0`。
2. **`01b_Meteor_DescentTrail`（锥形流焰曳尾）**：
   - **ParticleSystem**：同起点/速度 `10.80`，`Burst = 1 (t = 0.00s)`，`Lifetime = 0.48s`，`Start Size3D = (1.18, 1.45, 1.18)`
   - **Mesh & Renderer**：`Assets/VFXCore/Batch2/Meshes/VFX_TaperedCone_C32.asset`（源自 `Assets/VFXCore/GeneratedMeshes/VFX_TaperedCone.asset`），`alignment = Local`，`enableGPUInstancing = false`
   - **Shader**：`VFXCore/Ribbon Trail`（Additive `5/1`）
   - **贴图绑定**：`_MainTex` = `_asset_inbox/ai-textures/category_b_seamless/seamless_flame_flow.png`（Tiling `(1.8, 2.2)`, `_UseMainRAsAlpha = 1`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（`_DistortStrength = 0.16`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_organic_burn.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_fire.png`
   - **关键参数**：`_EmissionIntensity = 4.2`，**`_SwapUVAxis = 1`**, **`_FlipTrailDir = 1`**, **`_EdgeFade = 0.0`**，`_MainScroll = (3.4, 0.25, 0, 0)`，`_HeadFade = 0.16, _TailFade = 0.48`，`_UseDissolve = 1, _DissolveScroll = (2.8, 0, 0, 0), _DissolveAmount = 0.24, _TailDissolveStrength = 1.05, _TailDissolvePower = 1.35, _DissolveSoftness = 0.14, _EdgeWidth = 0.11, _EdgeColor = (6.0, 1.8, 0.25, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.85`。

#### Layer 2：`02a_Impact_FlameWave` & `02b_Impact_SpaceShockDistort`（双层急速扩张冲击波）
1. **`02a_Impact_FlameWave`（内层高速烈焰波）**：
   - **ParticleSystem**：`Pos = (0, 0.06, 0)`，`Burst = 1 (t = 0.45s)`，`Lifetime = 0.58s`，`Start Size = 1.0`，`Size over Lifetime = 0.40 (t=0) → 2.65 (t=0.32) → 3.85 (t=1.0)`（强爆发缓出曲线）
   - **Mesh & Renderer**：`Assets/VFXCore/Batch2/Meshes/VFX_ShockwaveRing_C32.asset`，`alignment = Local`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - **Shader**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
   - **贴图绑定**：`_MainTex` = `_asset_inbox/ai-textures/category_b_seamless/seamless_flame_flow.png`（Tiling `(5.0, 1.2)`, `_UseMainRAsAlpha = 1`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（`_DistortStrength = 0.12`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_organic_burn.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_fire.png`
   - **关键参数**：`_EmissionIntensity = 5.2`，`_MainScroll = (0.2, -2.2, 0, 0)`，`_DissolveSoftness = 0.10, _EdgeWidth = 0.13, _EdgeColor = (7.5, 2.4, 0.30, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.68`，`_UseCustomStreams = 1`（`Custom1.x`: `0.05 (t=0..0.22) → 1.0 (t=1.0)`，`Custom1.y = 1.0`，`Custom1.z`: `+3.5 → 0`，`Custom1.w = 0`）。
2. **`02b_Impact_SpaceShockDistort`（外层空间冲击折射波）**：
   - **ParticleSystem**：`Pos = (0, 0.12, 0)`，`Burst = 1 (t = 0.46s)`，`Lifetime = 0.54s`，`Start Size = 1.4`，`Size over Lifetime = 0.55 (t=0) → 4.60 (t=1.0)`（略超烈焰波前锋形成气压折射先行效果！）
   - **Renderer**：`HorizontalBillboard`（或 Tilt 朝镜头 Billboard），`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - **Shader**：`VFXCore/Distortion Heat Haze`
   - **贴图与关键参数**：
     - `_DistortTex` = `_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（`_IsNormalMap = 0`, Tiling `(2.0, 2.0)`），`_DistortScroll = (0.0, 1.2, 0.8, -0.7)`，`_DistortStrength = 0.068`
     - `_MaskTex` = `_asset_inbox/proc-textures/masks/mask_shockwave_ring.png`（`_UseMaskRAsAlpha = 0`），`_UseRadialMask = 0`（直接使用冲击波双羽化环遮罩），`_MaskPower = 1.05`，`_DepthAwareDistortion = 1, _SoftParticleFade = 0.35`，`_TintColor = (1.18, 0.88, 0.72, 1.0), _TintAmount = 0.05`，**`_ChromaticAberration = 0.007`**
     - `_UseCustomStreams = 1`：`Custom1.x`: `1.0 (t=0..0.30) → 0.0 (t=1.0)`，`Custom1.y`: `1.3 → 0.3`，`Custom1.w = 0`。

#### Layer 3：`03_Impact_LavaPillar`（中心上冲熔岩火柱）
- **结构**：双层叠套实现炽白内核 + 焦红翻涌外柱：
  1. **`03a_LavaCore_Dome`**：`Pos = (0, -0.05, 0)`，`Burst = 1 (t = 0.45s)`，`Lifetime = 0.82s`，`Start Size3D = (2.15, 2.25, 2.15)`（`VFX_FlameDome_C32.asset`，高约 `2.81m`），`Size over Lifetime` Separate Axes：`X/Z = 0.25 (t=0) → 1.12 (t=0.22) → 0.85 (t=1.0)`，`Y = 0.12 (t=0) → 1.15 (t=0.26) → 1.28 (t=1.0)`（剧烈上冲拔高），`alignment = Local`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
     - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/seamless/noise_warped_flame.png`（Tiling `(2.4, 2.0)`, `_UseMainRAsAlpha = 1`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（`_DistortStrength = 0.22`, `_DistortAffectDissolve = 0.75`），`_DissolveTex` = `_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_fire.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.52`），`_EmissionIntensity = 5.8`，`_MainScroll = (0.15, -2.8, 0, 0)`，`_EdgeWidth = 0.14, _EdgeColor = (8.0, 2.6, 0.35, 1.0)`，`_UseCustomStreams = 1`（`Custom1.x`: `0.08 (t=0..0.28) → 1.0 (t=1.0)`，`Custom1.y = 1.0`，`Custom1.z`: `+4.5 → 0`，`Custom1.w = 0`）。
  2. **`03b_LavaOuter_Cone`**：`Pos = (0, 0.0, 0)`，`Burst = 1 (t = 0.46s)`，`Lifetime = 0.90s`，`Start Size3D = (2.35, 1.65, 2.35)`（`VFX_TaperedCone_C32.asset`，高约 `3.30m`），`Size over Lifetime` Y：`0.15 → 1.18 → 1.35`，`alignment = Local`，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
     - Shader：`VFXCore/Uber Flow Dissolve`（Alpha Blend `5/10` 增强厚重爆燃体积感），`_MainTex` = `_asset_inbox/ai-textures/category_b_seamless/seamless_flame_flow.png`（Tiling `(2.6, 1.8)`, `_UseMainRAsAlpha = 1`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（`_DistortStrength = 0.20`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_organic_burn.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_fire.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 1.10`），`_EmissionIntensity = 3.4`，`_MainScroll = (-0.25, -2.5, 0, 0)`，`_EdgeWidth = 0.15, _EdgeColor = (6.8, 1.8, 0.20, 1.0)`，`_UseSoftParticles = 1, _SoftParticleFade = 0.5`，`_UseCustomStreams = 1`（`Custom1.x`: `0.15 (t=0..0.30) → 1.0 (t=1.0)`，`Custom1.y = 1.0`，`Custom1.z`: `+2.0 → 0`，`Custom1.w = 0`）。

#### Layer 4：`04a_Impact_BlazingEmbers` & `04b_Impact_CharredDebris`（炽热火星 + 焦黑碎屑）
1. **`04a_Impact_BlazingEmbers`**：Shape = `Hemisphere`（半径 `0.65`, 位于 `(0, 0.12, 0)`），`Burst = 55 (t = 0.45s)`，`Lifetime = 0.55~1.10s`，`Start Speed = 4.5~9.8`，`Gravity Modifier = 1.1`，`Noise (Strength = 0.85, Freq = 1.4)`，`Start Size = 0.07~0.16`，Renderer = `Stretched Billboard (Velocity Scale = 0.08, Length Scale = 1.8)`，`enableGPUInstancing = false`；Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/masks/mask_radial_sharp_core.png`（`_UseMainRAsAlpha = 0`），`_LutTex` = `_asset_inbox/proc-textures/luts/lut_fire.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.42`），`_EmissionIntensity = 6.2`。
2. **`04b_Impact_CharredDebris`**：Shape = `Cone`（半径 `0.55`, 角度 `48°` 朝 `+Y`），`Burst = 32 (t = 0.45s)`，`Lifetime = 0.65~1.05s`，`Start Speed = 4.0~7.8`，`Gravity Modifier = 1.65`，`Start Size = 0.10~0.28`，`Angular Velocity = -420~420°/s`，Billboard，`enableGPUInstancing = false`；Shader：`VFXCore/Uber Flow Dissolve`（Alpha Blend `5/10`），`_MainTex` = `_asset_inbox/brackeys/extracted/brackeys_vfx_bundle/particles/alpha/dirt_01_a.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0, _UseDissolve = 0, _UseLut = 0`，`_BaseColor = (0.14, 0.11, 0.10, 0.95)`，`_EmissionIntensity = 0.55`（焦黑硬碎屑与炽白火焰形成极强对比！）。

#### Layer 5 & Layer 6：`05a / 05b`（地面余焰 + 浓厚滚烟）& `06_Light_MeteorImpact`
1. **`05a_Aftermath_ResidualFlames`（地面余焰）**：
   - `ParticleSystem`：Shape = `Circle`（半径 `1.35`, `Pos = (0, 0.10, 0)`, `Rot = (-90, 0, 0)`），`Rate` 仅在 `0.55~1.55s` 发射（或 4 波 Bursts 合计 `24` 颗），`Lifetime = 0.55~0.80s`，`Start Speed = 0.45~1.1`，`Start Size = 0.55~1.05`，Billboard，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/ai-textures/category_a_alpha/alpha_flame_tongue.png`（`_UseMainRAsAlpha = 0`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（`_DistortStrength = 0.035`），`_DissolveTex` = `_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_fire.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 1.05`），`_EmissionIntensity = 3.0`，`_EdgeWidth = 0.10, _EdgeColor = (5.0, 1.4, 0.18, 1.0)`，`_UseCustomStreams = 1`（`Custom1.x`: `0.05 → 0.95`，`Custom1.y = 1.0`，`Custom1.z = 0`，`Custom1.w = 0`）。
2. **`05b_Aftermath_RollingSmoke`（浓厚翻涌滚烟）**：
   - `ParticleSystem`：Shape = `Circle`（半径 `1.45`, `Pos = (0, 0.25, 0)`, `Rot = (-90, 0, 0)`），`Bursts`：`t=0.55s` 爆 `18` 颗 + `t=0.85s` 补 `12` 颗 + `t=1.20s` 补 `8` 颗，`Lifetime = 1.10~1.35s`，`Start Speed = 0.55~1.45`，`Start Size = 1.20~2.15`，`Size over Lifetime = 0.65 → 1.85`，`Color over Lifetime` Alpha `0 → 0.72 (t=0.20) → 0`，Billboard，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - Shader：`VFXCore/Uber Flow Dissolve`（Alpha Blend `5/10`），`_MainTex` = `_asset_inbox/ai-textures/category_a_alpha/alpha_soft_smoke_puff.png`（`_UseMainRAsAlpha = 0`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_fbm_cloud.png`（`_DistortStrength = 0.04`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_cloud_erosion.png`，`_BaseColor = (0.13, 0.10, 0.09, 0.78)`，`_EmissionIntensity = 0.68`，`_UseLut = 0`，`_EdgeWidth = 0.06, _EdgeColor = (3.6, 0.95, 0.14, 1.0)`（滚烟底缘透出炽热余烬边），`_UseSoftParticles = 1, _SoftParticleFade = 0.85`，`_UseCustomStreams = 1`（`Custom1.x`: `0.04 → 0.95`，`Custom1.y = 1.0`，`Custom1.z = 0`，`Custom1.w = 0`）。
3. **`06_Light_MeteorImpact`**：
   - `Light`：`Type = Point`，`Pos = (0, 1.15, 0)`，`Color = #FF6B1A`（暗影切 `#9333EA`），`Intensity = 6.0`（挂单发无渲染粒子 `Lights` 曲线：`0.5 (t=0) → 7.5 (t=0.46) → 3.2 (t=0.95) → 0.0 (t=2.25)`），`Range = 8.0`，`Shadows = None`。

### 多时刻预期视觉验收特征
- **`t = 0.25s`（高空斜坠中段）**：炽白火陨携长锥焰尾悬于半空沿 60° 轨道疾驰俯冲，画面动势极强。
- **`t = 0.52s`（触地爆燃巅峰）**：内层烈焰 `ShockwaveRing` 与外层微色散空间折射波同时向外席卷，中心熔岩火柱冲天而起，焦黑碎石与拉伸火星呈扇面炸裂。
- **`t = 0.85s`（火柱翻涌 + 滚烟起势）**：冲击波扩散至最宽并沿 `dissolve_organic_burn.png` 撕裂，熔岩火柱拉丝溶解，第一批浓厚滚烟与地面余焰开始建立强明暗对比。
- **`t = 1.65s`（余焰浓烟尾声）**：主爆完全褪去，弹坑余焰跳动，浓厚暖灰滚烟柔和升散且贴地无硬切线。

---

## 配方 8：`FX_U6_PoisonVortex`（毒蚀 / 暗影旋涡领域 — 持续循环型）

- **形态与节奏**：持续循环型剧毒控制领域（`Duration = 4.0s, Looping = true, Prewarm = true`），地面毒池直径约 `3.4 m`，倒置漏斗旋涡高约 `2.5 m`。主打 **`lut_poison.png`（黑紫暗部 → 酸绿中调 → 荧光黄绿高光）** 的极高色相辨识度，在 8 套特效画廊中与火/冰/雷/圣光形成一眼可辨的强差异视觉锚点！
- **一键暗影旋涡换色**：只需将 `_LutTex` 由 `lut_poison.png` 换为 `_asset_inbox/proc-textures/luts/lut_shadow.png`、点光由 `#39FF14` 切为 `#A855F7`，即可零改动切换为暗影吞噬旋涡。

### 层级拆分总表（7 层）

| 层级节点 | 承载组件 & Mesh | Shader（混合模式 / Queue） | 职责定位 |
| :--- | :--- | :--- | :--- |
| `01_Ground_BoilingPoisonPool` | `MeshFilter/MeshRenderer` (`VFX_ShockwaveRing.asset`) + 中心毒池底盘 | `VFXCore/Uber Flow Dissolve` (`5/10` Alpha Blend + Additive 荧光 / `3000`) | 地面沸腾腐蚀毒池，`noise_voronoi_cells` 细胞酸蚀翻涌 |
| `02a_Vortex_InvertedFunnel` | `MeshFilter/MeshRenderer` (`VFX_TaperedCone.asset`，**倒置 `Rot.x=180°`**) | `VFXCore/Ribbon Trail` (`5/1` Additive / `3002`) | 中心旋转上升的倒置漏斗毒气旋涡主墙 |
| `02b_Vortex_OuterFresnelShell` | `MeshFilter/MeshRenderer` (`VFX_TaperedCone.asset`，倒置微放大 `1.08×`) | `VFXCore/Mesh Fresnel Shield` (`5/10` Alpha Blend / `3003`) | 漏斗外缘酸绿 Fresnel 毒雾轮廓与贴地深度交界亮环 |
| `03_Spiral_DualPoisonRibbons` | 2× `ParticleSystem` (Mesh: `VFX_TwistedRibbon_C32.asset`，错相 `180°`) | `VFXCore/Ribbon Trail` (`5/1` Additive / `3004`) | 高速缠绕漏斗螺旋上卷的双毒蚀能量带 |
| `04a_Particles_ToxicBubbles` | `ParticleSystem` (Billboard，带 `Orbital Y` 上浮) | `VFXCore/Uber Flow Dissolve` (`5/1` Additive / `3006`) | 毒池上浮冒泡的翠绿荧光毒气球（`mask_radial_soft_glow.png`） |
| `04b_Particles_CorrosiveMist` | `ParticleSystem` (Billboard，带 `Orbital Y` 上卷) | `VFXCore/Uber Flow Dissolve` (`5/10` Alpha Blend / `2998`) | 暗紫黑与荧光毒绿对比的腐蚀毒烟粒子（`alpha_soft_smoke_puff.png`） |
| `05_Edge_ToxicHazeDistort` | `ParticleSystem` (Billboard，沿旋涡边缘上升) | `VFXCore/Distortion Heat Haze` (`Transparent+50` / `3050`) | 旋涡边缘热浪毒气折射与微弱毒绿大气着色 |
| `06_Light_VenomGlow` | `Light` (Point, No Shadows) | — | 诡异荧光翠绿动态点光，把地面毒池氛围感拉满 |

### 逐层精确参数与贴图绑定

#### Layer 1：`01_Ground_BoilingPoisonPool`（地面沸腾腐蚀毒池）
- **结构**：采用「3D 极坐标 `VFX_ShockwaveRing.asset` 外池 + 水平单发常驻中心毒芯」无缝覆盖半径 `1.70m` 地面：
  - **外池 Transform**：`Pos = (0, 0.03, 0)`，`Rot = (0, 0, 0)`，`Scale = (1.72, 0.55, 1.72)`（低矮贴地 `ShockwaveRing`，径向微拱带立体液面感）
  - **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_ShockwaveRing.asset`
  - **Shader**：`VFXCore/Uber Flow Dissolve`（Alpha Blend `5/10`，强化暗紫毒液衬底与荧光绿沸腾边缘！）
  - **贴图绑定**：
    - `_MainTex`：`_asset_inbox/proc-textures/seamless/noise_voronoi_cells.png`（Tiling `(5.0, 1.5)`，`_UseMainRAsAlpha = 1`）
    - `_DistortTex`：`_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（Tiling `(3.0, 1.5)`）
    - `_DissolveTex`：`_asset_inbox/ai-textures/category_c_dissolve/dissolve_organic_burn.png`（Tiling `(4.0, 1.5)`）
    - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_poison.png`
  - **关键参数初值**：
    - `_BaseColor = (0.90, 1.0, 0.85, 0.92)`，`_EmissionIntensity = 2.4`
    - `_MainScroll = (0.28, -0.45, 0, 0)`（绕心旋转同时向内抽吸/翻涌）
    - `_UseDistortion = 1`，`_DistortScroll = (-0.22, 0.35, 0, 0)`，`_DistortStrength = 0.09`，`_DistortAffectDissolve = 0.65`
    - `_UseDissolve = 1`，`_DissolveScroll = (0.18, -0.32, 0, 0)`，`_DissolveAmount = 0.28`，`_DissolveSoftness = 0.09`，`_EdgeWidth = 0.14`，`_EdgeColor = (1.6, 5.2, 0.45, 1.0)`（酸蚀焦亮荧光绿沸腾边！）
    - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 0.95`
    - `_UseCustomStreams = 0`，`_UseSoftParticles = 0`，`_SrcBlend = 5`，`_DstBlend = 10`，`_Cull = 0`，`_ZWrite = 0`
  - **中心补芯（`01b_Pool_CoreGlow`）**：Horizontal Billboard 单发常驻（`Pos = (0, 0.025, 0)`, `Start Size = 2.15`, `enableGPUInstancing = false`），`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/masks/mask_radial_soft_glow.png`（`_UseMainRAsAlpha = 0`），`_LutTex` = `_asset_inbox/proc-textures/luts/lut_poison.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 1.15`），`_EmissionIntensity = 2.2`，填实 `ShockwaveRing` 内孔形成发光漩涡眼。

#### Layer 2：`02a_Vortex_InvertedFunnel` & `02b_Vortex_OuterFresnelShell`（中心倒置漏斗旋涡）
1. **`02a_Vortex_InvertedFunnel`（主旋涡风墙）**：
   - **Transform**：**`Pos = (0, 2.38, 0)`，`Rot = (180, 0, 0)`（精确倒置 `TaperedCone`！）**，`Scale = (2.15, 1.16, 2.15)`
     - 几何验证：`TaperedCone` 原长 `2.0m`、底半径 `0.50m`、顶半径 `0.10m`。倒置并缩放后，窄口贴近地面 `y = 2.38 - 2.32 = 0.06m`（半径 `0.215m` 紧扣漩涡眼），宽口在顶部 `y = 2.38m` 舒展至半径 `1.075m`，完美呈现上阔下窄的龙卷漏斗造型！
   - **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_TaperedCone.asset`（静态 `MeshFilter/MeshRenderer`）
   - **Shader**：`VFXCore/Ribbon Trail`（Additive `5/1`）
   - **贴图绑定**：
     - `_MainTex`：`_asset_inbox/ai-textures/category_b_seamless/seamless_smoke_turbulence.png`（Tiling `(1.6, 2.5)`，`_UseMainRAsAlpha = 1`）
     - `_DistortTex`：`_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（Tiling `(1.5, 2.0)`）
     - `_DissolveTex`：`_asset_inbox/ai-textures/category_c_dissolve/dissolve_organic_burn.png`（Tiling `(1.8, 2.2)`）
     - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_poison.png`
   - **关键参数初值**：
     - `_BaseColor = (0.92, 1.0, 0.88, 0.85)`，`_EmissionIntensity = 2.8`
     - **`_SwapUVAxis = 1`**（高度 `V` 映射到 `orientedUV.x`），**`_FlipTrailDir = 0`**（因 Mesh 已倒置 `180°`，底部窄口 `V=1 → x=1` 为头部，顶部宽口 `V=0 → x=0` 为尾部，自然实现底部高密浓聚、顶部宽口梯度溶解拉丝！）
     - `_MainScroll = (1.85, 2.40, 0, 0)`（同时含轴向上卷与圆周高速旋转，合成螺旋斜纹！）
     - `_UseDistortion = 1`，`_DistortScroll = (1.2, 1.6, 0, 0)`，`_DistortStrength = 0.14`
     - `_HeadFade = 0.14`，`_TailFade = 0.42`，**`_EdgeFade = 0.0`**（闭环圆周禁侧边羽化防接缝）
     - `_UseDissolve = 1`，`_DissolveScroll = (1.4, 1.9, 0, 0)`，`_DissolveAmount = 0.18`，`_TailDissolveStrength = 0.95`，`_TailDissolvePower = 1.35`，`_DissolveSoftness = 0.14`，`_EdgeWidth = 0.12`，`_EdgeColor = (1.5, 5.4, 0.50, 1.0)`
     - `_UseLut = 1`，`_LutRow = 0`，`_LutRowCount = 4`，`_LutPower = 0.88`
     - `_UseSoftParticles = 1`，`_SoftParticleFade = 0.45`，`_UseCustomStreams = 0`，`_SrcBlend = 5`，`_DstBlend = 1`，`_Cull = 0`，`_ZWrite = 0`
2. **`02b_Vortex_OuterFresnelShell`（外缘 Fresnel 荧光轮廓壳）**：
   - **Transform**：`Pos = (0, 2.40, 0)`，`Rot = (180, 0, 0)`，`Scale = (2.32, 1.18, 2.32)`
   - **Mesh**：`Assets/VFXCore/GeneratedMeshes/VFX_TaperedCone.asset`（静态 `MeshFilter/MeshRenderer`）
   - **Shader**：`VFXCore/Mesh Fresnel Shield`（Alpha Blend `5/10`）
   - **贴图绑定**：`_FlowTex` = `_asset_inbox/proc-textures/seamless/noise_voronoi_cells.png`（Tiling `(3.0, 2.0)`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_cloud_erosion.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_poison.png`
   - **关键参数**：`_FresnelColor = (0.95, 3.6, 0.45, 0.78)`，`_CoreColor = (0.08, 0.04, 0.14, 0.14)`（中心暗紫通透、边缘毒绿发光），`_FresnelPower = 2.6, _FresnelBias = 0.04, _InvertFresnel = 0, _EmissionIntensity = 1.45`，`_FlowScroll = (1.2, 1.4, -0.8, 0.9)`，`_FlowLayer2Tiling = (1.4, 1.4, 0, 0)`，`_FlowIntensity = 0.95, _FlowColor = (0.8, 3.0, 0.4, 0.75)`，`_UseDissolve = 1, _DissolveScroll = (0.9, 1.2, 0, 0), _DissolveAmount = 0.34, _DissolveSoftness = 0.16, _EdgeWidth = 0.09, _EdgeColor = (1.8, 5.2, 0.55, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 1.0`，`_UseVertexWave = 1, _VertexWaveAmp = 0.028, _VertexWaveFreq = 5.0, _VertexWaveSpeed = 4.2`（漏斗风壁有机蠕动），`_UseDepthIntersection = 1, _IntersectionDepth = 0.45, _IntersectionPower = 2.2, _IntersectionColor = (1.4, 4.8, 0.45, 1.0)`，`_UseCustomStreams = 0`。

#### Layer 3：`03_Spiral_DualPoisonRibbons`（高速双螺旋上卷毒蚀带）
- **布局**：2 条同配置发射器 `PoisonRibbon_A`（`Rot.y = 0°`）与 `PoisonRibbon_B`（`Rot.y = 180°`），`Pos = (0, 2.35, 0)`，`Rot = (180, 0/180, 0)`（倒置与漏斗贴合，底窄顶宽），`Duration = 4.0s, Loop = true, Prewarm = true`，`Lifetime = 4.0s`，`Start Size3D = (2.10, 1.05, 2.10)`，`Rotation over Lifetime Y = -140°/s`（高速旋转上卷）
- **Mesh & Renderer**：`Assets/VFXCore/Batch2/Meshes/VFX_TwistedRibbon_C32.asset`，`alignment = Local`，`enableGPUInstancing = false`
- **Shader**：`VFXCore/Ribbon Trail`（Additive `5/1`）
- **贴图绑定**：`_MainTex` = `_asset_inbox/ai-textures/category_b_seamless/seamless_energy_wisps.png`（Tiling `(3.4, 1.0)`, `_UseMainRAsAlpha = 1`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`（`_DistortStrength = 0.09`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_cloud_erosion.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_poison.png`
- **关键参数**：`_EmissionIntensity = 3.4`，`_SwapUVAxis = 0, _FlipTrailDir = 1`（倒置后由底向顶流动），`_MainScroll = (2.8, 0.0, 0, 0)`，`_HeadFade = 0.14, _TailFade = 0.28, _EdgeFade = 0.20`，`_UseDissolve = 1, _DissolveAmount = 0.12, _TailDissolveStrength = 0.65, _TailDissolvePower = 1.5, _DissolveSoftness = 0.10, _EdgeWidth = 0.09, _EdgeColor = (1.8, 5.6, 0.55, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.72`，`_UseSoftParticles = 1, _SoftParticleFade = 0.35`，`_UseCustomStreams = 0`。

#### Layer 4：`04a_Particles_ToxicBubbles` & `04b_Particles_CorrosiveMist`（冒泡毒气球 + 腐蚀烟雾）
1. **`04a_Particles_ToxicBubbles`（上浮冒泡翠绿荧光毒球）**：
   - `ParticleSystem`：Shape = `Circle`（半径 `1.35`, `Radius Thickness = 0.85`, `Pos = (0, 0.08, 0)`, `Rot = (-90, 0, 0)`），`Rate = 26/s`，`Lifetime = 1.2~2.1s`，`Start Speed = 0.75~1.55`，`Velocity over Lifetime Orbital Y = 1.85`（卷入旋涡上浮），`Start Size = 0.14~0.34`，`Size over Lifetime = 0.25 (t=0) → 1.15 (t=0.72) → 1.35 (t=0.92) → 0.0 (t=1.0)`（冒泡涨大后骤破！），Billboard，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/proc-textures/masks/mask_radial_soft_glow.png`（`_UseMainRAsAlpha = 0`），`_UseDistortion = 0, _UseDissolve = 0`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_poison.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.55`），`_EmissionIntensity = 4.2`，`_UseSoftParticles = 1, _SoftParticleFade = 0.25`，`_UseCustomStreams = 1`（`Custom1.x = 0, Custom1.y = 1.0, Custom1.z` 破裂前脉冲 `+1.8 (t=0.88)`, `Custom1.w = 0`）。
2. **`04b_Particles_CorrosiveMist`（腐蚀毒烟粒子）**：
   - `ParticleSystem`：Shape = `Cone`（半径 `0.65`, 角度 `26°`, `Pos = (0, 0.15, 0)`, `Rot = (-90, 0, 0)`），`Rate = 18/s`，`Lifetime = 1.3~2.0s`，`Start Speed = 0.85~1.65`，`Velocity over Lifetime Orbital Y = 2.2`，`Start Size = 0.85~1.55`，`Size over Lifetime = 0.6 → 1.65`，`Color over Lifetime` Alpha `0 → 0.62 → 0`，Billboard，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
   - Shader：`VFXCore/Uber Flow Dissolve`（Alpha Blend `5/10`），`_MainTex` = `_asset_inbox/ai-textures/category_a_alpha/alpha_soft_smoke_puff.png`（`_UseMainRAsAlpha = 0`），`_DistortTex` = `_asset_inbox/proc-textures/seamless/noise_fbm_cloud.png`（`_DistortStrength = 0.045`），`_DissolveTex` = `_asset_inbox/ai-textures/category_c_dissolve/dissolve_cloud_erosion.png`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_poison.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 1.55` 压入深紫毒暗部！），`_BaseColor = (0.72, 0.85, 0.72, 0.72)`，`_EmissionIntensity = 0.95`，`_EdgeWidth = 0.09, _EdgeColor = (1.4, 4.6, 0.45, 1.0)`（暗紫毒烟消散时泛出毒绿酸蚀边！），`_UseSoftParticles = 1, _SoftParticleFade = 0.75`，`_UseCustomStreams = 1`（`Custom1.x`: `0.06 → 0.94`，`Custom1.y = 1.0`，`Custom1.z = 0`，`Custom1.w = 0`）。

#### Layer 5 & Layer 6：`05_Edge_ToxicHazeDistort` & `06_Light_VenomGlow`
- **`05_Edge_ToxicHazeDistort`**：
  - `ParticleSystem`：Shape = `Circle`（半径 `1.15`, `Pos = (0, 0.45, 0)`, `Rot = (-90, 0, 0)`），`Rate = 7/s`，`Lifetime = 1.2~1.7s`，`Start Speed = 1.1~1.6`，`Velocity over Lifetime Orbital Y = 1.4`，`Start Size = 1.35~1.95`，Billboard，`enableGPUInstancing = false`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
  - Shader：`VFXCore/Distortion Heat Haze`
  - `_DistortTex` = `_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`（`_IsNormalMap = 0`, Tiling `(1.6, 1.6)`），`_DistortScroll = (0.25, 0.65, -0.35, 0.48)`，`_DistortStrength = 0.038`
  - `_MaskTex` = `_asset_inbox/proc-textures/masks/mask_radial_soft_glow.png`（`_UseMaskRAsAlpha = 0`），`_UseRadialMask = 1, _RadialSoftness = 0.55, _MaskPower = 1.25`，`_DepthAwareDistortion = 1, _SoftParticleFade = 0.45`，`_TintColor = (0.72, 1.22, 0.75, 1.0), _TintAmount = 0.08`，`_ChromaticAberration = 0.002`
  - `_UseCustomStreams = 1`：`Custom1.x` 钟形 `0 → 1.0 → 0`，`Custom1.y = 1.0`，`Custom1.w = 0`。
- **`06_Light_VenomGlow`**：
  - `Light`：`Type = Point`，`Pos = (0, 0.90, 0)`，`Color = #39FF14`（暗影切 `#A855F7`），`Intensity = 3.6`，`Range = 5.6`，`Shadows = None`。

### 多时刻预期视觉验收特征
- **`t = 0.2s`**：Prewarm 态下地面沸腾毒池与中心倒置漏斗旋涡轮廓分明，`lut_poison.png` 的黑紫-酸绿-荧光黄绿渐变与第 1/2 页其余 7 套形成强烈色彩区分；双螺旋毒蚀带紧贴风壁高速缠绕。
- **`t = 0.8s`**：漏斗外层 Fresnel 壳体随 `_UseVertexWave` 有机蠕动，冒泡荧光毒球沿螺旋轨上升至中段涨大，暗紫腐蚀毒烟与荧光溶解边层次鲜明。
- **`t = 1.6s`**：旋涡外缘热浪毒气对背景产生微妙扭曲与淡淡翠绿折射晕，毒池细胞纹理持续翻涌，整套持续领域稳定无接缝。

---

## 第二部分：第 1 页 4 套特效接入新英雄贴图的商业级升级清单

> **升级原则**：完全保留第 1 页 Round 3 已验收通过的 3D 体积结构、颜色层次与避坑配置，仅在关键视觉锚点**增量注入**新产出的 4 张 1024×1024 AAA 英雄单张贴图（`_asset_inbox/hero-textures/`），以最小改动将第 1 页细节密度与商业辨识度拉齐至第 2 页水准。

| 第 1 页 Prefab | 注入英雄贴图 | 挂载层级节点（相对现有 Prefab 结构） | 核心视觉增益 |
| :--- | :--- | :--- | :--- |
| **`FX_U6_IceSpikeBurst`** | `_asset_inbox/hero-textures/hero_frost_sigil.png` | 根节点新增 `00_Ground_HeroFrostSigil`（`y=0.025`） | 补足地面六角冰霜雪花法阵底盘：破土瞬间预兆闪亮 + 破土后冷蓝地阵持续发光并随冰刺同步晶格溶解 |
| **`FX_U6_ArcSlash`** | `_asset_inbox/hero-textures/hero_slash_arc_core.png` + `_asset_inbox/hero-textures/hero_lightning_core_burst.png` | `Slash_Pivot` 下升级 `01b_Slash_CoreBlade` + 新增 `00_Slash_OriginBurst` | 赋予弧面主刀锋凌厉手绘锐利笔触，并在起斩核心点叠加高能分叉电光瞬闪，打击感翻倍 |
| **`FX_U6_EnergyShield`** | `_asset_inbox/hero-textures/hero_magic_circle.png` | 根节点新增 `03c_Ground_HeroMagicBase`（`y=0.02`） | 在护盾底座加入低饱和度慢速旋转的精密八芒阵基，瞬间由纯能量罩跃升为商业 ARPG 顶级阵法护盾 |
| **`FX_U6_Fireball`** | *保持纯有机流焰本色*（不硬塞几何法阵） | 无强制新增（可选：发射口演示时复用 `hero_lightning_core_burst.png` + `lut_fire.png`） | 保持火球纯自然流动火焰轮廓的纯净度与标杆感 |

### 升级 1：`FX_U6_IceSpikeBurst` 注入 `hero_frost_sigil.png`
- **新增节点**：`FX_U6_IceSpikeBurst/00_Ground_HeroFrostSigil`（`Pos = (0, 0.025, 0)`，置于现有 `02a_Ground_FrostRingMesh` `y=0.04` 之下）
- **组件与节奏**：
  - `ParticleSystem`：`Duration = 1.80s, Loop = false, Prewarm = false`，`Burst = 1 (t = 0.00s)`，`Lifetime = 1.58s`（与 `MainSpike` 生命同步），`Start Speed = 0`，`Start Size = 3.45`（完整包裹外圈 `SubSpike_5/6` 半径 `0.60m` 与外延冰阵），`Size over Lifetime = 0.42 (t=0) → 1.04 (t=0.09) → 1.00 (t=0.18) → 1.06 (t=1.0)`（破土瞬间急速绽放定型），`Rotation over Lifetime Z = +10°/s`
  - **Renderer（红线对齐）**：`HorizontalBillboard`，`enableGPUInstancing = false`，RenderQueue `2999`，Streams：`Position / Color / UV / UV2 / Custom1XYZW`
- **材质与贴图**：
  - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
  - `_MainTex`：`_asset_inbox/hero-textures/hero_frost_sigil.png`（Tiling `(1, 1)`，**`_UseMainRAsAlpha = 0`**，`_MainScroll = (0, 0, 0, 0)`）
  - `_DissolveTex`：`_asset_inbox/proc-textures/masks/dissolve_crystalline_ice.png`（Tiling `(1.6, 1.6)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_ice.png`
  - **关键参数**：`_BaseColor = (0.88, 0.96, 1.0, 0.92)`，`_EmissionIntensity = 2.8`，`_UseDistortion = 0`，`_UseDissolve = 1, _DissolveScroll = (0, 0, 0, 0), _DissolveAmount = 0.0, _DissolveSoftness = 0.04, _EdgeWidth = 0.10, _EdgeColor = (1.8, 3.6, 5.2, 1.0)`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.78`，`_UseSoftParticles = 0`
  - **`_UseCustomStreams = 1`**：`Custom1.x`（同步晶格溶解）`0.0 (t=0..0.55) → 0.25 (t=0.75) → 1.0 (t=1.0)`；`Custom1.y = 1.0`；`Custom1.z`（破土预兆强闪 + 持续发光衰减）`+3.2 (t=0) → +0.8 (t=0.14) → 0.0 (t=0.45)`；`Custom1.w = 0`。

### 升级 2：`FX_U6_ArcSlash` 注入 `hero_slash_arc_core.png` + `hero_lightning_core_burst.png`
1. **升级主刀锋核心：`Slash_Pivot/01b_Slash_CoreBlade`（替换为 `hero_slash_arc_core.png`）**
   - **贴图方向实测适配**：经核验 `hero_slash_arc_core.png` 笔触方向为「左尾细丝 → 右尖锐锋」，与 `VFX_ArcSlash_C32.asset` 的 `U` 轴（`0=尾 → 1=头`）完全天然同向；因原图有效笔触集中在纵向中带 `y ∈ [421, 603]`（占图高约 `18%`），**关键 UV 映射参数**为 `_MainTex` Tiling `(1.0, 0.48)`、Offset `(0.0, 0.26)`（将锐利刀锋拉伸贴合外刃宽带，同时上下留有安全透明缓冲不裁切！）。
   - **材质与参数**：
     - Shader：`VFXCore/Ribbon Trail`（Additive `5/1`，RenderQueue `3006`）
     - `_MainTex`：`_asset_inbox/hero-textures/hero_slash_arc_core.png`（**`_UseMainRAsAlpha = 0`**，`_SwapUVAxis = 0`，`_FlipTrailDir = 0`，**`_MainScroll = (0, 0, 0, 0)`** 禁止滚动防 Clamp 截断！）
     - `_DissolveTex`：`_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`（Tiling `(1.8, 1.0)`）
     - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_lightning.png`（火焰斩同步切 `_asset_inbox/proc-textures/luts/lut_fire.png`）
     - `_BaseColor = (1.0, 1.0, 1.0, 1.0)`，`_EmissionIntensity = 5.4`，`_UseDistortion = 0`，`_HeadFade = 0.04, _TailFade = 0.18, _EdgeFade = 0.06`
     - `_UseDissolve = 1, _DissolveScroll = (1.8, 0, 0, 0), _DissolveAmount = 0.0, _TailDissolveStrength = 0.72, _TailDissolvePower = 1.5, _DissolveSoftness = 0.08, _EdgeWidth = 0.10, _EdgeColor = (2.2, 3.2, 6.2, 1.0)`
     - `_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.45`
     - **`_UseCustomStreams = 1`**（Streams：`Position / Color / UV / UV2 / Custom1XYZW`，`enableGPUInstancing = false`，`alignment = Local`）：`Custom1.x`: `0 (t=0..0.28) → 1.0 (t=1.0)`，`Custom1.y = 1.0`，`Custom1.z`: `+2.8 (t=0) → 0 (t=0.45)`，**`Custom1.w = 0.0`**（严格禁止偏移 Clamp 英雄笔触！）。
2. **新增爆发原点瞬闪：`Slash_Pivot/00_Slash_OriginBurst`（注入 `hero_lightning_core_burst.png`）**
   - **ParticleSystem**：`Pos = (0, 0, 0)`（位于挥砍轴心爆发原点），`Duration = 0.90s, Loop = true`，`Burst = 1 (t = 0.00s)`，`Lifetime = 0.24s`，`Start Speed = 0`，`Start Size = 1.75`，`Size over Lifetime = 0.35 (t=0) → 1.15 (t=0.28) → 0.20 (t=1.0)`，`Rotation over Lifetime Z = +120°/s`，`Color over Lifetime` Alpha `0 → 1.0 (t=0.18) → 0 (t=1.0)`
   - **Renderer**：`Billboard`，`enableGPUInstancing = false`，RenderQueue `3008`
   - **Shader & 贴图**：`VFXCore/Uber Flow Dissolve`（Additive `5/1`），`_MainTex` = `_asset_inbox/hero-textures/hero_lightning_core_burst.png`（`_UseMainRAsAlpha = 0`, `_MainScroll = (0, 0, 0, 0)`），`_UseDistortion = 0, _UseDissolve = 0`，`_LutTex` = `_asset_inbox/proc-textures/luts/lut_lightning.png`（`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 0.50`），`_EmissionIntensity = 4.6`，`_UseCustomStreams = 0`。

### 升级 3：`FX_U6_EnergyShield` 注入 `hero_magic_circle.png`
- **新增节点**：`FX_U6_EnergyShield/03c_Ground_HeroMagicBase`（`Pos = (0, 0.02, 0)`，置于现有 `03a_Ground_RingMesh` `y=0.03` 之下）
- **组件与节奏**：
  - `ParticleSystem`：`Duration = 4.0s, Loop = true, Prewarm = true`，`Rate = 0.25/s` + `Burst = 1 (t = 0)`，`Lifetime = 4.0s`，`Start Speed = 0`，`Start Size = 3.25`（严密承托直径 `2.90m` 的半球护盾，外环符文恰好环绕盾底交界亮边！），`Rotation over Lifetime Z = +8°/s`（极慢速稳重旋转，彰显防御结界威严）
  - **Renderer**：`HorizontalBillboard`，`enableGPUInstancing = false`，RenderQueue `2999`
- **材质与贴图**：
  - Shader：`VFXCore/Uber Flow Dissolve`（Additive `5/1`）
  - `_MainTex`：`_asset_inbox/hero-textures/hero_magic_circle.png`（Tiling `(1, 1)`，**`_UseMainRAsAlpha = 0`**，`_MainScroll = (0, 0, 0, 0)`）
  - `_LutTex`：`_asset_inbox/proc-textures/luts/lut_holy.png`（切寒冰盾模式时同步换 `_asset_inbox/proc-textures/luts/lut_ice.png`）
  - **关键参数**：`_BaseColor = (0.88, 0.82, 0.72, 0.54)`（刻意控制低饱和度与 `0.54` 权重，避免盖过主穹顶 Fresnel 亮边与深度交界光环），`_EmissionIntensity = 1.65`，`_UseDistortion = 0`，`_UseDissolve = 0`，`_UseLut = 1, _LutRow = 0, _LutRowCount = 4, _LutPower = 1.08`，`_UseSoftParticles = 0`，`_UseCustomStreams = 0`。

---

## 第三部分：零错误校验清单、全资产汇总与验收命令模板

### 1. 本蓝图引用全部贴图磁盘路径汇总（共 33 张，全部 100% 实盘校验）
- **AAA 级 1024×1024 英雄单张贴图（`_asset_inbox/hero-textures/`，4/4 全覆盖）**：
  - `_asset_inbox/hero-textures/hero_magic_circle.png`
  - `_asset_inbox/hero-textures/hero_frost_sigil.png`
  - `_asset_inbox/hero-textures/hero_slash_arc_core.png`
  - `_asset_inbox/hero-textures/hero_lightning_core_burst.png`
- **程序化无缝纹理（`_asset_inbox/proc-textures/seamless/`，7/7 全套用满）**：
  - `_asset_inbox/proc-textures/seamless/noise_warped_flame.png`
  - `_asset_inbox/proc-textures/seamless/noise_fbm_cloud.png`
  - `_asset_inbox/proc-textures/seamless/noise_voronoi_cells.png`
  - `_asset_inbox/proc-textures/seamless/noise_voronoi_cracks.png`
  - `_asset_inbox/proc-textures/seamless/noise_streak_vertical.png`
  - `_asset_inbox/proc-textures/seamless/noise_curl_turbulence.png`
  - `_asset_inbox/proc-textures/seamless/distort_rg_turbulence.png`
- **程序化遮罩与溶解（`_asset_inbox/proc-textures/masks/`，5 张）**：
  - `_asset_inbox/proc-textures/masks/dissolve_organic_fire.png`
  - `_asset_inbox/proc-textures/masks/dissolve_crystalline_ice.png`
  - `_asset_inbox/proc-textures/masks/mask_radial_soft_glow.png`
  - `_asset_inbox/proc-textures/masks/mask_radial_sharp_core.png`
  - `_asset_inbox/proc-textures/masks/mask_shockwave_ring.png`
- **程序化 256×4 元素 LUT（`_asset_inbox/proc-textures/luts/`，6/6 全套用满！）**：
  - `_asset_inbox/proc-textures/luts/lut_fire.png`
  - `_asset_inbox/proc-textures/luts/lut_ice.png`
  - `_asset_inbox/proc-textures/luts/lut_lightning.png`
  - `_asset_inbox/proc-textures/luts/lut_holy.png`
  - `_asset_inbox/proc-textures/luts/lut_poison.png`
  - `_asset_inbox/proc-textures/luts/lut_shadow.png`
- **AI 单张贴图（`_asset_inbox/ai-textures/`，9/9 全套用满！）**：
  - `_asset_inbox/ai-textures/category_a_alpha/alpha_flame_tongue.png`
  - `_asset_inbox/ai-textures/category_a_alpha/alpha_energy_spark.png`
  - `_asset_inbox/ai-textures/category_a_alpha/alpha_soft_smoke_puff.png`
  - `_asset_inbox/ai-textures/category_b_seamless/seamless_flame_flow.png`
  - `_asset_inbox/ai-textures/category_b_seamless/seamless_energy_wisps.png`
  - `_asset_inbox/ai-textures/category_b_seamless/seamless_smoke_turbulence.png`
  - `_asset_inbox/ai-textures/category_c_dissolve/dissolve_organic_burn.png`
  - `_asset_inbox/ai-textures/category_c_dissolve/dissolve_crystalline_crack.png`
  - `_asset_inbox/ai-textures/category_c_dissolve/dissolve_cloud_erosion.png`
- **Brackeys 真 CC0 单张贴图（`_asset_inbox/brackeys/extracted/brackeys_vfx_bundle/particles/alpha/`，2 张）**：
  - `_asset_inbox/brackeys/extracted/brackeys_vfx_bundle/particles/alpha/spark_01_a.png`
  - `_asset_inbox/brackeys/extracted/brackeys_vfx_bundle/particles/alpha/dirt_01_a.png`

> 注：以上合计 **33 张**真实贴图（4 英雄 + 7 程序化无缝 + 5 程序化遮罩 + 6 LUT + 9 AI 单张 + 2 Brackeys CC0），含 4 张新英雄贴图与 `lut_poison.png` / `lut_shadow.png` / `seamless_smoke_turbulence.png` 的首次全量实战覆盖！

### 2. 本蓝图引用核心 Shader 与属性逐字核对表（与 `packages/com.local.vfx-core/Shaders/*.shader` 100% 一致）

| Shader 菜单名（源码文件） | 本文引用的全部合法属性名 |
| :--- | :--- |
| **`VFXCore/Uber Flow Dissolve`** (`VFX_Uber_FlowDissolve.shader`) | `_BaseColor`, `_EmissionIntensity`, `_MainTex`, `_MainScroll`, `_UseMainRAsAlpha`, `_UseDistortion`, `_DistortTex`, `_DistortScroll`, `_DistortStrength`, `_DistortAffectDissolve`, `_UseDissolve`, `_DissolveTex`, `_DissolveScroll`, `_DissolveAmount`, `_DissolveSoftness`, `_EdgeWidth`, `_EdgeColor`, `_UseLut`, `_LutTex`, `_LutRow`, `_LutRowCount`, `_LutPower`, `_UseCustomStreams`, `_UseSoftParticles`, `_SoftParticleFade`, `_SrcBlend`, `_DstBlend`, `_Cull`, `_ZWrite` |
| **`VFXCore/Mesh Fresnel Shield`** (`VFX_Mesh_FresnelShield.shader`) | `_FresnelColor`, `_CoreColor`, `_FresnelPower`, `_FresnelBias`, `_InvertFresnel`, `_EmissionIntensity`, `_FlowTex`, `_FlowScroll`, `_FlowLayer2Tiling`, `_FlowIntensity`, `_FlowColor`, `_UseDissolve`, `_DissolveTex`, `_DissolveScroll`, `_DissolveAmount`, `_DissolveSoftness`, `_EdgeWidth`, `_EdgeColor`, `_UseLut`, `_LutTex`, `_LutRow`, `_LutRowCount`, `_LutPower`, `_UseVertexWave`, `_VertexWaveAmp`, `_VertexWaveFreq`, `_VertexWaveSpeed`, `_UseDepthIntersection`, `_IntersectionDepth`, `_IntersectionPower`, `_IntersectionColor`, `_UseCustomStreams`, `_SrcBlend`, `_DstBlend`, `_Cull`, `_ZWrite` |
| **`VFXCore/Ribbon Trail`** (`VFX_Ribbon_Trail.shader`) | `_BaseColor`, `_EmissionIntensity`, `_MainTex`, `_MainScroll`, `_UseMainRAsAlpha`, `_SwapUVAxis`, `_FlipTrailDir`, `_UseDistortion`, `_DistortTex`, `_DistortScroll`, `_DistortStrength`, `_HeadFade`, `_TailFade`, `_EdgeFade`, `_UseDissolve`, `_DissolveTex`, `_DissolveScroll`, `_DissolveAmount`, `_TailDissolveStrength`, `_TailDissolvePower`, `_DissolveSoftness`, `_EdgeWidth`, `_EdgeColor`, `_UseLut`, `_LutTex`, `_LutRow`, `_LutRowCount`, `_LutPower`, `_UseSoftParticles`, `_SoftParticleFade`, `_UseCustomStreams`, `_SrcBlend`, `_DstBlend`, `_Cull`, `_ZWrite` |
| **`VFXCore/Distortion Heat Haze`** (`VFX_Distortion_HeatHaze.shader`) | `_DistortTex`, `_IsNormalMap`, `_DistortScroll`, `_DistortStrength`, `_MaskTex`, `_UseMaskRAsAlpha`, `_UseRadialMask`, `_RadialSoftness`, `_MaskPower`, `_DepthAwareDistortion`, `_SoftParticleFade`, `_TintColor`, `_TintAmount`, `_ChromaticAberration`, `_UseCustomStreams`, `_Cull` |

### 3. 下一阶段 `vfx-lab-u6/` 批量验收命令模板
```powershell
# 拿 unity 锁后依次执行（完成 VfxBatch2Builder 组装与 Batch1 英雄贴图升级后）
python vfx-lab-u6/Tools/u6_cli.py capture --prefab "Assets/VFXCore/Batch2/FX_U6_LightningStrike.prefab" --times "0.14,0.28,0.75,1.35" --cam-pos "0,2.3,-5.2"   --cam-target "0,1.4,0"  --out-dir "Reports/captures/fx_u6_lightning"
python vfx-lab-u6/Tools/u6_cli.py capture --prefab "Assets/VFXCore/Batch2/FX_U6_MagicCircleAura.prefab" --times "0.2,0.8,1.6"        --cam-pos "0,2.6,-4.3"   --cam-target "0,0.85,0" --out-dir "Reports/captures/fx_u6_magiccircle"
python vfx-lab-u6/Tools/u6_cli.py capture --prefab "Assets/VFXCore/Batch2/FX_U6_MeteorImpact.prefab"    --times "0.25,0.52,0.85,1.65" --cam-pos "2.6,2.4,-4.8" --cam-target "0,1.0,0"  --out-dir "Reports/captures/fx_u6_meteor"
python vfx-lab-u6/Tools/u6_cli.py capture --prefab "Assets/VFXCore/Batch2/FX_U6_PoisonVortex.prefab"    --times "0.2,0.8,1.6"        --cam-pos "0,2.2,-4.6"   --cam-target "0,1.05,0" --out-dir "Reports/captures/fx_u6_poison"
```
