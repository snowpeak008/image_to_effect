# OpenVFX 开放跨引擎实时特效规范 v1.0（`OPENVFX_SPEC_V1`）

> **协议版本**：`openvfx.spec/1.0`  
> **JSON Schema**：[vfx_spec.v1.schema.json](schemas/vfx_spec.v1.schema.json)  
> **配套校验与几何工具**：`tools/vfxpkg/`（`bundle_validator.py`、`mesh_sculptor.py`、`self_test.py`）  
> **定位**：打造**可定义内容、可定义流程、适配多风格、覆盖广品类、导出格式不限于单一引擎**的跨引擎实时 VFX 开放中间层标准。当前阶段以 **Unity 6（URP 17，3D）** 作为第一参考落地引擎，同时从数据结构、几何与贴图资产层面保持 100% 引擎无关，平滑前向兼容 **Unreal Engine 5（Niagara）**、**Godot 4（GPUParticles3D/2D）** 与 **2D 管线**。

---

## 1. 设计原则与核心红线

1. **引擎无关中间层（Engine-Agnostic IR）**：
   - 特效内容以声明式 JSON（`vfx_spec.v1.json`）+ 通用开放资产（`.obj` / `.glb` + `.png`）封装为自包含 `.vfxbundle/` 目录，任何引擎均可通过“导入编译器 / 导出器”实现双向互通。
2. **无序列帧现代实时架构（Zero Flipbook by Default）**：
   - 优先使用 **异形 3D Mesh + 数学无缝噪声/溶解遮罩 + 语义化 Shader Contract + 粒子生命周期曲线 + LUT/色阶演化** 实现立体、锐利、低显存占用的现代特效，不依赖低帧率静态序列帧。
3. **明暗场景双通可读性（Daylight & Dark-Studio Ready）**：
   - 彻底告别“只能在纯黑背景下靠 Additive 糊光勉强可见”的老式做法；通过 `styleProfile`（赛璐璐硬边暗衬、水墨实黑+点睛流金、极坐标锐利扫描、地表深度投影贴花）保证特效在**明亮白昼 / 中灰实战场景 / 暗室展示棚**均轮廓清晰。
4. **确定性与自动化验证（Deterministic & Verifiable）**：
   - 所有规范资产可经 `tools/vfxpkg/bundle_validator.py` 离线静态验证（Schema、资产完整性、几何法线/UV/顶点合法性、契约与风格注册表），并通过引擎编译器与 CLI 录图/录 GIF 完成端到端回归。

---

## 2. `.vfxbundle/` 标准目录结构与资产约定

一个标准、自包含、可跨引擎传输的 OpenVFX 导出包是一个以 `.vfxbundle` 结尾的目录：

```text
<effect_id>.vfxbundle/
├── vfx_spec.v1.json          # [必需] 声明式配方清单，严格符合 vfx_spec.v1.schema.json
├── meshes/                   # [按需] 通用 3D 网格资产（Wavefront .obj 或 glTF 2.0 二进制 .glb）
│   ├── vfx_cel_cloud_sphere.glb
│   ├── vfx_cel_cloud_sphere.obj
│   └── ...
├── textures/                 # [按需] 无损标准 PNG 贴图（RGB/RGBA/L，色彩空间与寻址由 spec 声明）
│   ├── noise_warped_flame.png
│   ├── dissolve_organic_fire.png
│   ├── lut_fire.png
│   └── ...
└── preview/                  # [可选] 离线实拍参考图 / 动图 / 校验报告
    ├── keyframe_peak.png
    ├── preview_daylight.gif
    └── validation_report.json
```

### 2.1 路径与命名规则
- `vfx_spec.v1.json` 中的所有 `assets.meshes[].path` 与 `assets.textures[].path` **必须为相对于 `.vfxbundle/` 根目录的正斜杠路径**，禁止绝对路径或 `..` 目录穿越。
- 所有 `id`（配方、网格、贴图、材质、图层）遵循 `^[a-zA-Z][a-zA-Z0-9_\-]{0,63}$`。

### 2.2 坐标系与单位规范
- **推荐导出标准**：`coordSpace: "rhs_y_up"`（右手坐标系，`+Y` 向上，`+Z` 朝向观察者 / `-Z` 为前向，单位 `1.0 = 1 米`，与 glTF 2.0 标准完全一致）。
- 各引擎导入/导出时按统一换算表自动处理手性与绕序：

