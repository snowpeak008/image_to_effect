# VFX-Forge 全类型开源 Unity 特效素材与学习参考库总目录（OPENSOURCE_VFX_CATALOG）

> **更新日期**：2026-12-07
> **本地仓库落盘目录**：`vfx-forge/OpenSourceVFXLibrary/repos/`
> **自动化质检清单**：`vfx-forge/OpenSourceVFXLibrary/library_manifest.json`（由 `audit_repos.py` 实测生成）
> **淘汰与合规记录**：`vfx-forge/OpenSourceVFXLibrary/rejected_log.md`

---

## 一、库体总览与核心指标

本素材库面向 **VFX-Forge 全类型 AI 特效生成、学习拆解与管线改装测试**，严格执行「**国内开源平台优先（Gitee / GitCode）+ 国际高星标杆补全**」策略与 `audit_repos.py` 自动化门禁质检（强制要求每仓至少含 2 类核心 VFX 资产、Pillow 实测贴图高清分辨率、自动识别管线与 SPDX 协议）。

| 指标项 | 实测结果 | 说明 |
|---|---|---|
| **最终合格入库仓数** | **16 个** | 目标区间 10~16 个，初筛 21 仓、门禁淘汰 5 仓，零空壳、零低清垃圾 |
| **6 大特效谱系覆盖率** | **6 / 6（100%，零空白）** | 每大谱系均覆盖 **4~6 个**合格开源仓库 |
| **国内平台高速克隆仓数** | **5 个**（Gitee 3 + GitCode 2） | 另有 **2 个中文原创**项目（浅墨 `X-PostProcessing-Library`、知乎《UnityShader魔法书》） |
| **Unity 6 原生工程数** | **5 个** | `NovaShader`(6000.3)、`keijiro_VfxGraphAssets`(6000.0)、`UlasTosun_Unity-VFX-Graph-Examples`(6000.0)、`nullsoftware_UnityLightning`(6000.0)、`keijiro_SdfVfxSamples`(6000.0) |
| **URP 原生支持仓数** | **10 个**（另 6 个为 Built-in 可迁移 URP） | 其中含 **5 个 VFX Graph**、**8 个 ShaderGraph** |
| **可直接商用改装入池** | **13 个** | 严格限定 MIT(9) / Unlicense(2) / CC0-1.0(1) / BSD-3-Clause(1) |
| **仅限学习拆解原理** | **3 个** | 无标准 LICENSE 文件，严禁直接商用抄录贴图/代码，仅作算法与结构参考 |
| **总磁盘占用** | **1324.39 MB（1.29 GB）** | 均采用 `--depth 1` 浅克隆并保留轻量 `.git` 溯源 commit hash |

---

## 二、「6 大特效谱系 × 已下载合格开源特效库」总览矩阵

| 特效谱系 | 覆盖仓数 | 推荐主力仓（可直接商用改装入池） | 深度参考仓（仅限学习拆解原理） | 核心可复用技术/资产方向 |
|---|---:|---|---|---|
| **1. 爆发 / 冲击**<br>*(Explosion / Impact / Shockwave)* | **5** | `NovaShader` (MIT, GitCode)<br>`Gaxil_Unity-URP-Spritesheets` (MIT)<br>`keijiro_VfxGraphAssets` (Unlicense)<br>`X-PostProcessing-Library` (MIT, Gitee) | `UlasTosun_Unity-VFX-Graph-Examples` | 6 点光照烟火序列帧、光流运动矢量(Motion Vector)插帧、URP 粒子 Uber-Shader、冲击环 Mesh、受击屏闪/径向模糊后处理 |
| **2. 刀光 / 挥砍 / 拖尾**<br>*(Slash / Melee / Trail / Ribbon)* | **4** | `NovaShader` (MIT, GitCode)<br>`VRLabs_Weapon-Slash` (MIT)<br>`llamacademy_bullet-trails` (MIT) | `529324416_UnityShaderMagicBook` | 刀光扇形弧面 Mesh(`fbx_eff_secto01`/`Circle.fbx`)、4K 刀光与 Distortion 扭曲图、FlowMap 流动与自定义流溶解、TrailRenderer 高速拖尾 |
| **3. 弹道 / 射线 / 闪电**<br>*(Projectile / Beam / Laser / Lightning)* | **4** | `NovaShader` (MIT, GitCode)<br>`nullsoftware_UnityLightning` (MIT)<br>`llamacademy_bullet-trails` (MIT) | `UlasTosun_Unity-VFX-Graph-Examples` | Unity 6 URP 3D 程序化闪电 Shader、`Lightning.vfx` 雷电节点图、雷击柱/地面电弧 Mesh(`ef_thunder01`)、追踪弹道与枪火尾迹 |
| **4. 法阵 / 护盾 / 光环 / 传送门**<br>*(Magic Circle / Shield / Aura / Portal)* | **6** | `NovaShader` (MIT, GitCode)<br>`daniel-ilett_shaders-stylised-shield` (MIT)<br>`UnityGameAcademy_Forcefield` (MIT)<br>`daniel-ilett_vfx-portal` (MIT) | `keijiro_SdfVfxSamples`<br>`529324416_UnityShaderMagicBook` | 深度相交高亮、菲涅尔护盾、六边形/程序化网格 SubGraph、射线受击波纹、VFX Graph 漩涡传送门、SDF 力场吸附、光环/治疗/护盾全套 Prefab |
| **5. 持续流体 / 水体 / 火焰 / 环境**<br>*(Fluid / Water / Caustics / Fire / Smoke)* | **6** | `Gaxil_Unity-URP-Spritesheets` (MIT)<br>`unity-stylized-water` (BSD-3-Clause, GitCode)<br>`ToonWaterShader` (Unlicense, Gitee)<br>`ShaderGraphExamples` (CC0-1.0, Gitee) | `UlasTosun_Unity-VFX-Graph-Examples`<br>`529324416_UnityShaderMagicBook` | 循环火焰/烟雾 6 通道序列帧、黑体温度重着色、FlowMap 岩浆流动、2K 水体泡沫/波浪/焦散纹理、深度岸线水体、RayMarching 体积云与湖面 |
| **6. 状态 / 溶解 / 扭曲 / 后处理**<br>*(Status / Dissolve / Distortion / PostFX)* | **6** | `NovaShader` (MIT, GitCode)<br>`X-PostProcessing-Library` (MIT, Gitee)<br>`ShaderGraphExamples` (CC0-1.0, Gitee)<br>`keijiro_VfxGraphAssets` (Unlicense) | `keijiro_SdfVfxSamples`<br>`529324416_UnityShaderMagicBook` | 粒子屏幕热扭曲 Pass(`ParticlesDistortion`)、Alpha 过渡溶解、70+ 故障 Glitch/色散/霓虹描边/径向模糊后处理、SDF 形态附着与状态粒子 |

