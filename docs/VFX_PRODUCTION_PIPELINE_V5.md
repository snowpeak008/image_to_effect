# Unity 6 商业生产级 VFX 管线架构规范 v5.0（`VFX_PRODUCTION_PIPELINE_V5`）

> **版本**：`v5.0`（商业生产级 4 层工业管线蓝图）  
> **适用基线**：Blender `4.2+`（无头命令行 Mantaflow + Cycles + Cell Fracture）+ Unity `6000.3.24f1`（URP `17.3.0` + VFX Graph GPU Compute + PlayMode 帧步进录制）  
> **配套审图标尺**：[.agents/skills/vfx-production-critic/SKILL.md](../.agents/skills/vfx-production-critic/SKILL.md)（文档镜像：[VFX_PRODUCTION_CRITIC_SKILL.md](VFX_PRODUCTION_CRITIC_SKILL.md)）  
> **首个全链路打穿标杆**：`V5_Hero01_DarkFantasy_FluidCombustion`（暗黑写实黑体流体爆炎，对标《暗黑破坏神 4》《黑神话：悟空》《流放之路 2》）

---

## 0. v4 复盘与 v5 架构跃迁：跨越 4 道商业生产级门槛

### 0.1 客观定位：为什么 v4 只是 `5.8 ~ 6.3 / 10` 的 AI 半成品？

v4（6 方向视觉品鉴盘）完成了关键的方向纠偏：根除了 v3 的塑料异形模型与全屏壁纸，建立了 4 大风格的专职 Shader 契约。但按**真实商业游戏资深特效美术**的眼光冷酷复盘，v4 依然停留在 **`5.8 ~ 6.3 / 10` 的原型半成品阶段**，距离可以直接放进商业游戏项目的 **`8.0+` 生产级水准**，仍横亘着 **4 道硬门槛**：

| 商业门槛 | v4 半成品现状（`5.8 ~ 6.3`） | v5 商业生产级方案（目标 `8.0 ~ 8.8`） | 一线 3A 商业对标 |
| :--- | :--- | :--- | :--- |
| **门槛 1：真实流体与作画动态** | 静态单图/球壳做“等比放大 + 旋转 + 噪声边缘溶解”，内部纹理拓扑几乎不翻卷 | **Blender Mantaflow 3D 烟火解算** → `8×8`（64 帧）`2048×2048` 流体图集 + **2D 光流 `Motion Vector` 双帧矢量扭曲插值**，64 帧跑出 120fps 电影级内部涡旋翻滚 | 《暗黑 4》《黑神话》《战神》实时翻卷烟火体积云 |
| **门槛 2：6 向体积受光与高精度 DCC 模型** | 仅靠伪球法线/简单半球兜底光，无内部火光穿透烟团体积自阴影；单一低模碎岩反复复用 | **6-Way 体积光照图集**（`+X/+Y/+Z` & `-X/-Y/-Z`）实时响应主光 + **爆心虚拟点光源内透照亮烟团内壁** + 环境 SH；**Cell Fracture 4~6 种破损断面高精玄武岩族**（含断面法线与顶点 AO） | 3A 标准 6-Point Lightmap 体积烟雾 + 多变体物理碎裂破片 |
| **门槛 3：导演级打击感、万级 GPU 微粒与实景融合** | EditMode 离线步进无法跑真 GPU VFX Graph；仅百级 Shuriken 粒子；在空荡灰白格子棚验收，缺真实后处理脉冲 | **真 PlayMode 帧步进录制**解锁 **VFX Graph 8,000~15,000 颗 GPU 湍流碰撞微粒** + **URP Post-Process Volume 毫秒级脉冲 + 多频 Camera Impulse + 动态衰减主爆点光源** + **Combat Courtyard 迷你实战场景** | 《暗黑 4》/《流放之路 2》重击技能的战场照亮、屏震与万粒火星弹跳 |
| **门槛 4：客观反虚高评审标尺** | 仅看 4 张静帧在空棚闭门自评，把 6 分原型通胀打成 `8.7 ~ 8.9` 分 | 启用 **反虚高商业标杆审图 Skill（`vfx-production-critic`）**：强制 12 帧动态连续条硬锁、`v4 vs v5` 同框对比、商业 6 大特征硬扣分、实战场景验收与 8 年主美 3 大挑刺 | 商业项目主美盲审验收标准 |

### 0.2 对 `VFX_PIPELINE_U6.md`「禁用序列帧」条款的 v5 正式修订

早期 [VFX_PIPELINE_U6.md](VFX_PIPELINE_U6.md) 提出的“Zero Flipbook”针对的是**廉价、低帧率、单通道、无光影响应、直接硬跳帧的传统 2D Sprite Sheet**（如 Brackeys 废弃 `flipbooks/`）。自 **v5.0** 起，本条款正式修订并细化为：

1. **继续永久禁止**：无光流插值、无体积光照通道、肉眼明显卡顿跳帧的传统廉价 2D Flipbook。
2. **正式确立商业核心载体**：允许并主推由 **3D 物理流体解算（Mantaflow / Houdini）无头烘培的四件套体积流体图集（6-Way Pos + 6-Way Neg + Blackbody Emission + 2D Motion Vector）**，在 Unity Shader 中通过光流矢量双帧混合与 6 向动态实时打光驱动。它本质是**将离线 3D 体积流体压缩到实时 GPU 毫秒预算内的工业级 Volumetric Baking 管线**，而非传统 2D 序列帧。

---

## 1. v5 四层商业生产级管线全景架构

