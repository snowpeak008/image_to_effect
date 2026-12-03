# `com.local.vfx-core` — Unity 6 (URP 17) Flipbook-Free VFX Core

> 专为 **Unity 6 (`6000.0+` / `6000.3.x`) + URP 17** 设计的无序列帧（Flipbook-Free）特效核心包。  
> 核心生产范式：**粒子系统 + 3D 网格 + 单张/无缝贴图在 Shader 中的流动、畸变、溶解、Fresnel 与 256×4 LUT 色带映射**，零序列帧依赖，支持跨项目一键 UPM 本地复用。

---

## 1. 引入方式与 URP 17 前置配置

### UPM 本地包引入
在目标 Unity 6 工程的 `Packages/manifest.json` 的 `dependencies` 中添加一行（按相对路径调整）：

```json
{
  "dependencies": {
    "com.local.vfx-core": "file:../packages/com.local.vfx-core"
  }
}
```

### URP Asset 必要开关
为保证软粒子、交界高亮与热浪折射正常工作，请在当前使用的 `UniversalRenderPipelineAsset`（URP Asset）中启用：
- **Depth Texture**：勾选（`VFX_Uber_FlowDissolve` 软粒子、`VFX_Mesh_FresnelShield` 深度交界高亮、`VFX_Ribbon_Trail` 软粒子、`VFX_Distortion_HeatHaze` 前景防穿帮必需）
- **Opaque Texture**：勾选（`VFX_Distortion_HeatHaze` 屏幕折射必需）
- **HDR**：推荐开启并配合 URP Volume **Bloom**，以发挥 `_BaseColor` / `_EdgeColor` / `_FresnelColor` / `_IntersectionColor` 的 HDR 辉光。

---

## 2. Shader 族总览与 URP 17 渲染队列 / 混合模式

所有 Shader 均符合以下 URP 17 规范：
- 仅使用 `Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl`（及按需 `DeclareDepthTexture.hlsl` / `DeclareOpaqueTexture.hlsl`），无 Built-in 遗留接口；
- 全量非贴图属性与 `_ST` 均位于 `CBUFFER_START(UnityPerMaterial)`，**100% 兼容 SRP Batcher** 与 GPU Instancing / XR Single-Pass Stereo；
- 使用 `LightMode = "UniversalForward"`，不写死过时的 `PackageRequirements`；
- Additive 模式下（`_DstBlend == 1`）自动切换为黑雾衰减（`MixFogColor(..., 0, fogFactor)`），防止远处辉光变成雾色方块。

| 文件 | Shader 菜单名 | RenderType / Queue | 默认混合模式 | 核心用途 |
| :--- | :--- | :--- | :--- | :--- |
| `VFX_Uber_FlowDissolve.shader` | `VFXCore/Uber Flow Dissolve` | `Transparent` / `Transparent` (3000) | Alpha Blend (`5 / 10`) | 火焰、烟雾、爆炸云、能量团、粒子与 3D 火焰罩通用主战 Shader |
| `VFX_Mesh_FresnelShield.shader` | `VFXCore/Mesh Fresnel Shield` | `Transparent` / `Transparent` (3000) | Alpha Blend (`5 / 10`) | 能量护盾、冰刺晶体、光环、球核与带贴地交界线的 3D 模型特效 |
| `VFX_Ribbon_Trail.shader` | `VFXCore/Ribbon Trail` | `Transparent` / `Transparent` (3000) | Additive (`5 / 1`) | 弧形刀光、火球彗尾、能量光束、螺旋丝带、TrailRenderer / LineRenderer |
| `VFX_Distortion_HeatHaze.shader` | `VFXCore/Distortion Heat Haze` | `Transparent` / `Transparent+50` (3050) | Alpha Blend (`SrcAlpha / OneMinusSrcAlpha`) | 热浪升腾、冲击波空间扭曲、法阵折射 |
| `VFXCommon.hlsl` | （公用头文件） | — | — | UV 周期防抖动滚动、无残边溶解、256×4 LUT 采样、Fresnel、深度交界/软粒子、安全雾效 |

### 常用混合模式速查（`_SrcBlend` / `_DstBlend`）

| 模式 | `_SrcBlend` | `_DstBlend` | 适用表现 |
| :--- | :---: | :---: | :--- |
| **Alpha Blend（标准半透明）** | `5` (`SrcAlpha`) | `10` (`OneMinusSrcAlpha`) | 烟雾、暗影、墨水刀光、带暗部层次的火焰与半透明护盾 |
| **Additive（叠加辉光）** | `5` (`SrcAlpha`) | `1` (`One`) | 烈焰核心、雷电、激光束、能量刀光、爆发火星 |
| **Soft Additive（柔和高亮）** | `4` (`OneMinusDstColor`) | `1` (`One`) | 避免多粒子叠加过曝死白的高密度火花/能量层 |