---

## 三、协议合规分级总表（商用红线隔离）

> **使用铁律**：将资产抽离或改装进 `vfx-forge` 商业资产池时，**仅允许从 A 档（13 仓）直接抽离改装并保留原许可证归属**；B 档（3 仓）**仅用于学习 Shader 算法、VFX 节点结构与参数思路，严禁直接拷贝原文件入商业池**。

### A 档：可直接商用改装入池（13 仓）

| # | 本地目录名 | 来源平台 | 协议 (SPDX) | 管线 / Unity | 体积 | 资产速览 |
|---:|---|---|---|---|---:|---|
| 1 | `NovaShader` | **GitCode (国内镜像)** | **MIT** | URP (Unity 6000.3) | 236.2 MB | 21 Shader/HLSL · 20 Prefab · 24 Mesh · 101 HD 贴图 |
| 2 | `X-PostProcessing-Library` | **Gitee (国内镜像)** | **MIT** | Built-in(可迁移URP) | 224.9 MB | 205 Shader/HLSL · 70+ 后处理目录 · 43 HD 贴图 |
| 3 | `ShaderGraphExamples` | **Gitee (国内镜像)** | **CC0-1.0** | URP + ShaderGraph | 55.6 MB | 17 ShaderGraph/SubGraph · 23 HD 贴图 · 5 Mesh |
| 4 | `ToonWaterShader` | **Gitee (国内镜像)** | **Unlicense** | Built-in(可迁移URP) | 3.6 MB | 4 Shader · 4 HD 贴图 · 4 Mesh |
| 5 | `unity-stylized-water` | **GitCode (国内镜像)** | **BSD-3-Clause** | Built-in(可迁移URP) | 66.5 MB | 3 Shader/CGINC · 10 HD 贴图(含2K) · 5 Mesh |
| 6 | `Gaxil_Unity-URP-Spritesheets` | GitHub | **MIT** | URP + ShaderGraph | 258.1 MB | 16 ShaderGraph/SubGraph · 50 HD 序列帧贴图 · 3 Mesh |
| 7 | `keijiro_VfxGraphAssets` | GitHub | **Unlicense** | URP + VFX/SG (Unity 6000.0) | 6.7 MB | 13 VFX · 10 ShaderGraph · 10 Mesh |
| 8 | `VRLabs_Weapon-Slash` | GitHub | **MIT** | Built-in(可迁移URP) | 48.9 MB | 2 Prefab · 4 HD 贴图(含4K刀光) · 1 FBX + 2 Asset Mesh |
| 9 | `llamacademy_bullet-trails` | GitHub | **MIT** | Built-in(可迁移URP) | 152.5 MB | 19 Prefab · 27 HD 贴图 · 29 Mesh |
| 10 | `nullsoftware_UnityLightning` | GitHub | **MIT** | URP (Unity 6000.0) | 69.3 MB | 1 URP 3D 闪电 Shader · 雷电/火花材质 · 云层 Mesh |
| 11 | `daniel-ilett_shaders-stylised-shield` | GitHub | **MIT** | URP + VFX/SG | 8.7 MB | 1 VFX · 2 ShaderGraph · 2 Prefab · 1 Mesh |
| 12 | `UnityGameAcademy_Forcefield` | GitHub | **MIT** | URP + ShaderGraph | 50.7 MB | 2 ShaderGraph + 16 SubGraph · 15 Prefab · 63 HD 贴图 |
| 13 | `daniel-ilett_vfx-portal` | GitHub | **MIT** | URP + VFX/SG | 46.3 MB | 1 VFX · 1 ShaderGraph · 7 Prefab · 50 HD 贴图 |