| 坐标系标识 | 代表标准/引擎 | 轴向定义 | 与 `rhs_y_up` 互转规则 |
| :--- | :--- | :--- | :--- |
| `rhs_y_up` | **OpenVFX 标准 / glTF 2.0 / Godot 4 / OBJ 推荐** | 右手，`+Y` 上，`+X` 右，`-Z` 前 | 恒等（基准） |
| `lhs_y_up` | **Unity 6** | 左手，`+Y` 上，`+X` 右，`+Z` 前 | `X -> -X`（或 `Z -> -Z`），法线同轴取反，三角形索引 `(i0, i1, i2) -> (i0, i2, i1)` 翻转绕序 |
| `rhs_z_up` | **Unreal Engine 5**（导入器侧 LHS Z-Up 换算） | `Z` 向上，`1.0 = 1 cm`（需 `×100` 缩放） | `(x, y, z)_rhs_y_up -> (x*100, -z*100, y*100)`，法线同向旋转 |

### 2.3 几何资产质量底线（`.obj` / `.glb`）
- 零 `NaN` / `Inf` 顶点坐标、法线与 UV；
- 所有三角形索引合法且不越界，无退化零面积面（或允许极小公差外剔除）；
- 所有法线已单位归一化（`||n|| ∈ [0.99, 1.01]`）；
- 必须具备展开 UV（`TEXCOORD_0` / `vt`），无缝环绕网格 U 向需在接缝处显式拆点保 `U=0` 与 `U=1`；
- 推荐附带顶点色 `COLOR_0`（`.glb` 以 `VEC4` `FLOAT` 写入，`.obj` 规范注释或标准 6 元组支持可选读取），其中 **`A` 通道承载边缘/首尾软渐隐权重**，防止生硬裁切。

### 2.4 贴图导入语义约定
| `role` 枚举 | 推荐 `colorSpace` | 推荐 `wrap` | `mipmaps` | 核心用途与避坑说明 |
| :--- | :---: | :---: | :---: | :--- |
| `main` / `sprite` | `sRGB` | `clamp`（单图）或 `repeat`（流纹） | `true` | 彩色主纹理或 2D Sprite；单张粒子图四边 Alpha 须严格归零且做 RGB 外扩防黑边 |
| `noise` / `flow` | `linear` | `repeat` | `true` | 无缝流动灰度噪声，严禁开 sRGB |
| `dissolve` | `linear` | `repeat` | `true` | 线性直方图均衡溶解图；**严禁开 sRGB**，否则破坏匀速消散节奏 |
| `distort` | `linear` | `repeat` | `false`/`true` | 零均值 RG 偏移场（`0.5` 为零偏移）；默认非 NormalMap 压缩以防平台通道重排 |
| `mask` | `linear` | `clamp` | `true` | 径向/刃形遮罩，边缘严格归零 |
| `lut` | `sRGB` | `clamp` | **`false`** | `256×4` 元素色彩表；**禁用 Mipmap 与压缩**防行间串色与色阶断层 |
| `normal` | `linear` | `repeat` | `true` | 切线空间法线，用于次时代 PBR 折射/立体受光 |
| `decal` | `sRGB` / `linear` | `clamp` | `true` | 地表焦痕/冰裂/水墨印记贴花 |

---

## 3. `vfx_spec.v1.json` 顶层 Schema 规范

完整机器校验规则见 [docs/schemas/vfx_spec.v1.schema.json](schemas/vfx_spec.v1.schema.json)。以下为与 Unity 6 C# 编译器（`OpenVfxSpecModel.cs`）逐字段严格对齐的规范示例：