---

## 3. 粒子 Custom Vertex Streams 通道协议（`Custom1` / `TEXCOORD1`）

为了同时兼容普通 `MeshRenderer` 与高级 `ParticleSystem`，所有 4 个 Shader 均提供 **`[Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams`** 开关（默认 `0` 关闭）：
- **关闭时**：完全忽略 `TEXCOORD1`，避免普通 Mesh 的 UV2/Lightmap UV 污染材质，所有通道安全回退为材质自身参数。
- **开启时**：在 `ParticleSystem -> Renderer -> Custom Vertex Streams` 中按顺序配置：
  1. `Position (POSITION.xyz)`
  2. `Normal (NORMAL.xyz)`（3D Mesh 粒子需要，`VFX_Mesh_FresnelShield` 必选）
  3. `Color (COLOR.xyzw)`
  4. `UV (TEXCOORD0.xy)`
  5. `Custom1.xyzw (TEXCOORD1.xyzw)`

### `Custom1.xyzw` 通道映射表

| 通道 | `VFX_Uber_FlowDissolve` | `VFX_Mesh_FresnelShield` | `VFX_Ribbon_Trail` | `VFX_Distortion_HeatHaze` | 关闭流时的回退值 |
| :---: | :--- | :--- | :--- | :--- | :---: |
| **`Custom1.x`** | 溶解进度叠加（`saturate(_DissolveAmount + x)`） | 溶解进度叠加（`saturate(_DissolveAmount + x)`） | 溶解进度叠加（`saturate(_DissolveAmount + tail + x)`） | 整体淡入淡出权重乘数（`0..1`，推荐配钟形曲线 `0→1→0`） | Uber/Shield/Ribbon: `0`；Distortion: `1` |
| **`Custom1.y`** | 畸变强度乘数（`_DistortStrength * y`） | 能量流纹强度乘数（`_FlowIntensity * y`） | 二次畸变强度乘数（`_DistortStrength * y`） | 屏幕折射强度乘数（`_DistortStrength * y`） | `1.0`（开启流后若需保持原值请设为 Constant `1`） |
| **`Custom1.z`** | HDR 亮度加成（`max(0, _EmissionIntensity + z)`） | HDR 亮度加成（`max(0, _EmissionIntensity + z)`） | HDR 亮度加成（`max(0, _EmissionIntensity + z)`） | 预留（未使用） | `0.0` |
| **`Custom1.w`** | 主贴图 V 轴手动偏移（`mainUV.y += w`） | 能量贴图 V 轴手动偏移（`flowUV.y += w`） | 主流纹沿拖尾轴手动偏移（`mainUV.x += w`） | 畸变贴图 V 轴手动偏移（`distortUV.y += w`） | `0.0` |

> **提示（`Custom2` 预留）**：`TEXCOORD2` 保留给项目自定义扩展或未来版本，当前核心族仅占用 `TEXCOORD0` 与可选 `TEXCOORD1`。

---

## 4. 256×4 LUT 色彩映射约定

`VFX_Uber_FlowDissolve`、`VFX_Mesh_FresnelShield` 与 `VFX_Ribbon_Trail` 均支持 256×4 LUT 瞬切元素色带（参考 Vefects 范式）：
- **贴图规格**：宽 `256`（左暗/外缘 `0` → 右亮/核心 `1`），高 `4`（4 条元素色带，支持通过 `_LutRowCount` 扩展至 8/16 行）；
- **行号顺序**：**`Row 0` = 贴图最顶行**，`Row 3` = 贴图最底行（与肉眼打开 PNG 预览图自上而下顺序一致）；
- **防串色设计**：`VFXSampleLUT` 在 V 轴采样精确像素中心 `1.0 - (row + 0.5) / rowCount`，并在 U 轴做 `[0.5/256, 1 - 0.5/256]` 半像素夹紧；推荐将 LUT 贴图导入设置设为 `Wrap Mode = Clamp`、`sRGB = On`、`Generate Mip Maps = Off`。
- **推荐元素行预设**：`0 = Fire（火）`、`1 = Ice（冰）`、`2 = Lightning（雷）`、`3 = Poison/Shadow（毒/暗影）`。

---

## 5. 各 Shader 完整属性契约

### 5.1 `VFX_Uber_FlowDissolve.shader` (`VFXCore/Uber Flow Dissolve`)