### B 档：仅限学习拆解原理（3 仓，无标准 LICENSE 文件）

| # | 本地目录名 | 来源平台 | 协议状态 | 管线 / Unity | 体积 | 资产速览 |
|---:|---|---|---|---|---:|---|
| 14 | `UlasTosun_Unity-VFX-Graph-Examples` | GitHub | Unlicensed-仅学习参考 | URP + VFX/SG (Unity 6000.0) | 61.1 MB | 11 VFX · 19 ShaderGraph/SubGraph · 4 Prefab · 32 HD 贴图 |
| 15 | `keijiro_SdfVfxSamples` | GitHub | Unlicensed-仅学习参考 | URP + VFX Graph (Unity 6000.0) | 4.7 MB | 5 VFX · 2 Mesh + SDF 资产 |
| 16 | `529324416_UnityShaderMagicBook` | GitHub (中文原创) | Unlicensed-仅学习参考 | URP + ShaderGraph | 30.7 MB | 52 Shader/HLSL · 3 ShaderGraph/SubGraph · 1 Mesh · 焦散图 |

---

## 四、16 个合格仓库深度技术拆解与可抽离改装子资产清单

> 以下所有路径均相对各仓库根目录 `vfx-forge/OpenSourceVFXLibrary/repos/<repo_dir>/`，均经本地文件系统实测核验存在。

### 1. `NovaShader`（核心王牌 · 全类型 URP 粒子生产级 Uber-Shader）
- **来源与溯源**：GitCode 国内镜像 `https://gitcode.com/gh_mirrors/no/NovaShader.git`（4.6s 极速拉取）｜上游：`CyberAgentGameEntertainment/NovaShader`｜Commit：`50f9b80`（2026-09-07）｜**MIT（可直接商用改装入池）**
- **管线与版本**：原生 **Unity 6 (`6000.3.13f1`) URP**
- **覆盖谱系**：爆发/冲击、刀光/拖尾、弹道/射线/闪电、法阵/护盾/光环、状态/溶解/后处理（全覆盖核心基础设施）
- **可学习技术点**：
  - 日本一线游戏大厂 CyberAgent 生产级 URP 粒子着色器架构：通过 `CustomCoord` / `TEXCOORD` 复用机制将 FlowMap、溶解、边缘发光、色相映射、视差、软粒子深度淡出集成于统一 Uber Shader，并提供 `OptimizedShaderGenerator` 自动烘焙去分支变体；
  - 完整实现 URP 屏幕扭曲双 Pass（`ParticlesDistortion` + `ParticlesApplyDistortion`）与 UI 粒子着色器。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **Core Shaders**：`Assets/Nova/Runtime/Core/Shaders/ParticlesUberUnlit.shader`、`ParticlesUberLit.shader`、`ParticlesDistortion.shader`、`ParticlesApplyDistortion.shader`、`ParticlesUber.hlsl`
  - **20 套全类型战斗 Prefab 模板**：`Assets/Samples/Prefabs/` 下的 `pfb_eff_slash01.prefab`（刀光）、`pfb_eff_bullet01.prefab`（弹道）、`pfb_eff_thunder_dist.prefab`（雷电扭曲）、`pfb_eff_barrier01.prefab`（护盾）、`pfb_eff_aura01/02.prefab`（光环）、`pfb_eff_heal01/02.prefab`（治疗法阵）、`pfb_eff_fire.prefab` & `pfb_eff_fireball_alpha.prefab`（火焰/火球）、`pfb_eff_ice01/02.prefab`（冰霜）、`pfb_eff_dist_grabpath.prefab`（热扭曲）、`pfb_eff_virtex_defrom.prefab`（顶点形变）
  - **24 个专用特效 Mesh**：`Assets/Samples/Meshs/` 下的 `fbx_eff_secto01.fbx`（扇形刀光）、`fbx_eff_ring_01.fbx`（冲击环）、`ef_thunder01.fbx` & `ef_thunderfloor01.fbx`（雷击柱与地电）、`fbx_eff_mp_shield02.FBX`（护盾球面）、`fbx_eff_aurasphere01.fbx`、`fbx_eff_autoattack_circle01.fbx`、`fbx_eff_helix01.fbx`、`fbx_eff_hexagon01.fbx`、`fbx_eff_twist01.fbx`、`fbx_fire_wave01.fbx`、`fbx_eff_bullet01.fbx`
  - **高清贴图**：101 张 ≥256px 粒子贴图（噪声、遮罩、扭曲、法线与贴花）

---