```json
{
  "schemaVersion": "openvfx.spec/1.0",
  "id": "fx_cel_explosion",
  "displayName": "Cel Cartoon Explosion",
  "dimension": "3D",
  "category": "burst",
  "styleProfile": "anime_cel",
  "supportedStyles": ["anime_cel", "ink_wash", "cyber_glitch", "stylized_pbr"],
  "timing": { "duration": 2.2, "loop": false, "warmup": 0.0, "peakTime": 0.25 },
  "assets": {
    "meshes": [
      { "id": "cloud_cluster", "path": "meshes/cloud_cluster.obj", "format": "obj", "coordSpace": "rhs_y_up" }
    ],
    "textures": [
      { "id": "noise_warped_flame", "path": "textures/noise_warped_flame.png", "role": "noise", "colorSpace": "linear", "wrap": "repeat" },
      { "id": "dissolve_organic_fire", "path": "textures/dissolve_organic_fire.png", "role": "dissolve", "colorSpace": "linear", "wrap": "repeat" },
      { "id": "lut_fire", "path": "textures/lut_fire.png", "role": "lut", "colorSpace": "sRGB", "wrap": "clamp" }
    ]
  },
  "materials": [
    {
      "id": "mat_cel_fire",
      "shaderContract": "cel_mesh_explosion",
      "blendMode": "alpha",
      "cullMode": "back",
      "colorTint": [1.0, 0.85, 0.25, 1.0],
      "emissionIntensity": 2.4,
      "textures": {
        "main": "noise_warped_flame",
        "dissolve": "dissolve_organic_fire",
        "lut": "lut_fire"
      },
      "params": {
        "celBands": 3,
        "cutoff": 0.45,
        "outlineWidth": 0.06,
        "vertexDispAmp": 0.14
      }
    }
  ],
  "layers": [
    {
      "id": "core_fireballs",
      "role": "mesh_emitter",
      "meshId": "cloud_cluster",
      "materialId": "mat_cel_fire",
      "transform": { "position": [0, 0.4, 0], "rotationEuler": [0, 0, 0], "scale": [1, 1, 1] },
      "timing": { "delay": 0.0, "lifetime": [0.45, 0.75] },
      "emission": { "burstCount": 14, "rateOverTime": 0 },
      "motion": { "speed": [1.5, 4.2], "gravity": -0.3, "angularVelocity": [-90, 90] },
      "curves": {
        "scaleOverLifetime": [[0.0, 0.2], [0.18, 1.15], [1.0, 0.6]],
        "dissolveOverLifetime": [[0.0, 0.0], [0.55, 0.25], [1.0, 1.0]]
      }
    }
  ],
  "engineHints": {
    "unity": { "renderPipeline": "URP17", "shaderMapOverride": {} },
    "unreal": { "niagaraTemplate": "NS_OpenVFX_MeshBurst", "materialDomain": "Surface" },
    "godot": { "nodeType": "GPUParticles3D", "shaderType": "spatial" }
  }
}
```

### 3.1 顶层字段速查
| 字段 | 类型 | 必填 | 语义说明 |
| :--- | :---: | :---: | :--- |
| `schemaVersion` | `string` | 是 | 固定常量 `"openvfx.spec/1.0"` |
| `id` | `identifier` | 是 | 全局唯一特效 ID（如 `fx_cel_explosion`） |
| `displayName` | `string` | 是 | 人类可读展示名 |
| `dimension` | `"3D" \| "2D"` | 是 | 维度声明；`"2D"` 时各层启用 `canvas2d` 字段 |
| `category` | `enum` | 是 | 品类：`burst`, `slash`, `projectile`, `beam`, `shield`, `aura`, `impact`, `decal`, `ambient`, `ui`, `custom` |
| `styleProfile` | `enum` | 是 | 当前激活视觉风格 Profile |
| `supportedStyles` | `enum[]` | 是 | 本配方支持的风格列表（必须包含当前 `styleProfile`） |
| `timing` | `object` | 是 | `duration`（总时长秒）、`loop`、`warmup`、`peakTime`（高潮实拍帧建议时刻） |
| `assets` | `object` | 是 | 声明式资产表：`meshes[]` 与 `textures[]` |
| `materials` | `object[]` | 是 | 引擎无关语义材质定义，引用 `assets.textures[].id` |
| `layers` | `object[]` | 是 | 分层发射器/网格/贴花/光源/GPU 群落/2D 精灵定义，引用 `meshId` 与 `materialId` |
| `engineHints` | `object` | 否 | 各引擎专属覆盖与迁移模板提示（`unity` / `unreal` / `godot`） |
| `pipeline` | `object` | 否 | 可定义流程元数据（资产生成来源、CLI 实拍机位与时刻、视觉 QA 门禁） |
| `metadata` | `object` | 否 | 作者、许可（如 `CC0-1.0`）、标签与备注 |

### 3.2 曲线与粒子流约定
- `curves` 中所有曲线均为标准化关键帧数组 `[[t, v], ...]`，时间 `t ∈ [0.0, 1.0]` 单调递增。
- **`Custom1.xyzw` 跨引擎语义通道**（对应 Unity `TEXCOORD1`、UE5 Niagara `DynamicMaterialParameters`、Godot 4 `INSTANCE_CUSTOM`）：
  - `custom1X`（或简写 `dissolveOverLifetime`）：溶解进度叠加（`heat_haze` 中为全局淡入淡出权重）；
  - `custom1Y`：畸变 / 流纹强度乘数（默认回退 `1.0`）；
  - `custom1Z`：HDR 自发光增量（默认回退 `0.0`）；
  - `custom1W`：主纹理 / 拖尾轴向滚动偏移（默认回退 `0.0`）。

