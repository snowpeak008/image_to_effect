# Unity 6 无序列帧 VFX 生产管线规范（`VFX_PIPELINE_U6`）

> **适用基线**：Unity `6000.3.24f1`（兼容 `6000.0+`）+ URP `17.3.0`（URP 17）+ Linear 色彩空间 + HDR & ACES Bloom。  
> **适用范围**：Tony 自家多项目内部通用生产规范；本仓负责沉淀跨项目可复用包（`packages/com.local.vfx-core/`）、程序化生成工具（`tools/texgen/`）与蓝图文档（`docs/`）。

---

## 1. 核心原则、法务边界与跨项目复用

### 1.1 四条生产铁律
1. **彻底禁用序列帧（Zero Flipbook）**：
   - 全部特效统一采用 **「粒子系统（Shuriken / VFX Graph）+ 标准 UV 3D Mesh + 单张/无缝贴图在 Shader 中通过 UV 滚动、噪声畸变、阈值溶解、Fresnel 与 256×4 LUT 演化」** 的实时方案。
   - 严禁引入或新生产 Sprite Sheet / Flipbook 序列帧（包括已剔除的 Brackeys `flipbooks/` 与 `predrawn/`）。
2. **内部多项目使用与仓库隔离红线**：
   - 仅限 Tony 自家游戏与多项目内部使用；**严禁将含第三方/Asset Store EULA 素材的沙盒工程（`vfx-lab-u6/`）或原始素材收件箱（`_asset_inbox/`）提交至公开 git 仓库**（两者均已列入 `.gitignore`）。
   - 公开仓库仅保留 100% 自研或清晰开源/CC0 归属的代码、Shader、生成器与规范文档。
3. **非破坏性参数调优铁律**：
   - 所有配方自动化调参统一经 `VfxParamTool` 输出 `<原名>_mod.prefab` 与 `<材质名>_mod.mat` 副本，**绝不覆盖原始 Prefab 与原始材质**。
4. **多窗口 Unity 互斥铁律**：
   - 启动 `vfx-lab-u6/` 或执行 `u6_cli.py` 前必须先通过 `ffpane_lock` 持有 `unity` 锁，命令完成后立即释放，严禁双开同一 Unity 工程。

### 1.2 跨项目一键复用机制

| 复用资产 | 维护位置 | 目标 Unity 6 游戏工程引入方式 |
| :--- | :--- | :--- |
| **核心 Shader + 3D Mesh 生成器 + 参数工具** | `packages/com.local.vfx-core/`（UPM 本地包，`com.local.vfx-core@0.1.0`） | 在目标工程 `Packages/manifest.json` 的 `dependencies` 中增加一行：`"com.local.vfx-core": "file:<相对路径>/packages/com.local.vfx-core"` |
| **确定性无缝噪声 / 遮罩 / 6 元素 LUT 生成器** | `tools/texgen/`（纯 Python：`numpy` + `Pillow`，零 Unity 依赖） | 任意工程执行 `python tools/texgen/generate_vfx_textures.py --out <目标目录> --size 512 --seed 42 --verify` 字节级复现 19 张 CC0 贴图 |
| **跨项目公用本地 ComfyUI 服务** | `F:\workwork\tools\Comfy-Desktop`（已独立脱离 E 盘，含 SD 1.5 fp16 / DreamShaper 8 / SoftEdge ControlNet 与 `comfy_seamless_tiling.py`） | 任意项目通过 HTTP API（`127.0.0.1:8188`）或参考 `F:\workwork\tools\Comfy-Desktop\README_SHARED_TOOL.md` 调用批量生成 512×512 单图/无缝流纹/溶解遮罩 |