```text
┌────────────────────────────────────────────────────────────────────────────────────────┐
│ Layer 1 · Blender 无头物理仿真与多通道烘培层（tools/vfx_bake/）                         │
│  [1A] Mantaflow 3D 烟火流体解算 (192~256体素 + 2x Upres + 多尺度涡旋/浮力/冲击力场)     │
│        └─► Cycles 6-Way 正交体积烘培 + Vector Pass 光流提取 → 8×8 (64帧) 2048×2048     │
│            • atlas_6way_pos.png   (RGB=+X/+Y/+Z受光, A=精确烟雾密度Alpha)               │
│            • atlas_6way_neg.png   (RGB=-X/-Y/-Z受光, A=内部黑体温度/火核厚度Mask)       │
│            • atlas_emission.png   (RGB=物理黑体火核自发光+余烬, A=高温余温Mask)         │
│            • atlas_motion_vec.png (RG=2D光流速度场 [0..1] 0.5零位移, B=速度置信度)      │
│  [1B] Blender Cell Fracture 真实物理刚体碎裂 → 4~6 种玄武岩变体 (.fbx/.obj)             │
│        └─► 带真实破损断面法线 + 切线法线贴图 + 顶点色 (R=缝隙AO, G=断面余烬权重)        │
└───────────────────────────────────────────┬────────────────────────────────────────────┘
                                            │ 确定性输出 + atlas_manifest.json + verify_atlas.py
                                            ▼
┌────────────────────────────────────────────────────────────────────────────────────────┐
│ Layer 2 · Unity 6 商业级实时渲染与导演编排层（packages/com.local.vfx-core + vfx-lab-u6）│
│  [2A] VFX_Production_6WayMotionVector.shader (URP 17, SRP Batcher 100% 兼容)           │
│        • Motion-Vector 双帧前推后拉矢量混合 (64帧 → 120fps 无跳帧翻滚)                 │
│        • 完整 6-Way 实时光照 (主平行光 + 爆心内部虚拟点光源内透 + URP 环境 SH)          │
│        • 物理黑体发射演化 + 软粒子深度融合 + 雾效融合                                   │
│  [2B] 真 PlayMode 帧步进录制管线 (Time.captureFramerate = 20/30, GPU Compute 实跑)      │
│        • 解锁 GPU VFX Graph 8,000 ~ 15,000 颗带湍流/重力拖尾/地面弹跳碰撞微粒           │
│        • 自动输出 sequence_manifest.json + 强制 12 帧连续演进条 (dt=0.05s)              │
│  [2C] 导演级 4 拍节奏与后处理冲击 (VfxPostProcessImpulse.cs + PlayableDirector)         │
│        • 毫秒曲线驱动 URP Volume (Bloom/ChromaticAberration/Vignette/LensDistortion)    │
│        • Camera Impulse 多频震屏 + 动态衰减主爆点光源 (实时联动 Shader 内透坐标/色温)   │
│  [2D] 真实迷你实战场景 (Combat Courtyard Test Stage)                                    │
│        • PBR 风化石砖地 + 残破石柱/矮墙 (接收爆炸实时照亮与投影) + 远景微雾 + 双光切换  │
└───────────────────────────────────────────┬────────────────────────────────────────────┘
                                            │ 复用同一 OpenVDB / 6-Way / MotionVector 底座
                                            ▼
┌────────────────────────────────────────────────────────────────────────────────────────┐
│ Layer 3 · 跨风格零成本扩展层（同一物理流体底座 → 三大主流商业画风）                      │
│  • 暗黑写实 (Dark Fantasy)：完整 6-Way PBR 烟火 + 黑体辐射 + 玄武岩破片 + 万粒余烬      │
│  • 日漫赛璐璐 (Anime Cel)：6-Way 三阶硬色阶量化 + 密度梯度粗黑描边 + 抽帧节拍控制       │
│  • 国风水墨 (Ink Wash)：密度映射五色墨阶 + 湿边聚墨 + 宣纸纤维渗化 + 克制朱砂           │
└───────────────────────────────────────────┬────────────────────────────────────────────┘
                                            │ 提交 4 类硬实拍证据包
                                            ▼
┌────────────────────────────────────────────────────────────────────────────────────────┐
│ Layer 4 · 反虚高商业标杆验收门禁（.agents/skills/vfx-production-critic/SKILL.md）       │
│  • 12 帧连续动态条硬锁 (静态放大锁<=6.5) + v4 vs v5 同框对比 + 商业 6 特征硬扣分        │
│  • Combat Courtyard 实景核验 + 8 年经验特效主美强制 3 大挑刺清单 → >= 8.0 方可签放      │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

### 仓库目录落点规划（v5 新增路径）

| 模块 | 目标路径 | 职责说明 |
| :--- | :--- | :--- |
| **Blender 无头烘培工具链** | `tools/vfx_bake/` | Mantaflow 解算脚本、6-Way & Motion Vector 渲染打包、Cell Fracture 破片导出、图集校验 |
| **v5 烘培资产收件箱（本地忽略）** | `_asset_inbox/v5-baked/<effect_id>/` | 存放原始 `.vdb` 缓存、64 帧中间 EXR、打包四件套 PNG、`atlas_manifest.json`、玄武岩 `.fbx/.obj` |
| **生产级核心 Shader** | `packages/com.local.vfx-core/Shaders/Production/` | `VFX_Production_6WayMotionVector.shader`（及后续跨风格 Cel/Ink 流体变体） |
| **导演级后处理与光照驱动** | `packages/com.local.vfx-core/Runtime/Impact/` | `VfxPostProcessImpulse.cs`、`VfxExplosionLightSync.cs` |
| **PlayMode 录制与实战场景** | `vfx-lab-u6/Assets/Editor/VfxPlayModeRecorder/` & `vfx-lab-u6/Assets/VFXCore/Stages/` | PlayMode 帧步进录制器、`CombatCourtyardStage.unity`、12 帧演进条自动拼接调用 |
| **首个商业标杆 Prefab 套件** | `vfx-lab-u6/Assets/VFXCore/Batch6_V5Production/` | `V5_Hero01_DarkFantasy_FluidCombustion.prefab`、VFX Graph 资产、材质与 6-Way 图集 |

---

## 2. Layer 1 · Blender 无头物理仿真与多通道烘培层（`tools/vfx_bake/`）

> **设计目标**：以 100% 脚本化、无头命令行（`blender --background --python ...`）方式在本地 GPU/CPU 上确定性产出 3A 工业级 6-Way 流体体积图集与物理破损玄武岩模型族，无需手工点鼠标，支持配置文件一键迭代。

### 2.1 脚本与配置结构规划

```text
tools/vfx_bake/
├── config/
│   └── dark_combustion_v5.json      # 首个标杆爆炸仿真与烘培全参数表
├── sim_mantaflow_explosion.py       # 步骤 1：搭建 Mantaflow 烟火域、多尺度力场并缓存 OpenVDB
├── bake_6way_and_motion.py          # 步骤 2：Cycles 正交 6 向体积打光 + 黑体自发光 + 光流 Vector 烘培
├── pack_atlas_4pack.py              # 步骤 3：8×8 拼接、RGB Edge Padding、光流标定编码与 manifest 生成
├── fracture_basalt_rocks.py         # 步骤 4：Cell Fracture 生成 4~6 种玄武岩破片 (.fbx/.obj + 法线/AO)
├── verify_atlas.py                  # 步骤 5：自动化质检（边界清零、通道方差、光流幅度、零跳帧校验）
└── run_v5_bake_pipeline.py          # 一键总控 CLI（自动探测 Blender 路径并串联 1~5 步）
```

### 2.2 Mantaflow 3D 烟火流体解算规格

以首个标杆 `V5_Hero01_DarkFantasy_FluidCombustion` 为例，仿真域与物理参数遵循以下工业基线：

1. **体素分辨率与缓存**：
   - 域尺寸：`6.0m × 7.5m × 6.0m`（中心位于 `(0, 3.2, 0)`，留足上升蘑菇云与底部冲击扩散空间）；
   - 基础解算分辨率 `resolution_max = 192`（最终生产版可升至 `256`），开启 **Adaptive Domain**（`margin = 6`，节省 50%+ 算力）与 **Noise Upres**（`noise_scale = 2`, `noise_strength = 1.35`, `noise_pos_scale = 1.6`），在烟团边缘生成细密湍流褶皱；
   - 缓存格式强制使用 **`OPENVDB`（`Half Float 16-bit` + `ZIP` 压缩）**，保证解算与多遍渲染完全解耦、支持反复微调 Shader/打光而无需重算流体。
2. **爆炸多阶段物理力场与发射器**：
   - **主爆发发射器（Core Fuel Burst）**：球体组合发射源，仅在第 `1 ~ 8` 帧短促脉冲注入高燃料（`fuel = 3.2`）、高温（`temperature = 5.5`）与强初始向外初速度（`velocity_normal = 6.5 m/s`），第 `9` 帧后关闭燃料注入，让火球完全靠热浮力与惯性自然演化；
   - **底部冲击裙边发射器（Ground Shock Skirt）**：位于 `z = 0.15m` 贴地扁环，第 `1 ~ 6` 帧注入贴地水平扩张的浓烟与低热粉尘，形成真实爆炸冲击地面后的卷曲底环；
   - **物理力场组合**：
     - 径向冲击力场（`FORCE`，`strength = 18.0` 仅作用于第 `1 ~ 5` 帧，随即归零）；
     - 多尺度湍流场（`TURBULENCE`，`strength = 4.5`, `size = 0.85`, `flow = 1.2`）+ 域内涡度 `vorticity = 2.2`，强制打破球形对称，驱动真实的内部涡旋卷吸（Roll-in Vortex）；
     - 浮力设置：`buoyancy_density = 0.35`（冷烟轻升）、`buoyancy_heat = 2.4`（高温火核剧烈上冲形成翻滚蘑菇头）。
3. **帧数采样与时间重映射（64 帧 `8×8` 黄金曲线）**：
   - 仿真总长 `110` 帧（`30fps` 约 `3.67s`）；
   - 提取 **`64` 帧**铺满 `8×8` 图集：采用轻量**非线性时间采样曲线**（前 `24` 格每 `1` 仿真帧采 `1` 格捕捉剧烈爆燃膨胀，后 `40` 格以 `1.4~2.0` 步长加速采集缓慢翻滚与消散），确保单张 `8×8` 图集既保留起爆瞬间毫秒张力，又在第 `63` 格（索引 `0..63`）完成自然耗散（`maxAlpha < 0.08`），无尾帧硬截断。

### 2.3 `8×8`（64 帧）`2048×2048` 四件套图集通道与编码契约

每张图集分辨率 **`2048×2048`**，按 **行优先、左上角为第 `0` 格、右下角为第 `63` 格** 排列，单格 **`256×256`**（内置 **`10%` 安全留白边距**，保证任意格四边像素 `Alpha == 0`，杜绝跨格渗色与切边方框）。

| 文件名 | 通道契约（精确像素语义） | 色彩空间 | 编码与后处理要求 | Unity TextureImporter 强制规范 |
| :--- | :--- | :---: | :--- | :--- |
| **`atlas_6way_pos.png`** | `R`=`+X`（右光）<br>`G`=`+Y`（顶光）<br>`B`=`+Z`（前/相机侧光）<br>`A`=精确烟雾消光密度 Alpha | **Linear** (`sRGB = false`) | 16-bit EXR 渲染后归一化并做 **8px RGB 外扩（Edge Padding）** 防 Mipmap 边缘发黑；Alpha 保持精确 Straight Alpha | `Default`, **`sRGB = false`**, `Alpha Source = Input Texture Alpha`, `Wrap = Clamp`, `MipMaps = true`, `Compression = High Quality (BC7)` |
| **`atlas_6way_neg.png`** | `R`=`-X`（左光）<br>`G`=`-Y`（底光/地反光）<br>`B`=`-Z`（背光透射/Rim）<br>`A`=内部黑体温度/火核光学厚度 Mask | **Linear** (`sRGB = false`) | `A` 通道编码 `saturate(tempMask)`：`0` = 低温冷烟、`1` = 炽热核心区；同步做 8px RGB 外扩 | `Default`, **`sRGB = false`**, `Alpha Source = Input Texture Alpha`, `Wrap = Clamp`, `MipMaps = true`, `Compression = High Quality (BC7)` |
| **`atlas_emission.png`** | `RGB`=Cycles 物理黑体火核自发光颜色（含白热核/熔岩橙/边缘余烬）<br>`A`=高温余温/热脉动权重 Mask | **sRGB**（压缩动态范围）或 **Linear + PeakScale**（推荐） | 为保留 HDR 高光不削顶，按 `enc = rgb / peakEmission` 编码为 Linear PNG，并将 `peakEmission` 写入 `atlas_manifest.json` 供 Shader `_EmissionPeakScale` 还原真实 HDR 亮度 | `Default`, **`sRGB = false`**（与 `peakEmission` 配套还原）, `Wrap = Clamp`, `MipMaps = true`, `Compression = High Quality (BC7)` |
| **`atlas_motion_vec.png`** | `R`=`Vx`（屏幕水平光流）<br>`G`=`Vy`（屏幕垂直光流）<br>`B`=光流幅值置信度 / 备用<br>`A`=`1.0` | **Linear** (`sRGB = false`) ⚠️ | 精确编码：`enc = clamp((v_uv / maxVelUV) * 0.5 + 0.5, 0.0, 1.0)`；**`0.5`（128/255 或 16-bit 32768）严格表示零位移**！在 Alpha 边界外延 4px 光流防边缘撕裂；`maxVelUV` 写入 `atlas_manifest.json` | `Default`, **`sRGB = false`** ⚠️, `Wrap = Clamp`, **`MipMaps = false`** ⚠️, **`Compression = None`**（或平台最高精度 `RGBA32/RG16`，**严禁 DXT/BC1 块压缩**以防光流撕裂方块！） |

#### 6-Way 光照棚与坐标系转换硬约定（Blender Z-up 右手系 → Unity Y-up 左手系）

在 Blender Cycles 中使用 **正交相机**（放置于 `-Y` 轴看朝 `+Y` 原点，屏幕右为 Blender `+X`，屏幕上为 Blender `+Z`，朝向相机为 Blender `-Y`）进行 6 盏纯白平行灯（关闭环境世界背景光，使用 `Principled Volume` 仅开密度散射、关闭自发光）的独立烘培，并按以下映射写入 Unity 粒子局部空间通道，**彻底消除轴向反了导致打光反向的低级错误**：

| Unity Shader 局部光照通道 | 物理含义（相对面向相机的粒子面板） | Blender 平行光来光方向（光源指向烟团） | 写入目标贴图通道 |
| :---: | :--- | :--- | :---: |
| **`+X`（Right）** | 光从右侧照来 | Blender `+X → -X`（光源在 `+X`） | `atlas_6way_pos.R` |
| **`+Y`（Top）** | 光从上方照来 | Blender `+Z → -Z`（光源在 `+Z`） | `atlas_6way_pos.G` |
| **`+Z`（Front / Camera）** | 光从相机前方照来 | Blender `-Y → +Y`（光源在 `-Y`） | `atlas_6way_pos.B` |
| **`-X`（Left）** | 光从左侧照来 | Blender `-X → +X`（光源在 `-X`） | `atlas_6way_neg.R` |
| **`-Y`（Bottom / Ground）** | 光从下方/爆心底照来 | Blender `-Z → +Z`（光源在 `-Z`） | `atlas_6way_neg.G` |
| **`-Z`（Back / Rim Trans）** | 光从烟团背后透射而来 | Blender `+Y → -Y`（光源在 `+Y`） | `atlas_6way_neg.B` |

#### 2D 光流 `Motion Vector` 提取与校验规范
- **双通道来源保障**：
  - 首选：Cycles 开启 `use_pass_vector = True`（渲染 `Vector` Pass 32-bit EXR），直接读取像素从 `frame(t)` 到 `frame(t+1)` 的精确 2D 屏幕位移矢量（`Vector.zw` 或反向 `Vector.xy`，按 Blender 官方约定转换为每格归一化子格 UV 步长 `Δu, Δv`）；
  - 兜底/校验：当体积内部多重散射导致 Cycles Vector Pass 在稀疏边缘不连续时，在 `pack_atlas_4pack.py` 中对高密核心与稀疏边缘使用 `OpenCV DIS Optical Flow`（针对密度与亮度加权图计算）做平滑融合与边界外延，确保整格矢量场连续无噪点。
- **元数据契约 (`atlas_manifest.json`)**：必须记录 `gridCols = 8`、`gridRows = 8`、`frameCount = 64`、`cellSizePx = 256`、`maxVelUV`（Shader 端 `_MotionStrength` 默认基准值）、`emissionPeakScale`、`flipMotionY`（Unity UV 原点左下 vs PNG 左上转换标志）、以及 4 张图集的 SHA-256 校验值。

### 2.4 Blender Cell Fracture 真实物理刚体碎裂（玄武岩碎块族）

彻底淘汰 v3/v4 单一程序化低模碎石（`vfx_shattered_rock_chunk.obj`），由 `tools/vfx_bake/fracture_basalt_rocks.py` 无头产出商业级高精度破片资产族：

1. **生成工艺**：
   - 在 Blender 中构建带多级 Displace 噪声（Voronoi Crackle + Musgrave）的粗糙玄武岩母体；
   - 使用 **Cell Fracture** 插件（非均匀点云分布 + 递归二次细碎 + 断面噪声置换 `margin = 0.002`）碎裂，按体积/长宽比筛选 **`4 ~ 6` 种形态鲜明的代表变体**：
     - `vfx_basalt_chunk_01_boulder`（厚重主爆岩块，~380 tris）
     - `vfx_basalt_chunk_02_wedge`（尖锐崩裂楔形片，~280 tris）
     - `vfx_basalt_chunk_03_slab`（扁平掀翻石板，~320 tris）
     - `vfx_basalt_chunk_04_splinter`（细长高速飞石，~220 tris）
     - `vfx_basalt_chunk_05_crumb`（多面碎岩渣，~180 tris）
     - `vfx_basalt_chunk_06_jagged`（锯齿断口岩块，~340 tris）
2. **表面细节与通道烘焙**：
   - **断面硬/软混合法线**：保留破损棱角硬边（Auto Smooth `38°`），配合高模烘焙的 `1024×1024` 共用图集（`tex_basalt_albedo_rough.png` + `tex_basalt_normal.png`）；
   - **顶点色通道契约**（对接 `VFX_Stylized_DarkRockLit.shader` 升级版）：
     - `VertexColor.R` = 几何凹缝/破损面 **Ambient Occlusion**（强化岩块体积厚重感）；
     - `VertexColor.G` = **内破损断面炙热权重**（仅新裂开的内断面为 `1.0`，外皮风化面为 `0.0`，让碎石飞出瞬间仅断面渗出暗红高温余烬，0.45s 内迅速冷却为纯哑光焦黑玄武岩！）；
   - **导出规格**：导出统一居中枢轴（Origin 位于重心）、尺寸归一化为 `1.0m` 包围盒的 `.fbx`（主用，支持顶点色与法线）与 `.obj`（跨引擎备份），单资产三角面严格控制在 `180 ~ 450 tris`。

### 2.5 Layer 1 自动化自检门禁（`verify_atlas.py`）

每次烘培完成后自动执行，以下 5 项任一失败则退出码非 0，禁止进入 Unity：
1. **尺寸与格点合规**：4 张图集均为 `2048×2048` 8-bit/16-bit PNG，无损读取；
2. **零切边红线（`BorderMax == 0`）**：检查全部 64 个 `256×256` 子格的 2px 外圈，`atlas_6way_pos.A` 最大值必须 `<= 2/255`，严禁烟团贴边截断形成方框；
3. **6 向通道有效分化**：6 个光照方向通道均非全黑/全白，且 `+X` 与 `-X`、`+Y` 与 `-Y` 的像素均值差或相关系数 `< 0.92`（证明 6 向真正具有立体方向受光差异，而非复制同一灰度图）；
4. **光流动态有效性与零点校准**：`atlas_motion_vec` 非空帧区域 `RG` 均值落在 `[0.45, 0.55]` 区间且标准差 `> 0.025`（证明存在真实多向涡旋运动，非全静态灰图）；
5. **尾帧耗散闭合**：第 `63` 格平均密度 `< 5%` 峰值密度，避免寿命结束突兀消失。

---

## 3. Layer 2 · Unity 6 商业级实时渲染与导演编排层

### 3.1 核心生产级 Shader：`VFX_Production_6WayMotionVector.shader`

- **文件路径**：`packages/com.local.vfx-core/Shaders/Production/VFX_Production_6WayMotionVector.shader`
- **Shader 菜单名**：`VFXCore/Production 6Way MotionVector`
- **架构基线**：Unity 6 URP 17 (`UniversalPipeline`)、`#pragma target 3.5`、100% **SRP Batcher 兼容**（全部标量/矢量参数严格包裹于 `CBUFFER_START(UnityPerMaterial)`）、复用 `../VFXCommon.hlsl` 与 URP `Lighting.hlsl`。