### 2. `Gaxil_Unity-URP-Spritesheets`（爆发/火焰/烟雾 · 6 点光照 + 运动矢量序列帧标杆）
- **来源与溯源**：GitHub `https://github.com/Gaxil/Unity-URP-Spritesheets.git`｜Commit：`a818957`（2023-05-07）｜**MIT（可直接商用改装入池）**
- **管线与版本**：原生 **URP + ShaderGraph**（Unity 2021.3，可直接升级至 Unity 6 URP）
- **覆盖谱系**：爆发/冲击、持续流体/环境
- **可学习技术点**：
  - 商业级体积烟火序列帧渲染核心：**6-Point Lightmap（六向光照贴图）**让 2D Billboard 烟雾/爆炸拥有真实的 3D 体积受光与自阴影；
  - **Motion Vector（光流运动矢量）插帧**解决低帧率序列帧卡顿，大幅减少显存同时保持丝滑慢动作；
  - 黑体温度图重着色（`Shader_Recoloring_Flames.shadergraph`）与深度软粒子淡出。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **ShaderGraph & 核心 SubGraph**：`Assets/Materials/Common Shaders/` 下的 `SG_6_points_lighting.shadersubgraph`、`SG_Sample_Flipbook_with_Motion_Vector.shadersubgraph`、`SG_DepthFade.shadersubgraph`、`SG_Orientation_Look_at_camera_tilt_locked.shadersubgraph`、`Shader_Lit_Smoke_and_Flames.shadergraph`、`Shader_Emissive_Flames.shadergraph`、`Shader_Recoloring_Flames.shadergraph`
  - **5 套完整多通道高清序列帧（50/50 全部 ≥256px）**：
    - `Assets/Spritesheets/Explosion/`（alpha / depth / emissive_and_scattering / motion_vector / six_point_1_tlr / six_point_2_bbf）
    - `Assets/Spritesheets/Looping fire/`、`Looping fire and smoke/`、`Looping smoke/`、`SmokePuff/`

---

### 3. `X-PostProcessing-Library`（国产顶流 · 70+ 屏幕后处理与受击冲击特效库）
- **来源与溯源**：Gitee 国内镜像 `https://gitee.com/mirrors_QianMo/X-PostProcessing-Library.git`（15.3s 拉取）｜上游：`QianMo/X-PostProcessing-Library`（浅墨）｜Commit：`534a226`（2020-07-26）｜**MIT（可直接商用改装入池）**
- **管线与版本**：Built-in PPv2（**易迁移至 Unity 6 URP FullScreenPass / RenderGraph**）
- **覆盖谱系**：状态/溶解/后处理、爆发/冲击（技能爆发径向模糊、受击 Glitch/屏震/色散）
- **可学习技术点**：
  - 70+ 种即插即用全屏特效的 HLSL 数学实现：径向速度模糊（`RadialBlur` / `DirectionalBlur`）、受击数字故障与 RGB 色散（`GlitchRGBSplit V1~V5`、`GlitchImageBlock V1~V4`、`GlitchScreenShake`、`GlitchWaveJitter`）、赛博霓虹边缘检测（`EdgeDetectionSobelNeon` / `ScharrNeon`）、高性能 `DualKawaseBlur` 与六边形像素化。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **核心后处理 HLSL/Shader 算法库**：`Assets/X-PostProcessing/Effects/` 下 70+ 独立效果文件夹（优先抽取 `RadialBlurV2`、`GlitchRGBSplitV5`、`GlitchWaveJitter`、`GlitchScreenShake`、`EdgeDetectionSobelNeonV2`、`DualKawaseBlur`、`AuroraVignette` 迁移为 URP RenderGraph FullScreen Shader）

---

### 4. `keijiro_VfxGraphAssets`（Unity 6 原生 · VFX Graph 高级子图与几何粒子库）
- **来源与溯源**：GitHub `https://github.com/keijiro/VfxGraphAssets.git`｜Commit：`5013c19`（2025-12-04）｜**Unlicense（公有领域，可直接商用改装入池）**
- **管线与版本**：原生 **Unity 6 (`6000.0.62f1`) URP + VFX Graph + ShaderGraph**
- **覆盖谱系**：爆发/冲击、状态/溶解/后处理
- **可学习技术点**：
  - Unity 6 VFX Graph 最佳实践：`DFNoise`（散度自由 Curl 噪声力场，用于无穿插自然烟火/能量流动）、无贴图纯程序化粒子（`Textureless.vfx`）、景深丝带/粒子着色（`DoF Particle/Strip.shadergraph`）、粒子分布与缓动子图。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **13 个 Unity 6 `.vfx` 资产**：`Assets/DFNoise.vfx`、`DFNoise2D.vfx`、`Flash.vfx`、`Textureless.vfx`、`Distribution.vfx`、`Easing.vfx`、`Mesh.vfx`、`DoF.vfx`
  - **10 个 ShaderGraph**：`Packages/jp.keijiro.vfxgraphassets/Shader/` 下的 `Circle.shadergraph`、`DoF Particle.shadergraph`、`DoF Strip.shadergraph`
  - **10 个轻量 VFX 碎块/花瓣 Mesh**：`Packages/jp.keijiro.vfxgraphassets/Mesh/` 下的 `Rock1~4.obj`、`Shard1.obj`、`Petal1.obj`（非常适合改装进爆发碎屑/状态飘落粒子！）