---

## 4. 多风格 Profile 契约与 9 种引擎无关 `shaderContract`

### 4.1 四大标准风格 Profile（`styleProfile`）
同一套 `vfx_spec.v1.json` 配方可通过编译期切换 `styleProfile`（或注入 `materials[].styleOverrides[profile]`）在不重写发射层的前提下切换美术语言：

| `styleProfile` | 视觉美学特征 | 混合与边缘策略 | 推荐默认参数覆盖 | 适用光照环境 |
| :--- | :--- | :--- | :--- | :--- |
| **`anime_cel`** | 现代二游/动漫赛璐璐：3 阶离散色块、硬边破洞溶解、深色外描边/暗衬、蓬松凸包 3D 烟火球 | 首选 `alpha` / `alpha_clip`，严禁仅靠暗底 Additive | `celBands: 3`, `bandSharpness: 0.92`, `dissolveSoftness: 0.025`, `outlineWidth: 0.06`, `emissionIntensity: 1.8~2.8` | 明亮白昼 / 中灰 / 暗室全通 |
| **`ink_wash`** | 国风水墨/书法飞白：极深焦墨实黑主体 + 枯笔拉丝撕裂 + 朱砂红/鎏金 HDR 锐利点睛 | 主墨 `alpha`（暗衬黑 `#080A0E`），暗底配微亮银/金 Rim 保证轮廓 | `inkSharpness: 0.88`, `edgeCutoff: 0.35`, `inkRimGlow: 0.35`, `accentEmission: 3.2` | 明亮白昼极炸 / 暗室靠 Rim 清晰 |
| **`cyber_glitch`** | 赛博朋克/科幻全息：极坐标放射波、水平扫描线、3-tap RGB 色散、瞬态 Glitch 错位 | `alpha` 或 `additive`（配合暗色内衬层） | `polarRadialScale: 1.8`, `scanlineFreq: 48.0`, `chromaticOffset: 0.012`, `glitchStrength: 0.35`, `emissionIntensity: 3.0~4.5` | 中灰 / 暗室 / 霓虹夜景最佳 |
| **`stylized_pbr`** | 次时代风格化半写实：高频有机流动、焦灼亮边溶解、深度交界高亮、可控 HDR + ACES Bloom | 底座 `alpha` 承重 + 核心 `additive` 提亮 + `heat_haze` 折射 | `dissolveSoftness: 0.12`, `fresnelPower: 3.0`, `softParticleFade: 0.6`, `emissionIntensity: 2.2~3.8` | 写实/半写实昼夜通用 |

### 4.2 注册表：9 种引擎无关 `shaderContract`
规范注册 **8 种通用材质 Shader 契约（4 种经典核心 + 4 种现代风格化扩展）+ 1 种 GPU 粒子群落计算契约**，任何引擎编译器均以 `shaderContract` 作为唯一绑定键：

