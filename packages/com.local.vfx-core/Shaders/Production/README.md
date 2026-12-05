# Production 6-Way + MotionVector Fluid Shader (`packages/com.local.vfx-core/Shaders/Production/`)

面向 **Unity 6 (`6000.3.24f1`) + URP 17 + SRP Batcher (`UnityPerMaterial`)** 的商业生产级体积流体爆炸着色器 `VFX_Production_6WayMotionVector.shader`（菜单路径：`VFXCore/Production 6-Way MotionVector`）。全部变体均采用 `shader_feature_local`，零 Built-in 管线遗留 API，完整适配暗室影棚、白昼户外与高对比实战关卡场景。

---

## 1. 4 张 2K 8×8 Atlas 通道与导入设置锁定约定

所有贴图应保持 `Wrap Mode = Clamp`、`Filter Mode = Bilinear`（建议开启 `Mip Maps` 或视颗粒感按需关闭），并与 Blender 离线流体烘培输出 100% 通道对齐：

| Shader 属性 | 建议分辨率 / 网格 | 颜色空间 (`sRGB`) | 通道定义 |
| :--- | :---: | :---: | :--- |
| `_Atlas6WayPos` | 2048×2048 (`8×8`) | **Linear** (`sRGB = Off`) | `R = +X Right`, `G = +Y Top`, `B = +Z Front (朝向相机)`, `A = Smoke Alpha` |
| `_Atlas6WayNeg` | 2048×2048 (`8×8`) | **Linear** (`sRGB = Off`) | `R = -X Left`, `G = -Y Bottom`, `B = -Z Back`, `A = Fire Core Temperature Mask` |
| `_AtlasEmission` | 2048×2048 (`8×8`) | **sRGB** (`sRGB = On`) | `RGB = 物理黑体火核自发光颜色`, `A = Fire Core Alpha` |
| `_AtlasMotionVec` | 2048×2048 (`8×8`) | **Linear** (`sRGB = Off`, `Compression = None` 或高质量 `BC7`) | `RG = 2D 光流 [0..1]` (`0.5` 为零位移，`R > 0.5` 向右，`G > 0.5` 向上) |

> **关键提示**：`_Atlas6WayPos`、`_Atlas6WayNeg` 与 `_AtlasMotionVec` **严禁**勾选 `sRGB (Color Texture)`，否则线性光流零点 `0.5` 与 6 轴散射系数会发生 Gamma 畸变导致帧间拉扯错位与暗部发死。

---

## 2. 双模式 Flipbook 驱动与 Shuriken Vertex Streams 配置

### 模式 A：粒子系统驱动（默认开启 `_UseParticleFlipbook = 1`）

在 Unity Shuriken `ParticleSystem` 上按以下顺序配置：
1. 开启 **Texture Sheet Animation** 模块：
   - `Mode = Grid`
   - `Tiles`: `X = 8`, `Y = 8`（与材质 `_Cols = 8, _Rows = 8` 保持一致）
   - `Animation = Whole Sheet`，按需配置 `Frame over Time` 曲线（支持慢动作、加速爆燃或定格）
2. 开启 **Renderer → Custom Vertex Streams**，严格按以下顺序配置顶点流：

| 顺序 | Shuriken Vertex Stream | Shader 绑定语义 | 说明 |
| :---: | :--- | :--- | :--- |
| 1 | `Position` | `POSITION` | 顶点位置 |
| 2 | `Normal` | `NORMAL` | 顶点法线 |
| 3 | `Color` | `COLOR` | 粒子整体颜色与生命周期淡出 (`Alpha`) |
| 4 | `UV` (`TEXCOORD0.xy`) | `TEXCOORD0.xy` | 当前帧 Atlas 格坐标 `UV0` |
| 5 | `UV2` (`TEXCOORD0.zw`) | `TEXCOORD0.zw` | 下一帧 Atlas 格坐标 `UV1` |
| 6 | `AnimBlend` (`TEXCOORD1.x`) | `TEXCOORD1.x` | 帧间插值系数 `blend [0..1]` |
| *(可选)* 7 | `Custom1.xyzw` (`TEXCOORD2.xyzw`) | `TEXCOORD2.xyzw` | 仅在材质勾选 `_UseCustomStreams` 时启用 |