| 属性名 | 类型 | 默认值 | 说明 |
| :--- | :--- | :--- | :--- |
| `_BaseColor` | `Color (HDR)` | `(1, 1, 1, 1)` | 整体基础乘色（HDR） |
| `_EmissionIntensity` | `Range(0, 20)` | `1.0` | 整体 HDR 亮度倍率 |
| `_MainTex` | `2D` | `"white"` | 主形状/能量/烟雾贴图（支持 Tiling/Offset） |
| `_MainScroll` | `Vector` | `(0, -0.5, 0, 0)` | 主贴图 UV 滚动速度（`XY`） |
| `_UseMainRAsAlpha` | `Float (Toggle)` | `0` | 为 `1` 时用主贴图 R 通道代替 Alpha（适配黑底灰度贴图） |
| `_UseDistortion` | `Keyword (_USE_DISTORTION)` | `1` | 开关噪声 UV 畸变 |
| `_DistortTex` | `2D` | `"gray"` | 噪声畸变贴图（RG 通道，`0.5` 为零偏移） |
| `_DistortScroll` | `Vector` | `(0.1, -0.6, 0, 0)` | 畸变贴图 UV 滚动速度（`XY`） |
| `_DistortStrength` | `Range(0, 1)` | `0.08` | 畸变偏移强度 |
| `_DistortAffectDissolve` | `Range(0, 1)` | `0.35` | 畸变同步作用于溶解贴图 UV 的权重 |
| `_UseDissolve` | `Keyword (_USE_DISSOLVE)` | `1` | 开关溶解与焦灼亮边 |
| `_DissolveTex` | `2D` | `"white"` | 溶解遮罩噪声图（采样 R 通道） |
| `_DissolveScroll` | `Vector` | `(0, -0.3, 0, 0)` | 溶解贴图 UV 滚动速度（`XY`） |
| `_DissolveAmount` | `Range(0, 1)` | `0.0` | 溶解进度（`0` 完整无残边，`1` 完全消失） |
| `_DissolveSoftness` | `Range(0.001, 0.5)` | `0.08` | 溶解边缘柔化宽度 |
| `_EdgeWidth` | `Range(0, 0.4)` | `0.08` | 焦灼/炽热溶解亮边宽度 |
| `_EdgeColor` | `Color (HDR)` | `(3.0, 1.1, 0.2, 1.0)` | 溶解亮边 HDR 发光色 |
| `_UseLut` | `Keyword (_USE_LUT)` | `0` | 开关 256×4 LUT 色彩映射 |
| `_LutTex` | `2D (NoScaleOffset)` | `"white"` | LUT 色带贴图 |
| `_LutRow` | `Float` | `0` | LUT 行索引（`0` = 顶行） |
| `_LutRowCount` | `Float` | `4` | LUT 总行数 |
| `_LutPower` | `Range(0.1, 4.0)` | `1.0` | 灰度查表幂次曲线 |
| `_UseCustomStreams` | `Keyword (_USE_CUSTOM_STREAMS)` | `0` | 开关 `TEXCOORD1` 粒子自定义流 |
| `_UseSoftParticles` | `Keyword (_SOFT_PARTICLES)` | `1` | 开关软粒子深度淡出 |
| `_SoftParticleFade` | `Range(0, 5)` | `0.5` | 软粒子淡出距离（米） |
| `_SrcBlend` / `_DstBlend` / `_Cull` / `_ZWrite` | `Enum` | `5 / 10 / 0 / 0` | 渲染混合、剔除与深度写入状态 |

### 5.2 `VFX_Mesh_FresnelShield.shader` (`VFXCore/Mesh Fresnel Shield`)