| # | `shaderContract` | 类别 | 核心视觉能力 | 标准语义参数（`params`） | 必备/常用贴图槽（`textures`） |
| :-: | :--- | :---: | :--- | :--- | :--- |
| 1 | **`flow_dissolve`** | 核心通用 | 双轴滚动主纹 + RG 噪声 UV 畸变 + 焦灼亮边溶解 + 256×4 LUT + 软粒子 | `mainScroll`, `distortStrength`, `dissolveAmount`, `dissolveSoftness`, `edgeWidth`, `lutRow`, `softFade` | `main`, `distort`, `dissolve`, `lut` |
| 2 | **`fresnel_shield`** | 核心 3D 网格 | 双面自动翻转 Fresnel + 双层交错流纹 + 沿法线顶点脉动 + 深度贴地交界高亮 | `fresnelPower`, `fresnelInvert`, `flowIntensity`, `vertexWaveAmp`, `depthIntersectWidth`, `dissolveAmount` | `flow`, `dissolve`, `lut` |
| 3 | **`ribbon_trail`** | 核心刀光/拖尾 | U/V 轴向一键切换 + 二次噪声扰动 + 头尾/侧边羽化 + 沿尾梯度溶解 + LUT | `swapUVAxis`, `flipTrailDir`, `headFade`, `tailFade`, `edgeFade`, `tailDissolveBias` | `main`, `distort`, `dissolve`, `lut` |
| 4 | **`heat_haze`** | 核心折射 | 双层滚动偏移采样屏幕不透明缓冲 + 边缘保护 + 深度防前景穿帮 + 3-tap 色散 | `distortStrength`, `chromaticOffset`, `radialMaskPower`, `depthGuard` | `distort`, `mask` |
| 5 | **`cel_mesh_explosion`** | 现代风格化 | 顶点噪声膨胀置换 + 3 阶赛璐璐硬切色块 + 锐利破洞溶解 + 视角暗衬外描边 | `celBands`, `bandSharpness`, `cutoff`, `dissolveSoftness`, `outlineWidth`, `vertexDispAmp`, `highlightColor`, `midColor`, `shadowColor`, `rimOutlineColor` | `main`, `dissolve`, `lut` |
| 6 | **`ink_slash`** | 现代风格化 | 焦墨实黑主体 + 枯笔飞白单轴拉丝撕裂 + 朱砂/鎏金 HDR 点睛 + 暗室银边自救 | `inkSharpness`, `cutoffThreshold`, `headFade`, `tailFade`, `edgeCutoff`, `inkRimGlow`, `accentColor` | `main`, `noise`, `dissolve` |
| 7 | **`cyber_polar`** | 现代风格化 | 内置直角→极坐标 UV 变换 + 科技扫描线 + 3-tap RGB 色散 + 故障脉冲错位 | `usePolarUV`, `polarRadialScale`, `polarAngularScale`, `polarScroll`, `scanlineFreq`, `scanlineIntensity`, `chromaticOffset`, `glitchStrength` | `main`, `noise`, `lut` |
| 8 | **`ground_decal`** | 现代地表交互 | 无 DBuffer 依赖的深度重建投影盒（自动贴合起伏地形/斜坡，零 Z-Fighting）+ 焦痕底色 + HDR 炽热裂纹 + 径向淡出 | `craterTint`, `emissiveColor`, `crackThreshold`, `fadeAmount`, `coolingSpeed` | `decal`, `crack`, `dissolve` |
| 9 | **`gpu_vfx_swarm`** | GPU 万级群落 | 面向 1 万~50 万级 GPU 粒子/Curl 湍流场/SDF 吸引子/网格表面采样的计算渲染契约 | `capacity`, `spawnRate`, `curlFrequency`, `curlAmplitude`, `attractorStrength`, `trailRatio`, `particleSize` | `mask`, `lut`, `noise` |

> **与 Unity 6 桥接器对齐说明**：`packages/com.local.vfx-core/Editor/OpenVfx/OpenVfxShaderRegistry` 精确实现了契约 #1~#8 到 `VFXCore/*` URP 17 Shader 的双向映射；契约 #9 `gpu_vfx_swarm` 在 Unity 6 中映射至 `VisualEffect`（VFX Graph）资产管线。

---

## 5. 三引擎映射对照表（Unity 6 ↔ Unreal Engine 5 ↔ Godot 4）

### 5.1 系统与图层角色（`layers[].role`）映射

| OpenVFX `layer.role` | Unity 6（URP 17） | Unreal Engine 5（Niagara） | Godot 4（Forward+ / Mobile） |
| :--- | :--- | :--- | :--- |
| `mesh_emitter` | `ParticleSystem` + `ParticleSystemRenderer (RenderMode = Mesh, enableGPUInstancing = false)` | `NiagaraEmitter` + `Mesh Renderer` | `GPUParticles3D`（`draw_pass_1 = Mesh`） |
| `billboard_emitter` | `ParticleSystem` + `Billboard / StretchedBillboard` | `NiagaraEmitter` + `Sprite Renderer` | `GPUParticles3D`（`QuadMesh` + `billboard_mode`） |
| `ribbon_trail` | `ParticleSystem (Trails)` 或 `TrailRenderer` 或 `ArcSlash / SweptRibbon` Mesh | `NiagaraEmitter` + `Ribbon Renderer` | `RibbonTrailMesh` / `MeshInstance3D` |
| `static_mesh` | `MeshFilter` + `MeshRenderer` + 时间驱动组件 | `StaticMeshComponent` + Material Time | `MeshInstance3D` + `ShaderMaterial` |
| `decal_projector` | `MeshRenderer`（单位立方体 + `VFXCore/URP Decal Ground Impact` 深度体积投影，免 DBuffer 依赖）或 `DecalProjector` | `DecalComponent`（Deferred Decal / DBuffer Decal） | `Decal` 节点（或 `MeshInstance3D` 深度投影盒） |
| `point_light` | `Light (Type = Point)` + 强度曲线驱动 | `PointLightComponent` / Niagara `Light Renderer` | `OmniLight3D` + `AnimationPlayer` |
| `gpu_swarm` | `VisualEffect`（Unity VFX Graph，URP 17 Compute） | `NiagaraEmitter (SimTarget = GPUComputeSim)` | `GPUParticles3D`（`ParticleProcessMaterial` / 自定义 `particles` Shader） |
| `distortion_shell` | `ParticleSystem / MeshRenderer` + `VFXCore/Distortion Heat Haze`（Queue `Transparent+50`） | Translucent Material + `Refraction` / `SceneColor` | `ShaderMaterial` + `hint_screen_texture` |
| `sprite_2d` | `SpriteRenderer` / `CanvasRenderer`（见第 6 节） | `PaperSpriteComponent` / Niagara 2D | `Sprite2D` / `GPUParticles2D` |