#### 3.1.1 Shader 属性与 `Custom1` 粒子通道契约

| 分组 | 核心属性 | 默认值与职责 |
| :--- | :--- | :--- |
| **Atlas 四件套** | `_PosLightAtlas` / `_NegLightAtlas` / `_EmissionAtlas` / `_MotionVecAtlas` | 绑定 Layer 1 烘培的 `8×8` 四件套；`_AtlasGrid = (8, 8, 64, 0)` |
| **Motion Vector 插值** | `_MotionStrength`（`float`）、`_FlipMotionY`（`0/1`）、`_CellPadUV`（`0.002`） | `_MotionStrength` 对齐 `atlas_manifest.json` 的 `maxVelUV`；`_CellPadUV` 限制扭曲 UV 不越过当前 `1/8` 子格边界 |
| **6-Way 实时光照** | `_SmokeAlbedo`、`_MainLightWeight`、`_BackLightTrans`、`_AmbientWeight`、`_ShadowMinLuma` | `_SmokeAlbedo` 控制暗黑焦炭烟雾基色（如 `(0.24, 0.21, 0.20)`）；`_BackLightTrans` 控制背光 `-Z` 散射透光量 |
| **爆心内部虚拟点光源** | `_ExplosionLightPosWS`（`Vector`）、`_ExplosionLightColor`（`HDR Color`）、`_InnerLightRadius`、`_InnerLightScatter` | 由 `VfxExplosionLightSync.cs` 每帧同步爆心世界坐标与黑体衰减颜色/强度；支持全局 `Shader.SetGlobalVector` 或单材质 `MaterialPropertyBlock` |
| **黑体自发光演化** | `_EmissionPeakScale`、`_EmissionIntensity`、`_EmissionCoolCurve`、`_BlackbodyTint` | 还原烘培 HDR 亮度，结合 `neg.a` 温度 Mask 与生命周期衰减 |
| **深度与混合** | `_UseSoftParticles`、`_SoftParticleFade`、`_AlphaScale`、`_SrcBlend = 5`、`_DstBlend = 10` | 软粒子深度融合 + Alpha Blend + URP `MixFog` |