### 1.3 目标工程 URP 17 前置配置
在任意引入 `com.local.vfx-core` 的 Unity 6 工程中，当前生效的 `UniversalRenderPipelineAsset`（如 `Assets/Settings/PC_RPAsset.asset`）与 `VolumeProfile` 需开启：
- **Color Space**：`Linear`
- **Depth Texture**：`On`（软粒子、深度交界高亮、`VFX_Distortion_HeatHaze` 前景防穿帮必需）
- **Opaque Texture**：`On`（`VFX_Distortion_HeatHaze` 屏幕折射必需）
- **HDR & Color Grading**：`HDR = On`、`Color Grading Mode = HighDynamicRange`
- **全局 Post-Processing Volume**：开启 `Tonemapping (ACES)` 与 `Bloom`（参考标尺：`threshold = 0.9`, `intensity = 0.45`, `scatter = 0.65`, `highQualityFiltering = true`）

---

## 2. 三路（+英雄级按需）贴图生产分工与 Unity 6 导入规范

### 2.1 贴图生产分工矩阵

| 生产路线 | 工具与目录 | 产出定位与优势 | 许可与注意事项 |
| :--- | :--- | :--- | :--- |
| **路线 1：程序化生成（数学底座）** | `tools/texgen/` → `_asset_inbox/proc-textures/`（19 张：7 无缝 + 6 遮罩 + 6 LUT） | **严格环面数学无缝**噪声（FBM/Warped Flame/Voronoi 细胞与裂纹/竖条纹/无散度 Curl）、**零均值 RG 畸变图**、**Rank 直方图均衡线性溶解遮罩**、**四边严格归零粒子遮罩**、**6 元素 256×4 LUT**。固定种子 SHA-256 100% 复现。 | 100% 自研 CC0；首选作为所有 Shader 的噪声/畸变/溶解/LUT 基石。 |
| **路线 2：本地公用 ComfyUI（手绘质感量产）** | `F:\workwork\tools\Comfy-Desktop` → `_asset_inbox/ai-textures/`（9 张标杆：3 Alpha 粒子 + 3 无缝流纹 + 3 无缝溶解） | 挂载 `SeamlessTileModel` + `SeamlessVAEDecode` 实现 UNet/VAE 全循环卷积无缝（`seam_ratio ≈ 0.83–1.19`）；512×512 单张约 **3 秒**（RTX 3060 Ti 显存 3.5–4.8 GB）；经 `postprocess_and_verify.py` 自动黑底抠像 + 14 轮 RGB 外扩去灰边 / 循环高斯+CDF 均衡溶解。 | **禁止 SD 1.5 直出 1024**（慢 5 倍且易出重复伪影，需 1024 时用 512 + 2× 轻量超分）；自然烟雾/溶解用 SD 1.5 fp16，高对比风格化单图用 DreamShaper 8。 |
| **路线 3：Brackeys 真 CC0 库（通用快拼件）** | `_asset_inbox/brackeys/extracted/brackeys_vfx_bundle/particles/`（185 张：93 `alpha/` + 92 `opague/`） | Picster + Kenney 源站核实真 CC0 1.0 单张贴图，适合快速补齐通用碎屑、烟团、电弧、光斑、星芒与射线。 | **严禁按文件名盲选**（见下方避坑表）；`opague/` 含 42 张 Alpha 恒 255 伪透明黑底图，绝不可直接用于 Alpha Blend；原始 zip 内已废弃的 `flipbooks/` 与有 CC BY 冲突的 `predrawn/` 禁止再解压使用。 |
| **路线 4（按需）：英雄级主视觉单图** | `codex-image-studio`（在线大模型生图） | 仅用于 **复杂语义/高辨识度主视觉**（如独特法阵符文、风格定调单图、异形图腾），弥补 SD 1.5 语义弱项。 | 产出单图同样过 `_asset_inbox/ai-textures/scripts/postprocess_and_verify.py` 做四边归零与 RGB 外扩后入项目。 |