### 5.2 Shader Contract 三引擎目标映射

| `shaderContract` | Unity 6（URP 17）目标 | Unreal Engine 5 目标 | Godot 4 目标 |
| :--- | :--- | :--- | :--- |
| `flow_dissolve` | `VFXCore/Uber Flow Dissolve` | `M_OpenVFX_FlowDissolve`（Surface / Translucent / Unlit） | `spatial` (`unshaded`, `blend_mix`/`blend_add`) |
| `fresnel_shield` | `VFXCore/Mesh Fresnel Shield` | `M_OpenVFX_FresnelShield`（+ `DepthFade` + WorldPositionOffset） | `spatial`（`DEPTH_TEXTURE` 交界 + `VERTEX` 脉动） |
| `ribbon_trail` | `VFXCore/Ribbon Trail` | `M_OpenVFX_RibbonTrail`（Ribbon UV + `ParticleColor`） | `spatial`（`cull_disabled`, UV 轴向翻转） |
| `heat_haze` | `VFXCore/Distortion Heat Haze`（`_CameraOpaqueTexture`） | `M_OpenVFX_HeatHaze`（`SceneTexture:PostProcessInput0`） | `spatial`（`sampler2D screen_tex : hint_screen_texture`） |
| `cel_mesh_explosion` | `VFXCore/Stylized Cel Explosion` | `M_OpenVFX_CelExplosion`（WPO 鼓泡 + 3-Band Step + Masked/Translucent） | `spatial`（`vertex()` 噪声置换 + `step()` 三阶色块） |
| `ink_slash` | `VFXCore/Stylized Ink Slash` | `M_OpenVFX_InkSlash`（焦墨 Alpha + HDR Accent + 飞白噪声） | `spatial`（`blend_mix` + 飞白 `smoothstep`） |
| `cyber_polar` | `VFXCore/Stylized Cyber Polar` | `M_OpenVFX_CyberPolar`（`VectorToRadialValue` + 扫描线 + 3-tap 色散） | `spatial`（`atan()/length()` 极坐标 + RGB 偏移） |
| `ground_decal` | `VFXCore/URP Decal Ground Impact`（深度体积投影盒） | `M_OpenVFX_GroundDecal`（MaterialDomain = `Deferred Decal`） | `Decal` 或 `spatial` 深度重建盒体 |
| `gpu_vfx_swarm` | `VFXG_OpenVFX_Swarm.vfx`（Unity VFX Graph） | `NS_OpenVFX_GPUSwarm`（Niagara GPU Sim + Curl Noise Force） | `GPUParticles3D` + 自定义 `shader_type particles` |

### 5.3 粒子自定义数据流三引擎映射
| OpenVFX 曲线 | Unity 6（Shuriken / VFX Graph） | Unreal Engine 5（Niagara） | Godot 4（`GPUParticles3D`） |
| :--- | :--- | :--- | :--- |
| `custom1X` / `dissolveOverLifetime` | `TEXCOORD1.x`（`Custom1.x`） | `DynamicParameter.R` | `INSTANCE_CUSTOM.x` |
| `custom1Y` | `TEXCOORD1.y`（`Custom1.y`） | `DynamicParameter.G` | `INSTANCE_CUSTOM.y` |
| `custom1Z` | `TEXCOORD1.z`（`Custom1.z`） | `DynamicParameter.B` | `INSTANCE_CUSTOM.z` |
| `custom1W` | `TEXCOORD1.w`（`Custom1.w`） | `DynamicParameter.A` | `INSTANCE_CUSTOM.w` |

---

## 6. 2D 管线前向预留（`dimension: "2D"`）