---

### 5. `ShaderGraphExamples`（Gitee 国内镜像 · CC0 经典 ShaderGraph 全能参考）
- **来源与溯源**：Gitee 国内镜像 `https://gitee.com/mirrors_keijiro/ShaderGraphExamples.git`（9.4s 拉取）｜上游：`keijiro/ShaderGraphExamples`｜Commit：`991f79e`（2018-11-16）｜**CC0-1.0（可直接商用改装入池）**
- **管线与版本**：URP/LWRP + ShaderGraph
- **覆盖谱系**：状态/溶解/后处理、持续流体/环境（并含爆炸/火焰/溶解节点）
- **可学习技术点**：
  - 极简干净的 ShaderGraph 节点教学范例，涵盖程序化溶解（`Dissolve`）、球体顶点爆炸形变（`Explosion`）、程序化火焰（`Flame`）、边缘发光（`RimLight`）、CRT 故障屏幕（`TV`）、UV 动画与风化侵蚀（`Weathering`）。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **核心 ShaderGraph**：`Assets/Examples/Dissolve/Dissolve.ShaderGraph`、`Explosion/Explosion.ShaderGraph`、`Flame/Flame.ShaderGraph`、`RimLight/RimLight.ShaderGraph`、`TV/TV.ShaderGraph`、`Noise/Noise.ShaderGraph`、`CustomNode/AnimatedUV.ShaderGraph`
  - **CC0 贴图与 Mesh**：`Assets/CC0Textures/` 与 `Assets/Examples/Globe/Sphere.fbx` 等 23 张高清贴图、5 个模型

---

### 6. `VRLabs_Weapon-Slash`（刀光 / 挥砍专精 · 4K 刀光与扭曲贴图系统）
- **来源与溯源**：GitHub `https://github.com/VRLabs/Weapon-Slash.git`｜Commit：`822f0a8`（2025-05-25）｜**MIT（可直接商用改装入池）**
- **管线与版本**：Built-in（材质与贴图/Mesh **零门槛迁移至 URP Particle/Unlit ShaderGraph**）
- **覆盖谱系**：刀光/拖尾
- **可学习技术点**：
  - 连续轻/重挥砍的物理轨迹实例化与圆弧刀光 Mesh 映射结构，配套挥砍节奏控制与空气扭曲叠层。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **专用刀光 Mesh**：`Resources/Meshes/Circle.fbx`、`Blade.asset`、`Hilt.asset`
  - **高清刀光与扭曲贴图**：`Resources/Textures/Circle.png`（**4096×4096**）、`Circle Mask.png`（521×555）、`Distortion.tif`（512×512）
  - **预制体与材质/音效参考**：`Weapon Slash.prefab`、`Resources/Materials/Heavy Slash.mat`、`Light Slash.mat` 及 `Resources/Audio/` 挥砍音效

---

### 7. `llamacademy_bullet-trails`（弹道 / 高速拖尾专精 · TrailRenderer 实战工程）
- **来源与溯源**：GitHub `https://github.com/llamacademy/bullet-trails.git`｜Commit：`12786e3`（2021-11-25）｜**MIT（可直接商用改装入池）**
- **管线与版本**：Built-in（`TrailRenderer` 与 ScriptableObject 配置可直接用于 Unity 6 URP）
- **覆盖谱系**：弹道/射线/闪电、刀光/拖尾
- **可学习技术点**：
  - 基于 ScriptableObject 数据驱动的弹道拖尾配置架构（`BulletTrailScriptableObject.cs`），实现高速子弹/追踪弹（`HomingBullet.cs`）对象池与热尾迹/烟雾尾迹动态渐变。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **核心 Prefab 与脚本**：`Assets/Bullet.prefab`、`Homing Bullet Variant.prefab`、`Assets/Scripts/Bullet.cs`、`HomingBullet.cs`、`BulletTrailScriptableObject.cs`
  - **拖尾贴图与材质**：`Assets/Hot Trail.png`（256×256）、`Assets/Smoke Trail.png`（256×256）、`Assets/Hot Trail.mat`

---

### 8. `nullsoftware_UnityLightning`（Unity 6 URP 原生 · 3D 程序化雷电光束 Shader）
- **来源与溯源**：GitHub `https://github.com/nullsoftware/UnityLightning.git`｜Commit：`e5ff749`（2025-06-01）｜**MIT（可直接商用改装入池）**
- **管线与版本**：原生 **Unity 6 (`6000.0.32f1`) URP**
- **覆盖谱系**：弹道/射线/闪电
- **可学习技术点**：
  - 不依赖多张闪电贴图，直接在 Unity 6 URP Shader 中通过 3D 噪声位移 + 体积发光衰减实时生成动态分叉电弧，并通过 C# `Lightning.cs` / `LightningIds.cs` 驱动起止点与放电频率。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **URP 闪电核心资产**：`Assets/NullSoftware/Lightning/Shaders/Lightning.shader`、`Materials/Lightning.mat`、`Scripts/Lightning.cs`、`LightningIds.cs`
  - **配套电火花材质**：`Assets/NullSoftware/Particles/Materials/electric_particles.mat`、`spark.mat`