| 属性名 | 类型 | 默认值 | 说明 |
| :--- | :--- | :--- | :--- |
| `_FresnelColor` | `Color (HDR)` | `(0.25, 1.2, 2.2, 1.0)` | 菲涅尔边缘发光色（HDR） |
| `_CoreColor` | `Color (HDR)` | `(0.04, 0.2, 0.4, 0.25)` | 护盾/晶体中心填充色 |
| `_FresnelPower` | `Range(0.2, 12)` | `3.0` | 菲涅尔锐度幂次 |
| `_FresnelBias` | `Range(0, 1)` | `0.05` | 菲涅尔基础偏置 |
| `_InvertFresnel` | `Float (Toggle)` | `0` | 反转 Fresnel（`1` 时中心亮边缘暗，适合能量球核） |
| `_EmissionIntensity` | `Range(0, 20)` | `1.0` | 整体 HDR 亮度倍率 |
| `_FlowTex` | `2D` | `"white"` | 能量流纹贴图（双层复用采样 R 通道） |
| `_FlowScroll` | `Vector` | `(0, 0.35, 0.15, -0.25)` | `XY` = 第一层滚动速度，`ZW` = 第二层滚动速度 |
| `_FlowLayer2Tiling` | `Vector` | `(1.35, 1.35, 0, 0)` | 第二层贴图平铺倍率（`XY`） |
| `_FlowIntensity` | `Range(0, 5)` | `0.85` | 双层能量流纹叠加强度 |
| `_FlowColor` | `Color (HDR)` | `(0.4, 1.1, 1.8, 1.0)` | 能量流纹乘色 |
| `_UseDissolve` / `_DissolveTex` / `_DissolveScroll` / `_DissolveAmount` / `_DissolveSoftness` / `_EdgeWidth` / `_EdgeColor` | 同 Uber | 默认开启 | 护盾展开/破碎溶解与边缘高亮 |
| `_UseLut` / `_LutTex` / `_LutRow` / `_LutRowCount` / `_LutPower` | 同 Uber | 默认关闭，`Row=1` | 可选 LUT 瞬切元素护盾/冰刺 |
| `_UseVertexWave` | `Keyword (_USE_VERTEX_WAVE)` | `0` | 开关沿法线脉冲波动 |
| `_VertexWaveAmp` / `_VertexWaveFreq` / `_VertexWaveSpeed` | `Range` | `0.025 / 4.0 / 2.5` | 顶点脉冲振幅、空间频率与时间速度 |
| `_UseDepthIntersection` | `Keyword (_USE_DEPTH_INTERSECTION)` | `1` | 开关场景深度交界高亮（护盾/冰刺贴地亮边） |
| `_IntersectionDepth` | `Range(0, 5)` | `0.6` | 交界亮边检测深度（米） |
| `_IntersectionPower` | `Range(0.5, 8)` | `2.0` | 交界亮边衰减锐度 |
| `_IntersectionColor` | `Color (HDR)` | `(0.6, 2.0, 3.2, 1.0)` | 交界亮边 HDR 色 |
| `_UseSoftParticles` / `_SoftParticleFade` | `Keyword / Range` | `0 / 0.5` | 独立可选软粒子淡出 |
| `_UseCustomStreams` | `Keyword (_USE_CUSTOM_STREAMS)` | `0` | 开关 `TEXCOORD1` 粒子自定义流 |
| `_SrcBlend` / `_DstBlend` / `_Cull` / `_ZWrite` | `Enum` | `5 / 10 / 0 / 0` | 渲染状态（双面渲染自动翻转背面法线） |

### 5.3 `VFX_Ribbon_Trail.shader` (`VFXCore/Ribbon Trail`)

| 属性名 | 类型 | 默认值 | 说明 |
| :--- | :--- | :--- | :--- |
| `_BaseColor` / `_EmissionIntensity` | `Color (HDR) / Range` | `(1,1,1,1) / 1.5` | 基础 HDR 乘色与亮度 |
| `_MainTex` / `_MainScroll` / `_UseMainRAsAlpha` | `2D / Vector / Toggle` | `"white" / (-2,0,0,0) / 0` | 主流纹贴图与高速滚动速度 |
| `_SwapUVAxis` | `Float (Toggle)` | `0` | `0` 沿 U 轴拖尾，`1` 沿 V 轴拖尾（适配任意条带/锥筒 UV） |
| `_FlipTrailDir` | `Float (Toggle)` | `0` | 一键翻转头尾方向（默认 `u=1` 头，`u=0` 尾） |
| `_UseDistortion` / `_DistortTex` / `_DistortScroll` / `_DistortStrength` | `Keyword / 2D / Vector / Range` | `1 / "gray" / (-1.4,0.35) / 0.06` | 二次噪声扰动 |
| `_HeadFade` / `_TailFade` / `_EdgeFade` | `Range` | `0.08 / 0.35 / 0.25` | 头部淡入、尾部淡出、两侧羽化遮罩 |
| `_UseDissolve` / `_DissolveTex` / `_DissolveScroll` / `_DissolveAmount` | 同 Uber | `1 / "white" / (-1.2,0) / 0` | 溶解噪声与基础溶解阈值 |
| `_TailDissolveStrength` | `Range(0, 1.5)` | `0.65` | 沿尾部梯度递增的溶解侵蚀强度（形成收尾拉丝） |
| `_TailDissolvePower` | `Range(0.25, 6)` | `1.6` | 尾部溶解梯度曲线幂次 |
| `_DissolveSoftness` / `_EdgeWidth` / `_EdgeColor` | 同 Uber | `0.1 / 0.08 / HDR橙` | 溶解边缘柔和度与焦灼亮边 |
| `_UseLut` / `_LutTex` / `_LutRow` / `_LutRowCount` / `_LutPower` | 同 Uber | 默认关闭 | 可选 LUT 瞬切元素刀光/射线 |
| `_UseSoftParticles` / `_SoftParticleFade` / `_UseCustomStreams` | 同 Uber | `0 / 0.4 / 0` | 软粒子与粒子 Ribbon `Custom1` 流支持 |
| `_SrcBlend` / `_DstBlend` / `_Cull` / `_ZWrite` | `Enum` | `5 / 1 / 0 / 0` | 默认 Additive，可一键改 `_DstBlend=10` 切 Alpha Blend |