**`Custom1.xyzw`（`TEXCOORD1`）粒子通道契约**（`_UseCustomStreams = 1` 开启）：
- `Custom1.x`：归一化播放进度 `phase ∈ [0, 1]`（驱动 `64` 帧索引，允许每个粒子按各自 `Normalized Age` 独立推进或叠加随机起始偏移，彻底打破重复感）；
- `Custom1.y`：黑体自发光冷却乘数（`1.0 → 0.0`，控制晚生烟团更偏冷黑烟、早生核心更炽热）；
- `Custom1.z`：额外 HDR 爆燃增亮（`>= 0`）；
- `Custom1.w`：单粒子 6-Way 内透光强度乘数（默认 `1.0`）。

#### 3.1.2 核心 HLSL 算法管线（伪代码契约）

```hlsl
// 1. 计算 8x8 双帧索引与子格边界安全范围
float frameF = saturate(phase) * (_AtlasGrid.z - 1.0001); // 0 .. 62.9999
float idxA   = floor(frameF);
float idxB   = min(idxA + 1.0, _AtlasGrid.z - 1.0);
float blend  = frac(frameF);

float2 cellSize = 1.0 / _AtlasGrid.xy;
float2 minA, maxA, uvA = CalcAtlasCellUV(uv0, idxA, _AtlasGrid.xy, _CellPadUV, minA, maxA);
float2 minB, maxB, uvB = CalcAtlasCellUV(uv0, idxB, _AtlasGrid.xy, _CellPadUV, minB, maxB);

// 2. Motion-Vector 双向光流扭曲插值（正向推 A、反向拉 B，彻底消灭跳帧）
float2 mvA = (SAMPLE_TEXTURE2D(_MotionVecAtlas, sampler_MotionVecAtlas, uvA).rg - 0.5) * 2.0;
float2 mvB = (SAMPLE_TEXTURE2D(_MotionVecAtlas, sampler_MotionVecAtlas, uvB).rg - 0.5) * 2.0;
mvA.y *= (_FlipMotionY > 0.5 ? -1.0 : 1.0);
mvB.y *= (_FlipMotionY > 0.5 ? -1.0 : 1.0);

float2 warpA = clamp(uvA - mvA * (_MotionStrength * blend)         * cellSize, minA, maxA);
float2 warpB = clamp(uvB + mvB * (_MotionStrength * (1.0 - blend)) * cellSize, minB, maxB);

half4 posSample = lerp(SAMPLE_TEXTURE2D(_PosLightAtlas, sampler_PosLightAtlas, warpA),
                       SAMPLE_TEXTURE2D(_PosLightAtlas, sampler_PosLightAtlas, warpB), blend);
half4 negSample = lerp(SAMPLE_TEXTURE2D(_NegLightAtlas, sampler_NegLightAtlas, warpA),
                       SAMPLE_TEXTURE2D(_NegLightAtlas, sampler_NegLightAtlas, warpB), blend);
half4 emiSample = lerp(SAMPLE_TEXTURE2D(_EmissionAtlas, sampler_EmissionAtlas, warpA),
                       SAMPLE_TEXTURE2D(_EmissionAtlas, sampler_EmissionAtlas, warpB), blend);

// 3. 通用 6-Way 方向光合成函数（将世界方向投射到粒子相机面对局部基 T/B/N）
// lightDirLocal = float3(dot(L, T), dot(L, B), dot(L, N))
// Eval6Way(L_local, posRGB, negRGB):
//   wPos = max(0,  L_local); wNeg = max(0, -L_local);
//   return dot(wPos, posRGB) + dot(wNeg, half3(negRGB.r, negRGB.g, negRGB.b * _BackLightTrans));

// 3A. URP 主平行光
Light mainLight = GetMainLight();
half mainContrib = Eval6Way(WorldToParticleLocal(mainLight.direction, T, B, N), posSample.rgb, negSample.rgb);
half3 litColor = mainLight.color * mainContrib * _MainLightWeight;

// 3B. 爆炸内部虚拟点光源（从爆心向外照亮翻滚烟团的内壁！）
float3 toFrag = input.positionWS - _ExplosionLightPosWS.xyz;
float  distSq = dot(toFrag, toFrag);
float3 innerL = -normalize(toFrag + 1e-4); // 光线从爆心射向当前片元
float  atten  = 1.0 / (1.0 + distSq / max(0.05, _InnerLightRadius * _InnerLightRadius));
half   inner6 = Eval6Way(WorldToParticleLocal(innerL, T, B, N), posSample.rgb, negSample.rgb);
litColor += _ExplosionLightColor.rgb * (inner6 * atten * _InnerLightScatter * innerLightMult);

// 3C. 环境球谐兜底光（保障暗室有立体暗调层次、白昼不死黑）
half avg6Way = dot(posSample.rgb + negSample.rgb, half3(1, 1, 1)) * (1.0 / 6.0);
half3 shAmbient = SampleSH(N) * max(_ShadowMinLuma, avg6Way) * _AmbientWeight;
litColor += shAmbient;

// 4. 物理黑体自发光叠加 + 烟雾吸收调制 + 软粒子 + 雾效
half3 smokeRGB = litColor * _SmokeAlbedo.rgb * input.color.rgb;
half  tempMask = negSample.a;
half3 fireRGB  = emiSample.rgb * _EmissionPeakScale * _EmissionIntensity * coolMult * lerp(0.65, 1.35, tempMask);
half3 finalRGB = smokeRGB + fireRGB;
half  finalA   = saturate(posSample.a * _AlphaScale * input.color.a * softParticleFade);
finalRGB = MixFog(finalRGB, input.fogFactor);
```