---

### 9. `daniel-ilett_shaders-stylised-shield`（URP 风格化能量护盾 + 受击波纹 + 火花 VFX）
- **来源与溯源**：GitHub `https://github.com/daniel-ilett/shaders-stylised-shield.git`｜Commit：`1c12f30`（2023-02-06）｜**MIT（可直接商用改装入池）**
- **管线与版本**：原生 **URP + VFX Graph + ShaderGraph**（Unity 2021.3）
- **覆盖谱系**：法阵/护盾/光环
- **可学习技术点**：
  - 完整的战斗护盾闭环：场景深度相交高亮（`SceneIntersections.shadergraph`）、菲涅尔边缘光 + 双扫描线（`EnergyShield.shadergraph`）、C# 射线受击点传入 Shader 产生局部扩散波纹（`EnergyShield.cs`），并联动 VFX Graph 击中火花（`Sparks.vfx`）。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **ShaderGraph & VFX**：`Assets/Shaders/EnergyShield.shadergraph`、`Assets/Shaders/SceneIntersections.shadergraph`、`Assets/VFX/Sparks.vfx`
  - **Prefab & 脚本 & Mesh**：`Assets/Prefabs/EnergyShield.prefab`、`EnergySphere.prefab`、`Assets/Scripts/EnergyShield.cs`、`Assets/Models/EnergyShield.blend`

---

### 10. `UnityGameAcademy_Forcefield`（守望先锋风格力场护盾 + 16 个程序化图案 SubGraph）
- **来源与溯源**：GitHub `https://github.com/UnityGameAcademy/Forcefield.git`｜Commit：`c05df05`（2020-07-19）｜**MIT（可直接商用改装入池）**
- **管线与版本**：原生 **URP + ShaderGraph**
- **覆盖谱系**：法阵/护盾/光环
- **可学习技术点**：
  - 守望先锋风格六边形力场护盾节点图，最大亮点是内置 **16 个纯数学程序化图案 SubGraph**（蜂窝六边形 `Hex Lattice`、螺旋 `Spiral`、漩涡 `Whirl`、波纹 `Smooth Wave`、迷宫 `Truchet` 等），可零贴图直接拼装各类魔法阵、能量罩与科幻力场！
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **主图与 16 个程序化图案积木**：`Assets/ShaderGraphs/ForcefieldShaderGraph.ShaderGraph` 及 `Assets/ShaderGraphs/Samples/Shader Graph/7.3.1/Procedural Patterns/` 下的 `Hex Lattice.ShaderSubGraph`、`Spiral.ShaderSubGraph`、`Whirl.ShaderSubGraph`、`Grid.ShaderSubGraph`、`Smooth Wave.ShaderSubGraph`、`Truchet.ShaderSubGraph`、`ColorRampSubGraph.ShaderSubGraph`、`EdgeNoiseSubGraph.ShaderSubGraph`

---

### 11. `daniel-ilett_vfx-portal`（URP + VFX Graph 旋转能量传送门/法阵）
- **来源与溯源**：GitHub `https://github.com/daniel-ilett/vfx-portal.git`｜Commit：`30bab75`（2020-06-14）｜**MIT（可直接商用改装入池）**
- **管线与版本**：原生 **URP + VFX Graph + ShaderGraph**
- **覆盖谱系**：法阵/护盾/光环
- **可学习技术点**：
  - 使用 VFX Graph 漩涡力场（Conform to Sphere + Turbulence + Tangential Velocity）驱动高密度能量环流，适合快速改装为传送门、召唤法阵、黑洞或蓄力核心。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **VFX Graph 核心**：`Assets/VFX/Portal.vfx`
  - **门框参考资产**：`Assets/Models/low-poly-hand-painted-dungeon-arch/` 下的拱门模型与 PBR 贴图

---

### 12. `unity-stylized-water`（GitCode 国内镜像 · 2K 风格化水体/泡沫/焦散资产库）
- **来源与溯源**：GitCode 国内镜像 `https://gitcode.com/gh_mirrors/un/unity-stylized-water.git`（1.8s 极速拉取）｜上游：`danielshervheim/unity-stylized-water`｜Commit：`d209d15`（2021-03-16）｜**BSD-3-Clause（可直接商用改装入池）**
- **管线与版本**：Built-in（HLSL/CGINC 数学与 2K 纹理可无缝接入 URP 水体 ShaderGraph）
- **覆盖谱系**：持续流体/环境
- **可学习技术点**：
  - 1100+ Star 风格化水体标杆：双层滚动波浪法线、基于深度的深浅水色插值、岸边泡沫遮罩与浅水焦散投影。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **2K 高清流体贴图**：`Assets/Stylized Water/Textures/Seafoam.TGA`（2048×2048）、`SeaPattern.TGA`（2048×2048）、`LargeWaves.TGA`（1024×1024）、`SmallWaves.TGA`、`CausticsShallow.jpg`
  - **高密度水面 Mesh 与 Shader 数学库**：`Assets/Stylized Water/Meshes/UniformHighPolyPlane.fbx`、`Shaders/Stylized Water.shader`、`WaterUtilities.cginc`、`ShadowUtilities.cginc`