### 5.4 `VFX_Distortion_HeatHaze.shader` (`VFXCore/Distortion Heat Haze`)

| 属性名 | 类型 | 默认值 | 说明 |
| :--- | :--- | :--- | :--- |
| `_DistortTex` | `2D` | `"bump"` | 噪声图（RG 通道）或切线空间法线贴图 |
| `_IsNormalMap` | `Keyword (_DISTORT_NORMAL_MAP)` | `0` | 为 `1` 时通过 `UnpackNormal` 解码法线贴图 |
| `_DistortScroll` | `Vector` | `(0, 0.35, 0.08, 0.22)` | `XY` = 第一层滚动，`ZW` = 第二层滚动（全 0 关闭第二层） |
| `_DistortStrength` | `Range(0, 0.25)` | `0.035` | 屏幕空间 UV 折射偏移强度（自带屏幕边缘保护衰减） |
| `_MaskTex` / `_UseMaskRAsAlpha` | `2D / Toggle` | `"white" / 1` | 径向/自定义遮罩贴图 |
| `_UseRadialMask` / `_RadialSoftness` / `_MaskPower` | `Keyword / Range` | `1 / 0.5 / 1.2` | 内置程序化圆形柔和遮罩，零方框硬边 |
| `_DepthAwareDistortion` | `Keyword (_DEPTH_AWARE_DISTORTION)` | `1` | 深度防前景穿帮（自动抑制前景物体被背后热浪拉扯） |
| `_SoftParticleFade` | `Range(0, 5)` | `0.3` | 软粒子淡出距离 |
| `_TintColor` / `_TintAmount` | `Color (HDR) / Range` | `(1,1,1,1) / 0` | 可选轻微热浪/空间氛围染色 |
| `_ChromaticAberration` | `Range(0, 0.02)` | `0.0` | 可选 3-tap 径向色散（适合冲击波） |
| `_UseCustomStreams` | `Keyword (_USE_CUSTOM_STREAMS)` | `0` | 开关 `TEXCOORD1` 粒子自定义流（`x`=淡入淡出，`y`=强度乘数，`w`=V偏移） |
| `_Cull` | `Enum` | `0` (`Off`) | 面剔除模式 |

---

## 6. 与标准程序化 3D VFX Mesh 推荐搭配

| 典型特效 | 推荐 Mesh | 推荐 Shader | 关键参数建议 |
| :--- | :--- | :--- | :--- |
| 火球外壳 / 火焰柱 | `FlameDome` / `CylinderBeam` | `VFX_Uber_FlowDissolve` | `_UseLut=1`, `_LutRow=0`, `_MainScroll=(0,-1.2)`, `_DstBlend=1` |
| 火球彗尾 / 能量射线 | `TaperedCone` / `CylinderBeam` | `VFX_Ribbon_Trail` | `_SwapUVAxis=1`（若 V 沿轴向）, `_TailDissolveStrength=0.8` |
| 弧形刀光 / 蓄力丝带 | `ArcSlash` / `TwistedRibbon` | `VFX_Ribbon_Trail` | 开启顶点色梯度 + `_EdgeFade=0.2` + `_TailDissolveStrength=0.7` |
| 能量护盾 / 冰刺晶体 | `HemisphereShield` / `IceSpikeCrystal` | `VFX_Mesh_FresnelShield` | `_UseDepthIntersection=1`, `_UseVertexWave=1`（护盾）, `_FresnelPower=3.5` |
| 爆炸冲击波 / 火焰热浪 | `ShockwaveRing` / Billboard Quad | `VFX_Distortion_HeatHaze` | `_UseRadialMask=1`, `_DepthAwareDistortion=1`, `_ChromaticAberration=0.004` |