#### Brackeys CC0 留用贴图必读避坑表
| 文件名模式 | 真实画面 / 通道实测特征 | 正确用法 |
| :--- | :--- | :--- |
| `spark_01~07`（alpha/opague） | 实为 **分叉闪电 / 锯齿电弧**，并非圆点火星 | 用于雷电/刀光伴生电弧；圆点飞溅火星改用 `_asset_inbox/proc-textures/masks/mask_radial_sharp_core.png` |
| `circle_01~04` vs `circle_05` | `01~04` 为 **空心圆环**；`05` 为 **实心径向光球** | 按形状取用，勿把 `circle_05` 当空心环 |
| `trace_01 / 06 / 07` | 实为 **笔直光束射线**，并非折线闪电 | 适合子弹曳光、激光束叠加 |
| `slash_01~04` | 实为 **光滑月牙刀光/弧光**，并非碎片 | 适合粒子斩击辅层 |
| `symbol_01` | 实为 **实心爱心（Heart）**，并非法阵符文 | 仅用于治愈/魅力类粒子 |
| `particles/opague/*` | 42 张 RGBA 的 Alpha 恒为 255（黑底伪透明），另含 P/L 索引灰度图 | 仅用于 **Additive（`_DstBlend = 1`）** 或在 Shader 开启 **`_UseMainRAsAlpha = 1`**，优先选用 `particles/alpha/*_a.png` |

### 2.2 Unity 6 TextureImporter 照抄规范表

将贴图导入 `vfx-lab-u6/` 或正式游戏工程的 `Assets/` 时，严格按下表配置（建议用 Editor `AssetPostprocessor` 按目录/前缀自动套用）：

| 贴图类别 | 典型代表 | Texture Type | sRGB (Color) | Alpha Source / Transparency | Wrap Mode | Filter Mode | Generate Mip Maps | Compression | 对应 Shader 开关要点 |
| :--- | :--- | :--- | :---: | :--- | :---: | :---: | :---: | :--- | :--- |
| **单张 Alpha 粒子 / 遮罩** | `alpha_flame_tongue.png`、`alpha_soft_smoke_puff.png`、`mask_radial_sharp_core.png`、`particles/alpha/*_a.png` | `Default` | **`true`**（彩色） / `false`（纯白灰度遮罩） | `Input Texture Alpha` / **`Alpha Is Transparency = true`** | **`Clamp`** | `Bilinear` | `true`（已做 RGB 外扩不发黑） | `Normal Quality` / `HQ` | `_UseMainRAsAlpha = 0` |
| **彩色无缝流纹** | `seamless_flame_flow.png`、`seamless_energy_wisps.png` | `Default` | **`true`** | `None` | **`Repeat`** | `Bilinear` | `true` | `Normal Quality` | 作主贴图配 LUT 或黑底灰度 Alpha 时设 `_UseMainRAsAlpha = 1` |
| **灰阶无缝流动噪声** | `noise_warped_flame.png`、`noise_voronoi_cells.png`、`noise_voronoi_cracks.png`、`noise_fbm_cloud.png`、`noise_streak_vertical.png`、`noise_curl_turbulence.png`、`seamless_smoke_turbulence.png` | `Default` | **`false` (Linear)** | `None` | **`Repeat`** | `Bilinear` | `true` | `High Quality`（或 `R8`） | 作 `_MainTex` 需透明时设 **`_UseMainRAsAlpha = 1`**；作 `_FlowTex` / `_DistortTex` 直接采 R/RG |
| **无缝溶解遮罩** | `dissolve_organic_fire.png`、`dissolve_crystalline_ice.png`、`dissolve_organic_burn.png`、`dissolve_crystalline_crack.png`、`dissolve_cloud_erosion.png` | `Default` | **`false` (Linear)** ⚠️ | `None` | **`Repeat`** | `Bilinear` | `true` | `High Quality`（或 `R8`） | **严禁开 sRGB**，否则 Gamma 曲线会破坏线性溶解节奏 |
| **RG 空间畸变图** | `distort_rg_turbulence.png` | `Default`（推荐）或 `Normal map` | **`false` (Linear)** ⚠️ | `None` | **`Repeat`** | `Bilinear` | `false` 或 `true` | **`None` 或 `High Quality`** ⚠️ | `Default` 导入配 **`_IsNormalMap = 0`**（推荐，零平台通道重排）；若设 `Normal map` 则配 `_IsNormalMap = 1` |
| **256×4 元素色彩 LUT** | `lut_fire.png`、`lut_ice.png`、`lut_lightning.png`、`lut_poison.png`、`lut_holy.png`、`lut_shadow.png` | `Default` | **`true`** | `None` | **`Clamp`** ⚠️ | `Bilinear`（单色带平滑）或 `Point`（多行硬切） | **`false` (Off)** ⚠️ | **`None`** ⚠️ | 禁压缩防色阶断层、禁 Mipmap 防远距行间串色；单元素图 `_LutRow = 0, _LutRowCount = 4` |