### 3.2 真 PlayMode 帧步进录制管线（解锁 GPU VFX Graph 万级微粒）

#### 为什么必须升级为真 PlayMode 录制？
现有 [VfxLabCli.cs](../vfx-lab-u6/Assets/Editor/VfxLabCli/VfxLabCli.cs) 的 `RecordSequence` 仅在 EditMode 中通过 `ParticleSystem.Simulate(dt)` 驱动 Shuriken 粒子：
- **致命短板 1**：Unity 6 的 **GPU VFX Graph（`VisualEffect`）** 的 Compute Shader 模拟、3D Curl Noise 湍流场、GPU Ribbon/Strip 拖尾以及基于场景碰撞体的地面弹跳在 EditMode 离线 `Camera.Render()` 中极易不同步或退化；
- **致命短板 2**：`PlayableDirector`（Timeline）、真实物理刚体（`Rigidbody` 碎石撞击）以及 `Volume` 实时插值只有在真 PlayMode 的完整帧循环中才能 100% 复现游戏实机观感。

#### v5 PlayMode 帧步进录制器设计
- **组件落点**：
  - Runtime 驱动：`vfx-lab-u6/Assets/VFXCore/Stages/VfxPlayModeCaptureDriver.cs`
  - Editor CLI 入口：`vfx-lab-u6/Assets/Editor/VfxPlayModeRecorder/VfxPlayModeRecorderCli.cs`
  - Python CLI 子命令：`u6_cli.py record-playmode`（保留原有 EditMode `capture` / `record` 兼容旧批次）