> **Anti-Atlas-Bleed 保护**：Shader 自动根据 `_Cols / _Rows` 与贴图 `_TexelSize * 0.5` 半纹素内缩边距，把光流偏移后的 `uv0Warped` 和 `uv1Warped` 严密钳位在各自图集格内，杜绝高速光流下跨格串采隔壁帧像素的边缘黑线或闪烁。

### 模式 B：非粒子单 Quad / 材质球预览模式（关闭 `_UseParticleFlipbook = 0`）

- 适用于普通 `MeshRenderer` Quad 展示台、Shader 测试台或脚本通过 `MaterialPropertyBlock` 逐帧控制进度。
- Shader 自动依据 `_Cols = 8`、`_Rows = 8` 与 `_FrameProgress [0..1]` 计算左上角起始（行优先）的两帧 `UV0 / UV1 / blend`，同样享受完整的光流防渗漏插值与 6-Way 动态体积受光。

### 可选 `Custom1` 粒子流通道约定（默认关闭 `_UseCustomStreams = 0`）

| 通道 | 含义 | 默认值 |
| :---: | :--- | :---: |
| `Custom1.x` | 手动模式下的帧进度偏移（粒子模式不使用） | `0.0` |
| `Custom1.y` | 火核与内部爆心反光衰减量 (`0 = 全亮, 1 = 完全冷却熄灭`) | `0.0` |
| `Custom1.z` | 黑体自发光强度额外增量（叠加至 `_EmissionIntensity`） | `0.0` |
| `Custom1.w` | 内部爆心反光强度额外增量（叠加至 `_InnerLightIntensity`） | `0.0` |

---

## 3. 核心参数推荐值（暗黑写实体积爆炎基准）

| 分组 | 参数 | 推荐值 | 说明 |
| :--- | :--- | :---: | :--- |
| 光流插值 | `_Cols` / `_Rows` | `8` / `8` | 对应 64 帧 8×8 图集 |
| 光流插值 | `_MotionStrength` | `0.65 ~ 0.90`（默认 `0.75`） | 数值越大帧间形变融合越柔顺；过大可能导致高速尖角拉丝，建议在慢动作 `0.25x` 下微调 |
| 体积受光 | `_SmokeAlbedoTint` | `(0.34, 0.31, 0.29, 1.0)` | 暖炭灰烟雾本色，亮白昼厚重沉稳，暗室不发灰 |
| 体积受光 | `_MainLightIntensity` | `1.0 ~ 1.2`（默认 `1.05`） | 自动读取 URP `GetMainLight()`；零主光暗室自动回退 `(0.45, 0.78, -0.42)` 3D 影棚主光防死黑 |
| 半球环境 | `_AmbientTopColor` / `_AmbientBottomColor` | `(0.24, 0.28, 0.36)` / `(0.16, 0.12, 0.10)` | 冷天光 + 暖地反射，赋予浓烟清晰上下体积层次 |
| 内部爆心 | `_InnerLightDir` | `(0.0, -0.65, 0.45, 0.0)` | 模拟爆心与灼热地裂从下方与内侧向上照亮浓烟底部褶皱 |
| 内部爆心 | `_InnerLightColor` (HDR) | `(2.8, 0.78, 0.14, 1.0)` | 熔岩炽橙内照光 |
| 内部爆心 | `_InnerLightIntensity` / `_InnerScatterPower` | `1.45` / `1.6` | 受 `_Atlas6WayNeg.a` 温度遮罩与 `_FireFade` 同步驱动，冷却后自然熄灭 |
| 真径向爆心光 | `_UseRadialBlastLight` | `0.0`（向后兼容默认关，多团实战建议 `0.85 ~ 1.0`） | 开启后按片元世界坐标指向 `_BlastCenterWS` 的真实 3D 方向动态投影至相机 6-Way 基底，使周边各方位云团面向爆心一侧烟褶精准吃上橙红内透光 |
| 真径向爆心光 | `_BlastCenterWS` / `_BlastInnerRadius` | `(0, 0.65, 0, 0)` / `6.5` | 爆心世界坐标与距离线性衰减半径（米） |
| 黄昏月光轮廓 | `_MoonRimColor` / `_MoonRimIntensity` | `(0.32, 0.45, 0.72, 1)` / `0.0`（夜战建议 `0.25 ~ 0.45`） | 利用 6-Way `+Y` 顶光通道与低发光遮罩为冷却后的厚重黑炭烟顶叠加克制冷月蓝轮廓光，增强黄昏/夜空剪影层次 |
| 黑体火核 | `_EmissionIntensity` | `2.8 ~ 4.2`（默认 `3.2`） | 配合 URP Bloom 脉冲制造高动态爆心闪光 |
| 实时烟流与羽化 | `_SmokeDensityGamma` | `1.0`（默认兼容旧材质；真烟柔羽建议 `1.35 ~ 1.75`） | 对 `smokeAlpha` 应用安全幂曲线，高于 `1.0` 时大幅柔化厚重硬边，呈现丝绒般半透明真烟羽缘，消除实心泥坨/棉球感 |
| 实时烟流与羽化 | `_SmokeFlowSpeed` / `_SmokeFlowDistort` / `_SmokeFlowFreq` | `(0, 0.35, 0, 0)` / `0.0`（推荐启用 `0.015 ~ 0.045`） / `4.5` | 零额外贴图槽的程序化 C2 平滑 2D 流体平流扭曲，严格锁定在单格防渗安全区内（含格边软保护 + 半纹素钳位），保证中后段逐帧持续向上翻涌流动不僵化 |
| 实时烟流与羽化 | `_WispyErodeStrength` / `_WispyErodeSoftness` | `0.0`（推荐启用 `0.65 ~ 0.90`） / `0.25` | 依据粒子 Alpha 衰减进度 `1 - input.color.a` 与向上飘动的双倍频烟丝噪声，在消散期从边缘撕碎成缕缕轻烟丝飘散化无，杜绝整坨均匀淡出变幽灵 |
| 深度混合 | `_SoftParticles` / `_SoftParticleFade` | 实战场景开启 `1` / `0.5 ~ 0.8` | 需在 URP Asset 开启 `Depth Texture`，消除浓烟穿过地面与石柱时的硬切交线 |
| 渲染状态 | `_SrcBlend` / `_DstBlend` / `_Cull` / `_ZWrite` | `SrcAlpha (5)` / `OneMinusSrcAlpha (10)` / `Off (0)` / `Off (0)` | 标准透明混合，同时完美兼容黑烟遮挡与 HDR 火核高光 |