---

## 3. Shader 族、`Custom1` 通道契约与标准 3D Mesh 速查

### 3.1 `com.local.vfx-core` 4 个核心 Shader 职责速查
全部 Shader 位于 `packages/com.local.vfx-core/Shaders/`，均基于 URP 17 `Core.hlsl`、100% 兼容 **SRP Batcher** 与 **GPU Instancing / XR**，无 `PackageRequirements` 上限陷阱；Additive 模式下（`_DstBlend == 1`）由 `VFXCommon.hlsl` 自动切换黑雾衰减。

| Shader 菜单名（文件名） | Render Queue | 默认混合 (`_SrcBlend / _DstBlend`) | 核心能力与适用场景 |
| :--- | :---: | :---: | :--- |
| **`VFXCore/Uber Flow Dissolve`** (`VFX_Uber_FlowDissolve.shader`) | `Transparent` (3000) | Alpha Blend (`5 / 10`) | 主战通用：主贴图滚动 + RG 噪声 UV 畸变 + 焦灼亮边溶解 + 256×4 LUT + 软粒子。适配火焰罩、烟雾、火星、光环、爆发云。 |
| **`VFXCore/Mesh Fresnel Shield`** (`VFX_Mesh_FresnelShield.shader`) | `Transparent` (3000) | Alpha Blend (`5 / 10`) | 3D 网格专用：可反转 Fresnel（双面自动翻转背面法线）+ 双层交错能量流纹 + 沿法线顶点脉动 + **场景深度贴地交界高亮** + 溶解 + LUT。适配能量护盾、冰刺晶体、球核。 |
| **`VFXCore/Ribbon Trail`** (`VFX_Ribbon_Trail.shader`) | `Transparent` (3000) | Additive (`5 / 1`) | 拖尾/刀光专用：`_SwapUVAxis` / `_FlipTrailDir` 轴向一键适配 + 二次噪声扰动 + 头尾/侧边羽化 + **沿尾部梯度递进溶解** + LUT。适配弧形刀光、火球彗尾、光束、螺旋丝带。 |
| **`VFXCore/Distortion Heat Haze`** (`VFX_Distortion_HeatHaze.shader`) | `Transparent+50` (3050) | 固定 `SrcAlpha / OneMinusSrcAlpha` | 空间折射专用：双层滚动噪声/法线采样 `_CameraOpaqueTexture` + 屏幕边缘防拉扯保护 + **深度防前景穿帮** + 内置径向柔罩 + 可选 3-tap 色散。适配热浪、斩击切痕、冲击波。 |

> **混合模式枚举速查**：Alpha Blend = `_SrcBlend 5 / _DstBlend 10`；Additive = `_SrcBlend 5 / _DstBlend 1`；Soft Additive = `_SrcBlend 4 / _DstBlend 1`。完整 118 个属性详见 `packages/com.local.vfx-core/README.md`。

### 3.2 `Custom1.xyzw`（`TEXCOORD1`）粒子通道统一契约
4 个 Shader 均以 **`_UseCustomStreams`（Keyword `_USE_CUSTOM_STREAMS`，默认 `0` 关闭）** 门控：
- **关闭（`0`）**：普通 `MeshRenderer` 安全使用，彻底屏蔽 UV2/Lightmap UV 污染。
- **开启（`1`）**：在 `ParticleSystem -> Renderer -> Custom Vertex Streams` 中严格按序配置：`Position (POSITION.xyz)` → `Normal (NORMAL.xyz)`（3D Mesh 粒子 / `VFX_Mesh_FresnelShield` 必选）→ `Color (COLOR.xyzw)` → `UV (TEXCOORD0.xy)` → `Custom1.xyzw (TEXCOORD1.xyzw)`。