尽管 v1.0 第一落地阶段聚焦 3D 实时特效，但 Schema 已原生支持 `dimension: "2D"` 与 `layers[].canvas2d`，确保后期扩展 2D 动作游戏 / UI 特效时**零破坏性协议升级**：

### 6.1 2D 专属字段规范（`layers[].canvas2d`）
```json
{
  "id": "ui_ink_slash_2d",
  "role": "sprite_2d",
  "materialId": "mat_ink_2d",
  "transform": { "position": [0, 0, 0], "rotationEuler": [0, 0, -18], "scale": [1.2, 1.2, 1] },
  "timing": { "delay": 0.0, "lifetime": 0.45 },
  "canvas2d": {
    "renderSpace": "world_2d",
    "sortingLayer": "VFX_Foreground",
    "sortingOrder": 120,
    "zPlane": 0.0,
    "pixelsPerUnit": 100.0,
    "anchor": [0.5, 0.5],
    "pivot": [0.5, 0.5],
    "spriteShaderMode": "sprite_unlit"
  }
}
```

### 6.2 2D 字段三引擎映射预留表
| `canvas2d` 字段 | Unity 6（URP 2D / UGUI） | Unreal Engine 5（Paper2D / UMG） | Godot 4（2D） |
| :--- | :--- | :--- | :--- |
| `renderSpace: "world_2d"` | `SpriteRenderer` / `ParticleSystem`（XY 平面） | `PaperSpriteComponent` / Niagara 2D | `Sprite2D` / `GPUParticles2D` |
| `renderSpace: "screen_overlay"` | `Canvas (ScreenSpaceOverlay)` + `RawImage/UIEffect` | UMG `RetainerBox` / Material Brush | `CanvasLayer` + `TextureRect` |
| `sortingLayer` / `sortingOrder` | `Renderer.sortingLayerName` / `sortingOrder` | `TranslucentSortPriority` | `z_index`（`z_as_relative = false`） |
| `zPlane` | 固定世界 `Z` 坐标 | 固定深度轴（`Y` 轴） | `CanvasLayer.layer` / `z_index` |
| `pixelsPerUnit` | `TextureImporter.spritePixelsPerUnit` | `PixelsPerUnrealUnit` | `scale` 换算基数 |
| `spriteShaderMode` | `Universal Render Pipeline/2D/Sprite-Unlit` 或 `Sprite-Lit` / `UI/Default` | `MaskedUnlitSpriteMaterial` / `UserInterface` | `shader_type canvas_item;` (`unshaded` / 默认受光) |

---

## 7. 现代异形 3D VFX 网格标准集（`tools/vfxpkg/mesh_sculptor.py`）

为突破“圆锥/圆柱/圆球”等老式廉价几何体局限，OpenVFX v1 定义并随工具链附带 **6 种现代风格化/次时代异形 3D VFX 模型**，全部由纯 Python + NumPy 确定性生成，**同步输出 `.obj` 与标准二进制 glTF 2.0 `.glb`**（`rhs_y_up` 坐标系、零 NaN、归一化法线、展开 UV、顶点色 `COLOR_0` 渐隐），默认输出目录 `_asset_inbox/vfx-meshes-glb/`：

| 模型文件名（`.obj` / `.glb`） | 几何造型特征 | UV 展开约定 | 顶点色 `A` 渐隐 | 典型搭配 `shaderContract` |
| :--- | :--- | :--- | :--- | :--- |
| `vfx_cel_cloud_sphere` | 细分 Icosphere + 多频柔和有机凸包隆起，告别塑料圆球 | 球面展开（含经度接缝显式拆点保无缝 `U∈[0,1]`） | `A` 映射局部隆起高度 `[0.65, 1.0]` 供外缘提亮/溶解权重 | `cel_mesh_explosion`, `flow_dissolve` |
| `vfx_cel_cloud_cluster` | 6~8 颗非均匀有机球体融合的复合爆发云簇（中心主核 + 环绕爆膨子团） | 按簇内子球局部球面展开，零拉伸 | 核心 `1.0` → 外围子团边缘平滑衰减 `0.55` | `cel_mesh_explosion`, `flow_dissolve` |
| `vfx_ink_swept_ribbon` | 约 `250°` 弧面不等宽挥砍刃带：中段宽厚、头尾尖锐收锋、带空间波浪扭转与飞白弧脊 | `U` 沿挥砍长度（尾 `0` → 锋尖 `1`）；`V` 横跨内缘 `0` → 外刃 `1` | 尾端/尖端/内缘 `0.0` 平滑渐隐，主刀脊 `1.0` | `ink_slash`, `ribbon_trail` |
| `vfx_spiral_vortex_shell` | 两端开口的螺旋褶皱扭曲能量壳：随高度渐缩/张口并叠加多道螺旋凸脊起伏 | `U` 环周无缝（接缝拆点 `0→1`）；`V` 底部 `0` → 顶部 `1` | 底部与顶部开口柔和归零，主体 `1.0` | `fresnel_shield`, `flow_dissolve`, `cyber_polar` |
| `vfx_shattered_rock_chunk` | 多平面随机半空间切分（非均匀 Voronoi 切面）生成的锐利硬边崩裂碎石块，含倒角感平坦晶面 | 逐面局部正交平面投影 UV，保持贴图零扭曲 | 底根部 `0.45` → 锐棱/顶面 `1.0`，法线按硬边面法线拆点 | `cel_mesh_explosion`, `fresnel_shield`, `flow_dissolve` |
| `vfx_polar_shock_disc` | 环形微拱冲击波盘：带同心波峰起伏与薄边缘收口，专为极坐标能量波与水墨地波打造 | 极坐标展开：`U` 环周无缝 `0→1`，`V` 内环 `0` → 外缘 `1` | 内缘与外缘平滑归零 `0.0`，波峰区 `1.0` | `cyber_polar`, `ink_slash`, `flow_dissolve` |