---

# Production Volumetric Blast 3D (`VFX_Production_VolumetricBlast3D.shader`)

面向 **Unity 6 (`6000.3.24f1`) + URP 17 + SRP Batcher (`UnityPerMaterial`)** 的 100% 原创自研**多瓣融合真 3D 体积爆炎着色器**（菜单路径：`VFXCore/Production Volumetric Blast 3D`）与配套确定性节奏驱动 `VfxVolumetricBlastDriver.cs`（`Local.VfxCore.Runtime`）。

## 1. 核心架构与渲染状态

- **渲染管线与混合**：`UniversalPipeline`、`Queue = Transparent`、`Cull Front`（背面包围盒光栅化，相机在体积外/内均零穿帮）、`ZWrite Off`、`ZTest Always`、`Blend One OneMinusSrcAlpha`（Front-to-Back 预乘体积积分）。
- **变体关键词**：仅使用两个 `shader_feature_local`（`_DEPTH_CLIP` 与 `_SELF_SHADOW`，默认全开），全 4 变体 100% 通过 `fxc.exe /WX` 零告警校验。
- **解析深度软贴地**：在归一化对象空间 `[-1, 1]^3` 以世界米距参数化射线 AABB 求交，与 URP `SampleSceneDepth` 转换后的世界射线距离执行 `tFar = min(tFar, tScene)` 并施加 `_ContactSoftness` 柔和接触衰减，零硬切线绕过地面与石柱。

## 2. 6 大核心图形学特性（v7 基准 + v8 双场实战技能升级）