| 通道 | `VFX_Uber_FlowDissolve` | `VFX_Mesh_FresnelShield` | `VFX_Ribbon_Trail` | `VFX_Distortion_HeatHaze` | 关闭流时回退值 |
| :---: | :--- | :--- | :--- | :--- | :---: |
| **`Custom1.x`** | 溶解进度叠加（`saturate(_DissolveAmount + x)`） | 溶解进度叠加（`saturate(_DissolveAmount + x)`） | 溶解进度叠加（`saturate(_DissolveAmount + tail + x)`） | 整体淡入淡出权重乘数（推荐钟形曲线 `0→1→0`） | Uber/Shield/Ribbon: `0`；Distortion: `1` |
| **`Custom1.y`** | 畸变强度乘数（`_DistortStrength * y`） | 双层能量流纹乘数（`_FlowIntensity * y`） | 二次畸变强度乘数（`_DistortStrength * y`） | 折射强度乘数（`_DistortStrength * y`） | `1.0`（开启流后若保持原值请设 Constant `1`） |
| **`Custom1.z`** | HDR 亮度加成（`max(0, _EmissionIntensity + z)`） | HDR 亮度加成（`max(0, _EmissionIntensity + z)`） | HDR 亮度加成（`max(0, _EmissionIntensity + z)`） | 预留（未使用） | `0.0` |
| **`Custom1.w`** | 主贴图 V 轴偏移（`mainUV.y += w`） | 流纹贴图 V 轴偏移（`flowUV.y += w`） | 主流纹沿拖尾轴偏移（`mainUV.x += w`） | 畸变贴图 V 轴偏移（`distortUV.y += w`） | `0.0` |

> **256×4 LUT 行号约定**：`Row 0` = 贴图最顶行，`VFXSampleLUT` 按精确像素中心 `1.0 - (row + 0.5) / rowCount` 采样。`_asset_inbox/proc-textures/luts/lut_*.png` 每张均为单元素 4 行同色 LUT，直接设 `_LutRow = 0, _LutRowCount = 4`；若项目后期合并 4 条元素为单张图集，只需改 `_LutRow = 0..3` 即可零材质增生切换元素。

### 3.3 8 种标准 3D VFX Mesh 规格与 UV 适配速查
由 `packages/com.local.vfx-core/Editor/MeshGen/` 一键生成（默认目录 `Assets/VFXCore/GeneratedMeshes/`，菜单 `VFX Core / Generate Standard VFX Meshes`，已存在资产原地 `CopySerialized` 保留 GUID）：