- **核心确定性机制**：
  1. 启动 Unity 批处理（**必须启用真实 GPU 渲染，严禁 `-nographics`**），加载 `CombatCourtyardStage.unity`（或指定环境模式 `combat | daylight | darkroom`），设置 `EditorApplication.isPlaying = true`；
  2. 在 `Awake()` 中锁死确定性步进时钟：
     - `Time.captureFramerate = fps`（默认 `20` 或 `30`，推荐 **`20fps` 对应 `dt = 0.05s`**，直接完美对齐审图 Skill 要求的 12 帧连续演进条 `dt = 0.05s`！）；
     - `Time.fixedDeltaTime = 1.0f / 60.0f`；固定所有 `ParticleSystem.randomSeed` 与 `VisualEffect.startSeed`；
  3. 每帧在 `WaitForEndOfFrame()` 后读取目标渲染相机（完整经过 URP Renderer、Bloom/ACES/ChromaticAberration/Vignette/LensDistortion 后处理栈）输出 `frame_0000.png .. frame_NNNN.png`；
  4. **自动产出审图必需 3 件套**：
     - `sequence_manifest.json`（含 `materialErrorCount`、`maxMagentaPixelRatio`、GPU VFX Graph 实时粒子活跃峰值 `peakGpuParticles`）；
     - `motion_continuity_strip_12f.png`（调用 `tools/gifgen/gif_composer.py` 自动从爆发起点抽取连续 12 帧 `dt = 0.05s`，横向 `4×3` 或 `6×2` 拼接并打上精确毫秒时间戳 `t=0.00s .. 0.55s`）；
     - `preview_20fps.gif`（高清动态预览）与可选 `v4_vs_v5_side_by_side.png`（同机位同框对比图）。

#### GPU VFX Graph 万级碰撞微粒规格（`VFXG_DarkCombustion_SparksAndAsh.vfx`）
解锁 PlayMode GPU Compute 后，在标杆爆炸中正式挂载 3 层多尺度 GPU 微粒系统，总活跃峰值 **`8,000 ~ 15,000` 颗**：
1. **高速炽热火星流（`4,000 ~ 6,500` 颗，带 Strip/Velocity-Aligned 拖尾）**：
   - 起爆 `0.00~0.08s` 球面+锥形超高速喷射（`10~26 m/s`），叠加 3D Curl Noise 湍流弯曲轨迹 + 重力（`-14 m/s²`）+ **Plane/Depth Collision（`y = 0` 石砖地面弹性反弹 `bounce = 0.42`, `friction = 0.35`）**，撞地后二次四溅拖出短促橘红火花！
2. **中尺度飘浮余烬碎屑（`2,500 ~ 4,500` 颗）**：
   - 随热气流上升旋转，开启高频呼吸闪烁（Flicker）与黑体色温衰减（白金→亮橙→血红→炭灰），维持 `0.25~2.20s` 电影余韵。
3. **微尺度尘埃与冲击粉尘雾点（`1,500 ~ 4,000` 颗）**：
   - 贴地冲击波掠过石砖表面时卷起的细微碎尘与烟灰颗粒，在爆炸主点光源照亮下呈现真实空气丁达尔颗粒感。

### 3.3 导演级 4 拍节奏与 URP 后处理打击感驱动（`VfxPostProcessImpulse.cs`）

- **组件落点**：`packages/com.local.vfx-core/Runtime/Impact/VfxPostProcessImpulse.cs`（实现 `IVfxReplayable`，同时支持 PlayMode `Update()` 与确定性 `StepSimulation(float t)`）。
- **核心设计原则**：**零资产污染**（运行期 `ScriptableObject.Instantiate` 克隆专属 `VolumeProfile`，销毁时释放）+ **克制电影级参数**（严禁 v3 式全屏灰白壁纸或整屏过曝糊白）。

#### 3.3.1 URP Post-Process Volume 毫秒级脉冲曲线规格

| URP Volume Override | 触发窗口 | 峰值参考值（基于基准 Profile 的增量/覆盖） | 美术职责与反过曝红线 |
| :--- | :---: | :--- | :--- |
| **`Bloom`** | `0.00 ~ 0.35s` | `intensity`: `+0.55`（峰值 `~1.0`），`threshold`: 瞬降 `0.90 → 0.72` 后 `0.12s` 恢复 | 仅在起爆核燃点亮白热核辉光；严禁持续超过 `0.15s` 造成整屏发白 |
| **`ChromaticAberration`** | `0.00 ~ 0.16s` | `intensity`: `0.0 → 0.32`（`0.04s` 峰值）→ `0.0` | 仅作用于画面四周边缘表现超压冲击，中心保持锐利不发虚 |
| **`Vignette`** | `0.00 ~ 0.45s` | `intensity`: `+0.16`（峰值 `~0.34`），`smoothness = 0.45` | 瞬时暗角收缩压迫视野，强化爆心视觉聚焦 |
| **`LensDistortion`** | `0.00 ~ 0.12s` | `intensity`: `0.0 → -0.14`（中心瞬间外鼓）→ `+0.03`（轻微回弹）→ `0.0` | 表现冲击波扫过镜头的物理空气压迫，严禁超过 `±0.20` 防画面畸变穿帮 |