---

### 13. `ToonWaterShader`（Gitee 国内镜像 · Unlicense 卡通水体与深度泡沫）
- **来源与溯源**：Gitee 国内镜像 `https://gitee.com/mirrors_IronWarrior/ToonWaterShader.git`（3.9s 拉取）｜上游：`IronWarrior/ToonWaterShader`｜Commit：`8fb92c3`（2019-01-21）｜**Unlicense（公有领域，可直接商用改装入池）**
- **管线与版本**：Built-in（深度缓冲 + 相机法线边缘泡沫逻辑极易改写为 URP `_CameraDepthTexture` / `_CameraNormalsTexture`）
- **覆盖谱系**：持续流体/环境
- **可学习技术点**：
  - 业界最经典的卡通水体教学范本：结合深度差与视图法线点积精确控制岸边/障碍物接触面硬边缘泡沫，配合 Perlin 噪声与 UV 扭曲实现塞尔达风卡通波浪。
- **可直接抽离改装进 `vfx-forge` 的子资产清单**：
  - **着色器与贴图**：`Assets/Shaders/ToonWater.shader`、`HiddenNormalsTexture.shader`、`Assets/Textures/PerlinNoise.png`（512×512）、`WaterDistortion.png`（512×512）、`Shoreline.png`（2048×2048）

---

### 14. `UlasTosun_Unity-VFX-Graph-Examples`（B 档 · Unity 6 VFX Graph 17.0.3 全套火焰/爆炸/闪电/流体学习宝库）
- **来源与溯源**：GitHub `https://github.com/UlasTosun/Unity-VFX-Graph-Examples.git`｜Commit：`e51090f`（2025-10-08）｜**Unlicensed-仅学习参考（严禁直接商用拷贝资产）**
- **管线与版本**：原生 **Unity 6 (`6000.0.59f2`) URP + VFX Graph 17.0.3 + ShaderGraph**
- **覆盖谱系**：爆发/冲击、弹道/射线/闪电、持续流体/环境
- **可学习技术点**：
  - 包含 Unity 6 最新 VFX Graph 17.0.3 的核心节点组合范式：`Bonfire.vfx`（篝火）、`Flames.vfx`（火焰）、`Smoke.vfx`（烟雾）、`Lightning.vfx`（闪电）、`Sparks.vfx`（火花），以及自定义 HLSL 节点、Point Cache、FlowMap 岩浆（`FlowMapExample-Magma.shadergraph`）与 `MotionVectorsFlipbook.shadergraph`；
  - 可对照研究商业级 5×5 爆炸运动矢量贴图与 16×5 黑体火焰温度序列帧的通道排布规范。
- **可拆解学习路径（仅学习原理，不直接商用入池）**：
  - `Assets/Samples/Visual Effect Graph/17.0.3/VisualEffectGraph Additions/VFX/`（`Bonfire.vfx`、`Flames.vfx`、`Lightning.vfx`、`Smoke.vfx`、`Sparks.vfx`）
  - `Assets/Samples/Visual Effect Graph/17.0.3/VisualEffectGraph Additions/Shaders/Subgraphs/`（9 个 FlowMap / MotionVector Flipbook / SoftParticle 子图）
  - `Assets/Samples/Visual Effect Graph/17.0.3/VisualEffectGraph Additions/Textures/`（`Explosion0_01_5x5_motion.tga`、`Flame02-temperature_16x5_ldr.png` 等 32 张高清序列帧规范参考）

---

### 15. `keijiro_SdfVfxSamples`（B 档 · Unity 6 URP + VFX Graph 有向距离场 SDF 粒子力场标杆）
- **来源与溯源**：GitHub `https://github.com/keijiro/SdfVfxSamples.git`｜Commit：`2f4fac1`（2024-10-08）｜**Unlicensed-仅学习参考**
- **管线与版本**：原生 **Unity 6 (`6000.0.22f1`) URP + VFX Graph**
- **覆盖谱系**：法阵/护盾/光环、状态/溶解/后处理
- **可学习技术点**：
  - 960+ Star 的 Unity 6 SDF（Signed Distance Field）实时粒子交互标杆：利用 3D 距离场让数万粒子精确贴合角色/物体表面游走（`Circuits.vfx`、`Trails.vfx`）、堆积碰撞（`Blocks.vfx`、`Grape.vfx`、`Stickies.vfx`），是制作角色护盾附着、电路光环、体表能量态特效的顶级参考。