| Mesh 名称（输出资产名） | 几何特征（Unity 左手系 `+Y` 朝上） | UV 展开约定 | 顶点色 Alpha 渐隐 | 典型 Shader 搭配与 UV 注意事项 |
| :--- | :--- | :--- | :--- | :--- |
| `FlameDome` (`VFX_FlameDome.asset`) | 底部开口流线火焰罩（`r=0.5, h=1.25`） | `U` 环周无缝；`V` 底→顶 `0→1` | 底 `0.20` / 顶 `0.15` | 配 `VFX_Uber_FlowDissolve`，`_MainScroll = (0, -speed, 0, 0)` 向上翻涌 |
| `TaperedCone` (`VFX_TaperedCone.asset`) | 两端开口渐缩锥筒（`r: 0.50→0.10, len=2.0`） | `U` 环周无缝；`V` 底宽→顶窄 `0→1` | 底 `0.15` / 顶 `0.25` | 配 `VFX_Ribbon_Trail` 作彗尾时：设 **`_SwapUVAxis = 1`、` _FlipTrailDir = 1`、`_EdgeFade = 0`**（防 `U=0/1` 出现暗缝） |
| `CylinderBeam` (`VFX_CylinderBeam.asset`) | 两端开口光柱/龙卷筒（`r=0.40, h=3.0`） | `U` 环周无缝；`V` 底→顶 `0→1` | 底 `0.12` / 顶 `0.12` | 配 `VFX_Ribbon_Trail` 同上设 `_SwapUVAxis = 1, _EdgeFade = 0` |
| `ArcSlash` (`VFX_ArcSlash.asset`) | `XZ` 平面弧形刀光带（默认 `220°`, `r: 0.48→1.20`） | `U` 沿挥砍（尾 `0`→头 `1`）；`V` 内缘→外刃 `0→1` | 尾 `0.25` / 头 `0.18` / 内缘 `0.15` | 配 `VFX_Ribbon_Trail` 保持 `_SwapUVAxis = 0, _FlipTrailDir = 0` |
| `ShockwaveRing` (`VFX_ShockwaveRing.asset`) | `XZ` 平面 360° 冲击波环（`r: 0.35→1.00`） | `U` 环周无缝；`V` 内→外 `0→1`（极坐标） | 内 `0.22` / 外 `0.22` | 极坐标 UV 适配无缝噪声图；平面圆形 `mask_shockwave_ring.png` 请改配水平 Billboard Quad |
| `TwistedRibbon` (`VFX_TwistedRibbon.asset`) | 沿 `+Y` 盘旋上升扭曲丝带（`2` 圈, `h=2.20`） | `U` 沿丝带长度 `0→1`；`V` 横跨宽度 `0→1` | 首 `0.15` / 尾 `0.15` / 两侧 `0.15` | 配 `VFX_Ribbon_Trail` 保持 `_SwapUVAxis = 0` |
| `IceSpikeCrystal` (`VFX_IceSpikeCrystal.asset`) | 不规则多面体硬边冰刺（`6` 棱 `3` 阶, `h=1.60`） | `U` 环绕棱面；`V` 底→尖 `0→1`；硬边法线 | 根部 `0.18` 淡入，尖端 `1.0` | 配 `VFX_Mesh_FresnelShield`，硬边法线自带锐利晶面高光 + 贴地交界亮边 |
| `HemisphereShield` (`VFX_HemisphereShield.asset`) | `XZ` 上方标准半球护盾罩（`r=1.0, y∈[0,1]`） | `Spherical` / `Cylindrical` 可选，`U` 环周无缝 | 底缘 `0.18` 过渡 | 配 `VFX_Mesh_FresnelShield`，开启 `_UseVertexWave = 1` + `_UseDepthIntersection = 1` |

---

## 4. 开发与自动化验收闭环（`u6_cli.py` + `VfxParamTool`）

### 4.1 标准开发与验收工作流（稳态单步 10~17s）

```text
[1] ffpane_lock 申请 unity 锁
      │
      ▼
[2] 编译 & 管线体检：u6_cli.py compile  →  u6_cli.py health
      │  (验证 0 CS/Shader 报错、URP HDR + Depth/Opaque + Bloom/ACES 就绪)
      ▼
[3] 生成标准 Mesh（首次/调形后）：-executeMethod Local.VfxCore.Editor.MeshGen.VfxMeshGeneratorCli.GenerateAllFromEnv
      │
      ▼
[4] EditMode 单元测试：u6_cli.py test --platform EditMode --nographics
      │
      ▼
[5] 多时刻 HDR+Bloom 离线截图：u6_cli.py capture --prefab <Assets/...prefab> --times "0.2,0.6,1.2" ...
      │  (自动推进 _Time、更新 Volume、审计 materialErrorCount == 0 与 magentaPixelRatio == 0)
      ▼
[6] VfxParamTool 导出确定性配方 JSON / 回写 _mod.prefab & _mod.mat / Round-Trip 零 Diff 自检
      │
      ▼
[7] 视觉审图（看层次/轮廓/辉光/演化/无方框/无接缝/无穿帮）→ 修改 JSON 或参数并回到 [5]
      │
      ▼
[8] 释放 unity 锁
```

### 4.2 常用 CLI 命令速查（仓根执行）