#### 3.3.2 `Camera Impulse` 多频震屏 + 动态衰减主爆点光源
- **多频衰减震屏**：叠加 **低频重击波**（`7.5 Hz`, 垂直 Y 轴主导，表现地面震动）+ **高频震颤波**（`26 Hz`, X/Y/Roll 轻微抖动，表现冲击波气浪），按 `exp(-t * 8.5)` 指数衰减，`0.38s` 内完全平复；
- **动态衰减主爆点光源（`ExplosionMainPointLight`）**：
  - 位置：`(0, 1.15, 0)`（随火球浮力微升至 `y = 1.85m`）；
  - 实时阴影：开启 `Soft Shadows`（使战场石柱/矮墙投出真实爆炸长影！）；
  - 亮度与色温曲线：`t=0.02s` 峰值 `intensity = 38.0, range = 14.0m, color = #FFE8B8` → `t=0.18s` `intensity = 22.0, color = #FF6A14` → `t=0.55s` `intensity = 7.5, color = #B81F08`（叠轻微高频火光摇曳）→ `t=1.40s` 柔和熄灭；
  - **双向联动**：`VfxExplosionLightSync.cs` 每帧将主爆点光源的世界坐标与衰减 HDR 颜色写入 `_ExplosionLightPosWS` / `_ExplosionLightColor`，让 `VFX_Production_6WayMotionVector` 的烟团内壁与战场石柱受光 **100% 同源、同色、同频**！

#### 3.3.3 标杆爆炸「精准 4 拍（4-Beat）」导演时间轴编排

| 节拍 | 时间窗口 | 核心视觉事件与多层级联动 |
| :---: | :---: | :--- |
| **Beat 1 · 蓄能预兆 (Anticipation)** | `0.00 ~ 0.05s` | 地面高温裂纹预闪 + 微弱向内吸气热浪折射（`VFX_Distortion_HeatHaze`），建立“压缩→释放”的张力反差 |
| **Beat 2 · 爆心冲击 (Detonation Impact)** | `0.05 ~ 0.18s` | 主爆点光源瞬间白热峰值 + URP 四联后处理脉冲 + Camera Impulse 重击 + 6-Way 核心爆炎高速膨胀 + 贴地冲击波扩散 + GPU 万级火星喷射 + 焦坑地裂贴花烙印（严格贴地 `scaleY = 0.06m`，零岩石穿帮） |
| **Beat 3 · 体积翻滚与破片雨 (Volumetric Billow & Debris)** | `0.18 ~ 0.85s` | 6-Way 流体烟团经 Motion Vector 呈现真实蘑菇云涡旋翻卷，爆心内部虚拟点光源从内壁透射出滚烫熔岩橙红与厚重炭黑外皮的强烈体积明暗；6 种 Cell Fracture 玄武岩破片抛物线砸地弹跳；GPU 火星撞击石砖二次反弹 |
| **Beat 4 · 冷却余烬与黑烟消散 (Cooldown & Aftermath)** | `0.85 ~ 2.40s` | 黑体自发光渐冷却为暗红脉动余烬直至熄灭，厚重黑烟靠浮力缓缓升腾并自然耗散；地裂熔岩冷却为深暗红焦痕；数千颗细碎余烬与灰烬随微风缓缓飘散 |

### 3.4 真实迷你实战场景（Combat Courtyard Test Stage）

**严禁继续仅在空荡灰白格子棚里给商业级特效签放高分！** v5 正式建立统一实战验收舞台 `vfx-lab-u6/Assets/VFXCore/Stages/CombatCourtyardStage.unity`（由 `VfxCombatStageBuilder.cs` 程序化确定性搭建，零第三方版权资产依赖）：

1. **地面与物理交互**：
   - `24m × 24m` PBR 风化暗色石砖广场（`y = 0.000m` 精确对齐，含程序化无缝石砖 Albedo / Normal / Roughness 贴图 + 轻微缝隙高低起伏感），挂接精确 `BoxCollider` 供玄武岩破片与 GPU VFX Graph 火星真实碰撞反弹；
2. **中景建筑参照与光照交互道具（核心验收锚点）**：
   - 在爆心半径 `3.8m ~ 6.8m` 的后方与左右两侧半环形布置 **4 根残破断柱、2 段半高石矮墙、1 组低台阶石基与 2 组战场木箱/铁艺火盆架**（全部开启接收实时点光源光照与动态阴影）；
   - **验收价值**：爆炸瞬间，镜头中清晰可见炽热橙红火光打亮石柱断裂面与矮墙砖缝、并在背后拉出动态阴影，直观检验特效与真实战场的**空间尺度感与光照融合度**；
3. **远景层次与真实 URP 渲染链**：
   - 远景暗色城墙剪影 + 天际微光梯度 + 柔和大气雾（`ExponentialSquared` 极轻雾效），挂载真实商业级 `VolumeProfile`（ACES Filmic Tonemapping + High-Quality Bloom + 轻度 Vignette + SSAO）；
4. **多模式一键切换与机位标定**：
   - 支持命令行参数一键切换：`--stage combat`（默认主验收模式：暗黑黄昏实战庭院）、`--stage combat-day`（白昼晴空实战庭院，检验强日照下烟火可读性）、`--stage darkroom` / `--stage daylight`（保留旧空棚模式用于纯粹技术排查与与 v4 历史同机位对照）；
   - 标定 2 个标准机位：**主战斗视角**（3/4 斜俯视，距爆心 `8.8m`、高 `3.4m`、`FOV 45°`）与 **低仰视压迫特写机位**（距爆心 `6.2m`、高 `1.45m`、`FOV 50°`）。

---

## 4. Layer 3 · 跨风格零成本复用与扩展路线

**核心工程洞察**：无论是写实暗黑、日漫赛璐璐还是国风水墨，**真实可信的爆炸都共享同一套底层流体物理动力学**（爆发膨胀、涡旋卷吸、热浮力上升、耗散消退）。v5 的最大工业红利在于：**Blender Layer 1 解算出的 OpenVDB 缓存、6-Way 光照通道与 2D Motion Vector 图集可以零重复解算复用到全部商业风格**，只需在 Layer 2 的 Shader 着色与后处理阶段切换风格渲染语法！

### 4.1 三大主流商业风格复用矩阵