---

## 8. 可定义流程架构（Declarative End-to-End Pipeline）

OpenVFX 不仅定义特效“是什么（Content）”，更通过 `pipeline` 段落与标准 CLI 串联起**“如何稳定量产并验证（Workflow）”**的闭环：

```text
┌─────────────────────────────────────────────────────────────────────────┐
│ Stage 1: 资产生产（Engine-Agnostic Assets）                               │
│  • 数学贴图：tools/texgen/ (无缝噪声 / 线性溶解 / RG 畸变 / 256×4 LUT)      │
│  • 异形网格：tools/vfxpkg/mesh_sculptor.py (6 种 .obj + .glb 确定性生成)   │
│  • 手绘质感：本地 ComfyUI 无缝流纹 / Codex 英雄级主视觉单图                  │
└───────────────────────────────────┬─────────────────────────────────────┘
                                    ▼
┌─────────────────────────────────────────────────────────────────────────┐
│ Stage 2: 声明式配方编写与离线门禁（Spec + Static Validation）              │
│  • 组装 <effect_id>.vfxbundle/vfx_spec.v1.json                          │
│  • 运行 tools/vfxpkg/bundle_validator.py：                               │
│    Schema 合规 + 注册表核验 + PNG 头部/色彩 + OBJ/GLB 几何/法线/UV 校验    │
└───────────────────────────────────┬─────────────────────────────────────┘
                                    ▼
┌─────────────────────────────────────────────────────────────────────────┐
│ Stage 3: 引擎编译（Target Engine Compilation）                           │
│  • Unity 6：OpenVfxBundleCompiler (--styleOverride 一键换风格) → Prefab   │
│  • 未来扩展：UE5 Niagara Importer / Godot 4 Scene Compiler / 2D Compiler │
└───────────────────────────────────┬─────────────────────────────────────┘
                                    ▼
┌─────────────────────────────────────────────────────────────────────────┐
│ Stage 4: 自动化实拍与录 GIF（Automated Capture & Showcase）               │
│  • u6_cli.py capture（明昼 + 中灰 + 暗室多光照 / 多时刻关键帧）             │
│  • tools/gifgen/ 合成高帧率无撕裂审阅动图至 preview/                      │
└───────────────────────────────────┬─────────────────────────────────────┘
                                    ▼
┌─────────────────────────────────────────────────────────────────────────┐
│ Stage 5: 独立视觉 QA 与跨引擎回流导出（Visual QA & Bundle Export）         │
│  • 审计 0 粉材质 / 0 报错 / 轮廓层次 / 昼夜可读性 / 零方框无接缝           │
│  • 调优后经 OpenVfxBundleExporter 回导为标准 .vfxbundle/ 归档与跨引擎复用   │
└─────────────────────────────────────────────────────────────────────────┘
```

### 8.1 版本演进策略
- `openvfx.spec/1.0` 遵循语义化兼容原则：
  - **Patch / Minor 扩展**：仅允许新增可选字段（`additionalProperties` 严格管控的核心对象通过新 minor schema 声明），保持 v1.0 配方 100% 向前兼容；
  - **Major 变更**：破坏性结构修改必须升级至 `openvfx.spec/2.0` 并提供自动迁移脚本。