- **可拆解学习路径（仅学习原理）**：
  - `Assets/Vfx/Blocks.vfx`、`Circuits.vfx`、`Grape.vfx`、`Stickies.vfx`、`Trails.vfx`

---

### 16. `529324416_UnityShaderMagicBook`（B 档 · 中文原创《UnityShader魔法书》全类型着色器源码库）
- **来源与溯源**：GitHub `https://github.com/529324416/UnityShaderMagicBook.git`｜Commit：`0188b06`（2026-03-13）｜**Unlicensed-仅学习参考**
- **管线与版本**：**URP + ShaderGraph** 与 Built-in 并存（2026-03 仍在更新）
- **覆盖谱系**：状态/溶解/后处理、法阵/护盾/光环、持续流体/环境、刀光/拖尾
- **可学习技术点**：
  - 国内知名图形学知乎专栏《UnityShader魔法书》配套 52 个手写 Shader 与 3 个 ShaderGraph：覆盖 URP RayMarching 体积云（`VolumetricCloud.shader`）、湖面焦散与波浪仿真（`LakeSimulation.shader`）、2D 投射扭曲水体（`2dDistortionWater.shadergraph` + `FractalSine.shadersubgraph`）、CRT 屏幕故障（`CrtScreen.shadergraph`）、Cook-Torrance URP PBR、以及全套透明混合/剔除/流光基础源码。
- **可拆解学习路径（仅学习原理）**：
  - `Shader魔法学笔记/Shader魔法学笔记1.RayMarching体积云URP实现.下/VolumetricCloud.shader`
  - `Shader魔法学笔记/Shader魔法学笔记3.湖面渲染/LakeSimulation.shader`
  - `ShaderGraph学习笔记代码/实现2D投射水体/2dDistortionWater.shadergraph`、`老式CRT屏幕效果/CrtScreen.shadergraph`

---

## 五、国内开源平台与素材站检索实况复盘

### 1. 国内高速免登录通道实测表现（强烈推荐优先复用）
1. **GitCode (`gitcode.com/gh_mirrors/<前两字母>/<仓名>.git`)**：
   - **实测表现最佳**：`NovaShader`（236 MB）仅耗时 **4.6 秒**、`unity-stylized-water`（66 MB）仅耗时 **1.8 秒**，且已同步至最新 **Unity 6 (`6000.3.13f1`)** 提交！
   - **注意事项**：其 REST 搜索 API（`/api/v5/search/repositories`）要求 Token 鉴权（无令牌返回 400/401）；使用 `git clone` 时务必加 `GIT_TERMINAL_PROMPT=0` 与 `-c credential.helper=`，避免不存在的镜像触发交互凭据阻塞。
2. **Gitee (`gitee.com/mirrors_<作者>/<仓名>.git` 与国内原创仓)**：
   - **单仓元数据与公开克隆极快**：`ToonWaterShader`（3.9s）、`ShaderGraphExamples`（9.4s）、`X-PostProcessing-Library`（15.3s），且官方镜像组同步时间已更新至 **2026-08**。
   - **注意事项**：Gitee 匿名搜索 API（`/api/v5/search/repositories`）当前持续超时不可用，建议通过公开索引确认仓名后直接走 `gitee.com/api/v5/repos/{owner}/{repo}` 核验并克隆。

### 2. 因登录墙 / 付费墙 / 限流被严格合规跳过的站点
- **爱给网 (`aigei.com`)**：Unity 特效分区强制手机号/微信登录，且受每日免费下载额度、铜币积分及 VIP 充值限制，商业授权需逐条人工核验 → **严格合规跳过，绝不登录或绕过**。
- **国内部分游戏开发社区附件区 / 收费素材站**：涉及强制登录、积分门槛或人机校验 → **严格合规跳过**。

---

## 六、后续 `vfx-forge` 改装接入建议（给下游管线参考）

1. **优先基于 `NovaShader`（MIT，Unity 6 URP）统一粒子基础着色底座**：直接复用其 `ParticlesUberUnlit` / `ParticlesDistortion` 与 24 个通用 VFX Mesh，快速建立「刀光、弹道、护盾、光环、爆发、扭曲」6 大谱系的标准化 Prefab 骨架。
2. **爆发/烟火序列帧高画质路线**：借鉴并直接改装 `Gaxil_Unity-URP-Spritesheets`（MIT）的 `SG_6_points_lighting` + `SG_Sample_Flipbook_with_Motion_Vector` 子图，配合 `vfx-forge` 后续 AI 生成/烘焙的序列帧实现电影级体积受光与顺滑慢动作。
3. **法阵/护盾程序化零贴图路线**：复用 `UnityGameAcademy_Forcefield`（MIT）的 16 个程序化图案 SubGraph 与 `daniel-ilett_shaders-stylised-shield`（MIT）的深度相交+受击波纹机制，降低对外部贴图的依赖。
4. **严格遵守协议隔离**：仅从 A 档（13 个 MIT/Unlicense/CC0/BSD-3-Clause 仓库）抽离改装入池，并在目标资产目录保留 `THIRD_PARTY_NOTICES.md` 归属声明。