```powershell
# 1. 管线健康检查与编译检查
python vfx-lab-u6/Tools/u6_cli.py compile
python vfx-lab-u6/Tools/u6_cli.py health

# 2. EditMode 自动化测试（输出 Reports/test_results_editmode.xml）
python vfx-lab-u6/Tools/u6_cli.py test --platform EditMode --nographics

# 3. 多时刻 HDR + Bloom + ACES 离线渲染截图（不加 -nographics）
python vfx-lab-u6/Tools/u6_cli.py capture `
  --prefab "Assets/VFXLab/Prefabs/FX_U6_Fireball.prefab" `
  --times "0.2,0.6,1.2" `
  --cam-pos "0,1.4,-3.8" --cam-target "0,0.8,0" `
  --out-dir "Reports/captures/fx_u6_fireball"

# 4. 仅过滤最新 Unity 日志中的编译/Shader 报错
python vfx-lab-u6/Tools/u6_cli.py logs --errors-only

# 5. 批处理生成全部 8 种标准 3D VFX Mesh（通过环境变量控制）
$env:VFX_MESH_OUT_DIR = "Assets/VFXCore/GeneratedMeshes"
$env:VFX_MESH_REPORT_JSON = "vfx-lab-u6/Reports/mesh_gen_report.json"
& $env:UNITY6_EXE -batchmode -quit -projectPath vfx-lab-u6 `
  -executeMethod Local.VfxCore.Editor.MeshGen.VfxMeshGeneratorCli.GenerateAllFromEnv

# 6. VfxParamTool 导出 / 非破坏性回写(_mod) / 零 Diff 往返自检
$env:VFX_PARAM_PREFAB = "Assets/VFXLab/Prefabs/FX_U6_Fireball.prefab"
$env:VFX_PARAM_JSON   = "vfx-lab-u6/Reports/recipes/FX_U6_Fireball.vfxrecipe.json"
& $env:UNITY6_EXE -batchmode -quit -projectPath vfx-lab-u6 `
  -executeMethod Local.VfxCore.Editor.ParamTool.VfxParamToolCli.ExportFromEnv
# 回写入口：Local.VfxCore.Editor.ParamTool.VfxParamToolCli.ImportFromEnv
#   环境变量：VFX_PARAM_JSON（必填）、VFX_PARAM_SOURCE_PREFAB / VFX_PARAM_OUT_PREFAB / VFX_PARAM_OUT_MAT_DIR（可选）
# 往返校验入口：Local.VfxCore.Editor.ParamTool.VfxParamToolCli.RoundTripFromEnv
#   环境变量：VFX_PARAM_PREFAB（必填）、VFX_PARAM_WORK_DIR / VFX_PARAM_CLEANUP（可选）
```

> **关于 Unity MCP 的阶段决策**：Unity 6000.3 原生 `-batchmode` 稳态耗时仅 **10~17s** 且无退出卡死，当前阶段以 `u6_cli.py` 作为主力自动化闭环；仅当后续出现高频实时交互调参痛点时，再按 `.ffpane/briefs/result-unity6-setup.md` 二期引入 `CoplayDev/unity-mcp`（并配套单窗常驻锁规约）。

### 4.3 Unity 6 / URP 17 已知踩坑速查
1. **第三方旧 Shader 静默粉材质**：部分 Amplify Shader 导出文件在 `SubShader` 中写死 `PackageRequirements { "com.unity.render-pipelines.universal": "[14.0,15.0]" }`，在 URP 17.3 会无报错静默回退为粉材质；排查时看 `capture_manifest.json` 的 `magentaPixelRatio`，修复方式为放宽为 `"14.0"`（`>= 14.0`）。自研 `com.local.vfx-core` 均不写死该上限。
2. **Windows `Start-Process -Wait` 挂起**：`Unity.Licensing.Client` 子进程会继承句柄导致 PowerShell 永不返回；务必统一走 `vfx-lab-u6/Tools/u6_cli.py`（已用 `close_fds=True` 仅等 `Unity.exe` PID）。
3. **离线截图无动态变化**：离线批量采样纯 Shader UV 流动特效前必须推进 `_Time` / `_SinTime` / `_CosTime` 并显式刷新 `VolumeManager.instance.Update(...)`（`VfxLabCli.CapturePrefab` 已内置处理）。