| 风格路线 | 商业对标游戏 | Layer 1 复用内容（零重复解算） | Layer 2 Shader 与着色特化改造 | 配套粒子与打击感差异 |
| :--- | :--- | :--- | :--- | :--- |
| **1. 暗黑写实**<br>`Dark Fantasy` | 《暗黑破坏神 4》<br>《黑神话：悟空》<br>《流放之路 2》 | 全套 4 件套原汁原味使用（`6way_pos/neg` + `emission` + `motion_vec`）+ Cell Fracture 玄武岩 | `VFX_Production_6WayMotionVector.shader`：平滑 6-Way 体积光照 + 爆心虚拟点光源内透 + 连续黑体辐射冷却 + 软粒子 | GPU 8,000~15,000 颗碰撞火星/灰烬 + 真实焦坑地裂 + 克制 Bloom/LensDistortion/重击震屏 |
| **2. 日漫赛璐璐**<br>`Anime Cel` | 《Hi-Fi RUSH》<br>《原神》<br>《绝区零》 | **100% 复用**同一 `atlas_6way_pos/neg` 与 `atlas_motion_vec`（无需重新解算 Mantaflow！） | `VFX_Production_CelFluid.shader`（衍生变体）：<br>① 将 6-Way 实时光照标量过 **3 阶硬色阶量化（`smoothstep` 极窄带宽 `0.015`）** 映射高光奶油黄/炽橙/深紫影三阶色带；<br>② 利用相邻 UV 采样的 `pos.a` 密度梯度实时生成 **粗黑手绘轮廓描边（Density-Gradient Ink Outline）**；<br>③ 开放 **作画抽帧开关（`12fps/15fps` 阶梯相位或降低 `_MotionStrength`）**，复刻 2D 原画师手绘作画（Sakuga）张力；<br>④ 晚拍用 `neg.a` 驱动干净大圆弧硬切破洞消散 | 替换破片为锐利漫画星芒/硬边碎块；GPU 粒子改为高饱和硬边速度线与电火花；URP 后处理叠加瞬时极短局部漫画高对比脉冲 |
| **3. 国风水墨**<br>`Ink Wash / Sumi-e` | 《黑神话：悟空》水墨章节<br>《永劫无间》<br>《墨境》 | **100% 复用**同一流体密度场 `pos.a`、温度场 `neg.a` 与 2D 光流 `atlas_motion_vec` | `VFX_Production_InkFluid.shader`（衍生变体）：<br>① 保留 120fps 丝滑 Motion Vector 光流插值，让水墨呈现真实的**入水翻卷扩散感**；<br>② 将 `pos.a` 密度与 6-Way 受光差映射为 **五色墨阶（焦/浓/重/淡/清）**，并在密度过渡带驱动 **湿边聚墨加深（Wet-Edge Darkening）**；<br>③ 叠加无缝宣纸纤维噪声做毛细管渗化边缘；<br>④ 仅在 `neg.a > 0.72` 的核心高温区点缀 **`<= 15%` 面积的克制朱砂红**，暗室自动叠柔和冷白宣雾轮廓 | 替换火星为飞墨滴与枯笔飞白短丝带；地面贴花改为湿润水墨晕圈；后处理去重色散，仅留极轻暗角与水墨呼吸节奏 |

### 4.2 跨风格扩展实施顺序
1. **Milestone 1（当前最高优）**：全链路打穿第 1 块商业标杆 **`V5_Hero01_DarkFantasy_FluidCombustion`**（Layer 1 烘培 → Layer 2 Shader + PlayMode GPU 粒子 + 后处理 + Combat Courtyard 实战场 → Layer 4 审图实测 **`>= 8.0 / 10`**）；
2. **Milestone 2**：直接复用 `V5_Hero01` 的 6-Way + Motion Vector 图集，零重算开发 `VFX_Production_CelFluid.shader` 与 `VFX_Production_InkFluid.shader`，将 1A 赛璐璐与 2A 水墨同步升级至 v5 商业级；
3. **Milestone 3**：将 6-Way 图集规范与 PlayMode 录制管线反哺接入 `OPENVFX_SPEC_V1` 升级为 v2 Schema，支持跨项目一键导出与复用。

---

## 5. Layer 4 · 质量验收门禁、性能预算与首个标杆签放标准

### 5.1 商业运行性能预算（中端 PC `RTX 3060 Ti` / 1080p 60fps 基准）

| 性能维度 | 单个 Hero 级大招爆炸预算上限 | 优化保障手段 |
| :--- | :--- | :--- |
| **图集显存占用（4 张 2048×2048）** | `~22 ~ 28 MB`（`pos/neg/emission` 用 BC7 各 ~4MB，`motion_vec` 用 RG16/RGBA32 无压缩 ~8~16MB） | 如需适配移动端/中低配，可将 `motion_vec` 降为 `1024×1024` RG16（仅 `2 MB`），视觉插值几乎无损 |
| **Draw Call（单次爆炸总计）** | `<= 14 Draw Calls` | 全部 Shader 100% SRP Batcher 兼容；6 种玄武岩变体共用 1 张 PBR 图集与 1 个材质；万级火星由单个 GPU VFX Graph 合批绘制 |
| **GPU 粒子活跃峰值** | `8,000 ~ 15,000` 颗（单发 Hero 技能） | GPU Compute Shader 全程驻留显存，CPU 零逐粒子开销；提供 Quality LOD 系数（高配 1.0 / 中配 0.5 / 低配 0.25） |
| **单帧 GPU 渲染耗时（1080p）** | `<= 1.8 ms`（含 6-Way 透明过绘 + GPU 微粒 + 1 盏实时阴影点光源） | 控制 6-Way 烟火核心粒子数量在 `12 ~ 24` 个大体积层次卡片（靠流体内部涡旋撑复杂度而非堆 200 层无脑叠绘），严控 Overdraw |

### 5.2 首个标杆 `V5_Hero01_DarkFantasy_FluidCombustion` 强制签放门禁

任何声称达到“v5 生产级”的特效资产，交付前**必须**通过 [.agents/skills/vfx-production-critic/SKILL.md](../.agents/skills/vfx-production-critic/SKILL.md) 独立审图，并同时满足以下 6 条硬条件：

1. **技术零报错**：`materialErrorCount == 0`、`maxMagentaPixelRatio == 0`、`verify_atlas.py` 5 项全绿、SRP Batcher 兼容审计通过；
2. **完整实拍证据包齐备**：包含 `motion_continuity_strip_12f.png`（`dt = 0.05s`）、`v4_vs_v5_side_by_side.png`、`CombatCourtyardStage` 实景多时刻图与 `20fps` 高清动图；
3. **铁律 1 过关**：12 帧演进条肉眼清晰呈现真实流体内部涡旋翻滚与轮廓拓扑形变，无静态贴图放大旋转、无 8×8 跳帧闪屏；
4. **铁律 2 过关**：相对 v4 `V4_06_DarkFantasy_Combustion` 呈现跨代级立体体积与物理密度跃迁，商业大作 6 大特征无一缺失；
5. **铁律 3 过关**：在 `CombatCourtyardStage` 实战场景中，爆炸主点光源真实照亮周边石柱/矮墙，地裂与 6 种玄武岩破片及万级 GPU 火星地面交互零穿帮，URP 后处理脉冲克制有冲击力不糊屏；
6. **最终残酷商业分 `>= 8.0 / 10`**，且完整附带「8 年经验特效主美 3 大最刺眼毛病」供后续精修迭代。