1. **5 瓣非对称平滑融合 SDF (`SmoothMinPoly`)**：通过 `_Lobe0` ~ `_Lobe4` + `_SmoothUnionK` 融合出非对称火山蘑菇云（主核 + 左右肩瓣 + 贴地前滚裙瓣 + 顶冠瓣），彻底打破单球僵硬感；靠近包围盒边界自动衰减有效位移 (`EvalEffectiveDisplacement`) 杜绝高位移外缘浮沫小点。
2. **5 阶折叠绝对值湍流 (`FBM5_Billowy`) + 3D 旋度偏移 + 由内向外掏空**：`lacunarity = 2.07`, `gain = 0.54`，加入轻微三维旋度偏移 `EvalBlastCurlOffset` 消除轴向横条纹；每阶融合折叠 Perlin 与反相 Worley 鼓包并叠合 G/B 细纹；尾段通过 `_CoreHollow` + `_CoreShrink` + `_EdgeSoftness` + `_SmokeDecompress` 实现质量守恒变稀与由内向外有机镂空消散。
3. **纯 C# 静态缓存无缝 32³ / 64³ 周期 3D 梯度噪声 (`Texture3D`)**：由 `VfxVolumetricBlastDriver` 首次懒加载并按分辨率分别静态缓存（`sharedNoiseVolume32` / `sharedNoiseVolume64`，LUT 预计算线性 `O(N³)` 算法，64³ 首次生成实测远低于 250ms；R/G/B 分别为 period 4/8/16 无缝周期 Perlin 梯度噪声，A 为 period 4 周期反相 Worley 鼓包噪声；未绑定时自动回退解析 3D Hash 噪声）。
4. **v8 耦合双场「饱满火球非线性向心收缩 × 烟云反向外扩」（100% 向后兼容 v7）**：
   - 默认 `_FireFieldEnable = 0.0`、`_CraterBounceBoost = 0.32`、`_SmokeDecompress = 0.0`，所有 v7 材质与 `BlastCadenceProfile.V7Volumetric` 行为 100% 不变。
   - 启用 `_FireFieldEnable = 1.0`（`BlastCadenceProfile.V8CombatSkill`，默认 `1.52s` 干脆实战节奏）后：
     - **火球场 (`_FireCoreCenter`, `_FireCoreRadius`, `_FireShapeAniso`, `_FireShellSoftness`, `_FireDominance`)**：`0.02~0.14s` 四次缓出急膨至 `r = 0.55` 撑满 75%~85% 爆心；`0.14~0.34s` 饱满高能翻卷燃烧；`0.34~0.74s` 经“慢起剥离 (`0.52→0.40`) → 加速向心坍缩 (`0.40→0.14`) → 干脆熄灭 (`0.14→0.00`)”非线性由外向内收缩，同时同一 5 阶湍流啃噬火边撕出凌厉火舌并经 `#513000` 桥梁防粉红过渡。
     - **反向外扩烟云 (`_SmokeDecompress`)**：`0.04~0.32s` 贴地 1:1 咬合焦坑（归一化半径 `~0.52`），`0.24~1.50s` 五瓣持续向外膨胀扩散至 `~0.85`（净外扩 `+65%`，水平质心稳定零横飘），同步质量守恒变稀、`_CoreHollow` 自 `0.78s` 有机镂空、`_Opacity` 于 `1.48~1.52s` 干脆收净（在 `1.80s` 循环中 `t >= 1.54s` 严格静寂闭环）。
     - **地坑暖反弹光 (`_CraterBounceBoost`)**：`0.08~0.70s` 保持 `1.15` 托亮底部翻卷烟瓣，`0.70~1.15s` 平滑回落至 `0.25`。
5. **自适应壳层加密步进 + 首次命中表面精定位（消灭无 TAA 静态 IGN 半调颗粒）**：主射线步进总步数上限严格锁在 `min(_MaxSteps, 96)` 内；命中体积壳层（`coarseSdf < _Displacement + 0.16`）自动加密至 `0.55 * stepLenWS` 并保持 Beer-Lambert 步长不变积分，静态 IGN 抖动振幅收敛至 `0.42 * stepLenWS`，首次击中表面壳层先做 1 步沿射线回退半步的等值面精定位再算 3 轴差分法线。
6. **URP 17 体积光照、4 步 Beer-Lambert 自阴影与确定性 `MaterialPropertyBlock` 驱动**：沿 `GetMainLight().direction` 执行 4 步阴影步进、双瓣 Henyey-Greenstein 相位散射、半球环境光与黄昏冷月脊线；`VfxVolumetricBlastDriver` 实现 `IVfxReplayable` 并暴露 `CurrentFireRadius`、`CurrentFireIntensity`、`CurrentSmokeSpreadFactor`、`CurrentSmokeDecompress`、`CurrentOpacity`、`CurrentNoiseResolution`、`CurrentCraterBounceBoost` 只读调试属性供 EditMode 自动化校验。
