# OpenVFX 风格化内容设计语法规范 v4.0（`VFX_STYLE_DESIGN_GRAMMAR`）

> **版本**：`v4.0`（美术—工程—提示词三端同步版）  
> **架构定位**：Layer 1 语义意图（`vfx_intent.v1.json`）+ `(targetStyle, expressionMode)` → **Style Contract Card（风格设计-实现同步卡）** → Style Design Director → Layer 2 跨引擎标准包（`.vfxbundle/vfx_spec.v1.json`）→ **6 方向视觉品鉴盘（Visual Tasting Board）**  
> **配套规范**：[工程与 QA 提示词同步协议 v4](VFX_PROMPT_CONTRACT_V4.md) | [OpenVFX v1.0 规范](OPENVFX_SPEC_V1.md) | [Intent Schema](schemas/vfx_intent.v1.schema.json) | [Spec Schema](schemas/vfx_spec.v1.schema.json)  
> **核心铁律**：**先设计，再内容；真美术，不唯伪指标。风格化不是浅层换色，更不是为了凑“零共用网格”而硬造怪异塑料模型或拿错 Shader 硬凑；每一种美术表达都必须由真实对标拆解、专职 Shader 渲染数学、匹配贴图载体与视觉一票否决红线四位一体锁死。**

---

## 1. v3 复盘与 v4 架构重构：废除伪指标，确立「风格设计-实现同步卡」

### 1.1 v3 核心教训与正式废除清单

v3 阶段验证了 `anime_cel`（日式赛璐璐）的正确方向，却在其余 3 套风格上出现了严重美术误差。根因只有三条：**美术设计与工程实现割裂**、**伪指标 `Mesh Jaccard = 0.000` 绑架造型**、**缺少专职 Shader 导致拿旧 Shader 硬凑**。

自 **v4.0** 起，以下 v3 设计与工程门禁**正式永久废除**：

| 废除对象 | v3 错误做法与画面灾难 | v4 正本清源方案 |
| :--- | :--- | :--- |
| **机械门禁 `Mesh Jaccard = 0.000`** | 为满足“两两网格零重合”，强行给水墨/赛博/暗黑造出反物理的刚性异形壳，绑架美术判断；且误导 QA 将工程指标当高分依据 | **彻底废除 `Mesh Jaccard` 机械门禁**。允许按真实物理/美术需要共用合理基础载体（如 Quad Billboard、光滑球壳/半球、碎石体），改由 **Style Contract 白名单 + 专职 Shader + Visual Veto 盲检** 保障真风格 |
| **水墨爆炸用 `vfx_ink_splash_fan` + `InkSlash`** | 刚性 3D 黑弯片套用刀光硬切 Shader，导致爆炸像黑色塑料尖瓣、枯树枝、蜘蛛腿与发光铁丝 | **彻底废除 `vfx_ink_splash_fan` 与 `InkSlash` 做爆炸主体**（`InkSlash` 仅限刀光 `melee_slash`）。改用专职 **`VFX_Stylized_InkDiffusion.shader`** + 宣纸湿边晕染云/烟缕/泼墨飞白贴图 |
| **赛博爆炸用 `vfx_cyber_octa_cage` + `vfx_cyber_laser_beam` + `vfx_cyber_voxel_shard`** | 浮空八面体水晶塔配粉色竖柱与漂浮绿砖块，且套用护盾 `FresnelShield`，沦为“机关塔摆件”而非 EMP 爆炸 | **彻底废除上述 3 个怪异摆件网格**。改用专职 **`VFX_Stylized_CyberEMP.shader`** 驱动极速扩张碎裂的透明折射 EMP 电磁脉冲半球波 + 高压折线电弧 + 超薄高频 RGB 故障切片 |
| **暗黑魔幻用 `vfx_fantasy_blast_crown` + 护盾发光碎岩** | 锯齿皇冠壳变成空心线框/塑料灯罩碗，碎岩套 `FresnelShield` 变成发红发光的“橡皮泥块”，缺少厚重黑烟压暗 | **彻底废除 `vfx_fantasy_blast_crown` 与护盾发光碎岩**。改用专职 **`VFX_Stylized_VolumetricCombustion.shader`**（外暗内明黑体燃烧浓烟）+ **`VFX_Stylized_DarkRockLit.shader`**（低饱和哑光玄武岩） |
| **廉价全屏灰白放射壁纸式顿帧** | `InvertedMonoFlash` / `ChromaticTintFlash` 全屏铺灰白底噪或廉价速度线壁纸，洗灰暗室、糊住主体 | **彻底废除全屏灰白底噪壁纸顿帧**。赛璐璐改用干净局部漫画星芒闪爆；赛博改用局部色散电弧与极短无底噪锐利闪帧；水墨与暗黑严禁廉价全屏灰雾遮盖 |

### 1.2 v4「三端同步 + 多表达方向」工作流架构

v4 在两层架构中引入 **`expressionMode`（同风格多表达方向）** 与 **Style Contract Card 硬契约**，确保美术文档、工程执行提示词与 QA 审图提示词共享同一唯一真相源（Single Source of Truth）：

```text
┌──────────────────────────────────────────────────────────────────────────────┐
│ Layer 1：语义意图层（vfx_intent.v1.json）                                     │
│  • 描述玩法边界与叙事节奏：archetype / radius / height / duration / beats     │
│  • 新增组合选择键：(targetStyle, expressionMode)                              │
└──────────────────────────────────────┬───────────────────────────────────────┘
                                       ▼
┌──────────────────────────────────────────────────────────────────────────────┐
│ Style Contract Card（本文档第 2 章 — 唯一真相源）                              │
│  • 固定 4 栏：对标拆解 | 美术与节奏 | 专职 Shader/载体/贴图白名单 | 视觉否决红线 │
│  • 强制规则：缺专职 Shader 即触发 BLOCKED 立项补 Shader，严禁旧 Shader 硬凑    │
└──────────────────────────────────────┬───────────────────────────────────────┘
                                       ▼
┌──────────────────────────────────────────────────────────────────────────────┐
│ Layer 2：标准资产包（.vfxbundle）→ Unity 6 URP 17 真机编译                     │
│  • 同步输出「6 方向爆炸视觉品鉴盘」（3×2 Daylight & Darkroom 动态对比盘）       │
└──────────────────────────────────────┬───────────────────────────────────────┘
                                       ▼
┌──────────────────────────────────────────────────────────────────────────────┐
│ Visual Veto First 独立审图门禁（docs/VFX_PROMPT_CONTRACT_V4.md）              │
│  • Step 1 盲检视觉一票否决红线（命中任意 1 条即 0 分打回）                     │
│  • Step 2 0 否决项且贴合对标游戏后，方进入构图/双光照/动效节奏细评              │
└──────────────────────────────────────────────────────────────────────────────┘
```

### 1.3 v4 专职 Shader 契约与贴图资产目录（工程硬绑定表）

为什么之前只有日式赛璐璐对味？因为此前只有赛璐璐拥有专属匹配的 `VFX_Stylized_CelExplosion.shader`。v4 正式确立 **8 个风格化/核心专职 Shader 契约** 的职责边界，**严禁跨职责借用**：

| `shaderContract` | Unity 6 URP 17 文件路径（`packages/com.local.vfx-core/Shaders/`） | Shader 菜单名 | v4 状态与唯一合法职责 |
| :--- | :--- | :--- | :--- |
| **`cel_mesh_explosion`** | `Stylized/VFX_Stylized_CelExplosion.shader` | `VFXCore/Stylized Cel Explosion` | **既有保留** — 仅用于 `anime_cel` 赛璐璐 3 阶硬切体积云簇、粗黑外描边与大弧形破洞溶解 |
| **`ink_diffusion`** | `Stylized/VFX_Stylized_InkDiffusion.shader` | `VFXCore/Stylized Ink Diffusion` | **v4 新增专职** — 专职国风水墨爆炸：湿边聚墨（Wet-Edge Darkening）+ 宣纸流体渗化 + 焦/浓/重/淡/清五色墨阶 + 柔和暗室雾白轮廓 |
| **`cyber_emp`** | `Stylized/VFX_Stylized_CyberEMP.shader` | `VFXCore/Stylized Cyber EMP` | **v4 新增专职** — 专职硬核赛博 EMP 爆炸：透明空间折射（`_USE_SCREEN_REFRACT`）+ 3 通道 RGB 色散 + `16fps` 方波抽帧水平故障切片 + 六边形力场边高光 |
| **`volumetric_combustion`** | `Stylized/VFX_Stylized_VolumetricCombustion.shader` | `VFXCore/Stylized Volumetric Combustion` | **v4 新增专职** — 专职暗黑写实爆炸：外层翻滚受光厚重黑灰焦烟（支持伪球法线与影棚兜底光）包裹内腔白热→橙红→血红黑体冷却火核 |
| **`dark_rock_lit`** | `Stylized/VFX_Stylized_DarkRockLit.shader` | `VFXCore/Stylized Dark Rock Lit` | **v4 新增专职** — 专职暗黑写实碎岩：`Opaque` 低饱和哑光粗糙玄武岩（零护盾发光），仅底缝允许极克制且快速熄灭的暗红余烬 |
| **`ground_decal`** | `Stylized/VFX_URP_Decal_GroundImpact.shader` | `VFXCore/URP Decal Ground Impact` | **既有保留** — URP 深度重建裂地焦坑贴花，服务 `dark_fantasy` 等重击地面交互 |
| **`heat_haze`** | `VFX_Distortion_HeatHaze.shader` | `VFXCore/Distortion Heat Haze` | **既有保留** — 高温空气折射热浪壳，服务 `dark_fantasy` 热浪震荡 |
| **`flow_dissolve` / `ribbon_trail`** | `VFX_Uber_FlowDissolve.shader` / `VFX_Ribbon_Trail.shader` | `VFXCore/Uber Flow Dissolve` / `Ribbon Trail` | **既有辅助** — 仅用于匹配风格的辅助闪核、漫画星芒、飞墨滴、余烬火星或速度拖尾，**严禁冒充水墨晕染、赛博 EMP 球波或暗黑体积燃烧主层** |
| **`ink_slash`** | `Stylized/VFX_Stylized_InkSlash.shader` | `VFXCore/Stylized Ink Slash` | **边界锁定** — **仅限 `melee_slash` 刀光挥砍品类**；**严禁用于任何 `ink_wash` 爆炸主体** |
| **`fresnel_shield` / `cyber_polar`** | `VFX_Mesh_FresnelShield.shader` / `Stylized/VFX_Stylized_CyberPolar.shader` | `VFXCore/Mesh Fresnel Shield` / `Stylized Cyber Polar` | **边界锁定** — 护盾/极坐标法阵专用；**严禁用于暗黑碎岩、严禁用于赛博浮空水晶塔** |

**v4 英雄贴图目录（`_asset_inbox/stylized-hero-textures/`，严格 1024×1024 Straight-Alpha RGBA，`BorderMax == 0`）**：
- **v4 新增 3 张核心贴图**：`style_ink_cloud_wash.png`（宣纸湿边晕染墨云）、`style_ink_wispy_smoke.png`（飘逸丝绸水墨烟缕）、`style_cyber_electric_arc.png`（赛博 EMP 高压折线电弧爆裂网）。
- **既有保留 5 张贴图**：`style_cel_comic_spikes.png`、`style_cel_burst_ring.png`、`style_ink_splatter_burst.png`、`style_cyber_hex_grid.png`、`style_ground_cracks_decal.png`（以及仅限刀光使用的 `style_ink_brush_slash.png`）。

---

## 2. 四大风格 × 6 表达方向《Style Contract Card》全集

> **阅读与执行规则**：以下 6 张卡片为 v4 阶段所有爆炸特效设计、Shader 参数调校、Prefab 搭建与视觉 QA 审图的**强制绑定契约**。每张卡片严格包含固定 4 栏，缺一不可。

---

### Card 1A：`anime_cel` / `volumetric_cel`（日式赛璐璐 — 3D 体积卡通火云簇流）

> **Style ID**：`anime_cel` | **Expression Mode**：`volumetric_cel` | **Schema `styleProfile`**：`anime_cel`  
> **品鉴盘定位**：槽位 `[Row 1, Col 1]` — 经典 3D 卡渲作画体积烟火标杆（保留 v3 正确方向并清除廉价全屏壁纸顿帧）。

#### 1) 真实对标游戏与视觉拆解
- **核心对标**：《塞尔达传说：风之杖》《Hi-Fi RUSH》《原神》《绝区零》。
- **肉眼拆解要点**：
  - 核心是一团**饱满、蓬松、高低错落的 3D 卡通火云簇**，表面呈干脆的 3 阶离散色块（明黄白热高光 → 饱和橙红中调 → 深紫褐暗面），外缘由粗细均匀的**极深墨紫/近黑卡通描边**牢牢锁住轮廓；
  - 爆发首拍干净利落地闪出一圈**局部漫画星芒尖刺与手绘冲击环**，绝不把整张屏幕糊成灰白放射壁纸；
  - 消散时并非模糊淡出，而是像动画原画一样用**大圆弧硬切破洞**一块块干脆吃掉云团。

#### 2) 美术表现与节奏设计
- **四拍节奏**：
  - `0.00 ~ 0.05s`（极短聚能内缩）：中心漫画星核由 `1.15 → 0.35` 急速蓄力压缩；
  - `0.05 ~ 0.11s`（干净局部漫画星芒闪爆）：爆出高对比局部 3D 漫画尖刺与扁平星芒环，**禁用全屏灰白壁纸覆层**；仅允许极短局部亮核闪光与轻度相机震动；
  - `0.06 ~ 0.32s`（弹性过冲定格）：3D 卡通火云簇在 `0.11s` 内从 `0.15` 骤然过冲到 `1.30` 再回弹稳住至 `1.04`，高空气阻力刹停出动画定格张力；
  - `0.32 ~ 1.45s`（大弧形硬切消散）：云簇边轻微上升边以锐利圆形破洞溶解（`dissolveSoftness <= 0.03`），收尾干净无灰泥拖尾。
- **物理与空间**：主云簇微负重力（`gravity = -0.30`）+ 强阻力（`drag = 3.2`）；漫画火星粒子速度拉伸（`stretchedLengthScale = 2.6`）沿球面放射弹射。
- **色彩与双光照可读性**：3 阶明度分层（`#FFF8DC` → `#FF5A1F` → `#33152A`）+ 粗黑外描边（`#120816`）；白昼靠不透明 Alpha 与粗黑描边极致锐利，暗室靠内层 HDR 亮黄爆核撑起层次。

#### 3) 严格匹配的工程实现（专职 Shader + 载体 + 贴图）
- **主云簇层**：
  - **专职 Shader**：`VFX_Stylized_CelExplosion.shader`（契约 `cel_mesh_explosion`）
  - **载体 Mesh**：`vfx_cel_cloud_cluster.obj`（中心主团）+ `vfx_cel_cloud_sphere.obj`（外围次级翻滚团，必须开启 `vertexDispAmp: 0.12~0.16` 打破规整圆球感）
  - **贴图**：`noise_fbm_cloud.png` / `noise_warped_flame.png` + `dissolve_organic_fire.png` + `lut_fire.png`
  - **核心参数**：`blendMode: alpha`, `cullMode: back`, `celBands: 3`, `bandSharpness: 0.94`, `outlineWidth: 0.055~0.070`, `dissolveSoftness: 0.025`
- **局部漫画星芒闪爆层（取代全屏壁纸）**：
  - **Shader**：`VFX_Stylized_CelExplosion.shader` 或 `VFX_Uber_FlowDissolve.shader`（锐利硬边阈值，严格局限于爆炸半径 `1.15x` 内）
  - **载体与贴图**：`vfx_cel_impact_spikes.obj`（3D 漫画尖刺星核）+ `vfx_polar_shock_disc.obj` / 水平 Quad 搭配 `style_cel_comic_spikes.png`、`style_cel_burst_ring.png`
- **辅助火星层**：`VFX_Uber_FlowDissolve.shader`（`stretched_billboard` + `mask_radial_sharp_core.png`，硬边菱形/星芒碎点）+ 可选短脉冲 `point_light`。

#### 4) 视觉一票否决红线（Visual Veto Redlines）
- **VETO-CEL-01**：出现**廉价全屏灰白放射壁纸式顿帧**、整屏发灰发脏或大面积粗糙放射线条盖住画幅 → **直接打回**。
- **VETO-CEL-02**：云团变成软糊半透明烟雾（`dissolveSoftness > 0.06`）、缺少清晰 3 阶色块与黑描边，或在白昼下发虚看不清轮廓 → **直接打回**。
- **VETO-CEL-03**：外围云球呈现明显光滑规整的“塑料圆珠/弹珠堆”，缺少卡通体积鼓泡与大弧形硬切破洞 → **直接打回**。

---

### Card 1B：`anime_cel` / `kinetic_comic`（日式赛璐璐 — 2D/3D 漫画平面冲击流）

> **Style ID**：`anime_cel` | **Expression Mode**：`kinetic_comic` | **Schema `styleProfile`**：`anime_cel`  
> **品鉴盘定位**：槽位 `[Row 1, Col 2]` — 《绝区零》/《Hi-Fi RUSH》式潮流平面漫画感爆裂方向，与 `volumetric_cel` 形成“3D 饱满火云 vs 2D/3D 凌厉漫画平面”同风格双路线对比。

#### 1) 真实对标游戏与视觉拆解
- **核心对标**：《绝区零（Zenless Zone Zero）》《Hi-Fi RUSH》《女神异闻录 5》《罪恶装备 -奋战-》。
- **肉眼拆解要点**：
  - 不再以圆润堆叠的 3D 体积球团为主角，而是以**极富平面构成张力的漫画几何冲击图形**抢占第一视觉：极速撑开的锯齿星芒环、凌厉的折线漫画闪电、扁平硬切色块烟片与局部放射速度线；
  - 配色更潮酷高饱和（电光黄/荧光橙/炽品红与极黑纯白强撞色），阴影块面像丝网印刷般干脆利落；
  - 整体观感像“漫画分镜的拟声爆发格直接炸进 3D 空间”，干净、轻盈、极具节奏爆发力。

#### 2) 美术表现与节奏设计
- **四拍节奏**：
  - `0.00 ~ 0.04s`（极速压缩点爆）：中心纯白+深黑套框十字星闪点瞬缩聚能；
  - `0.04 ~ 0.14s`（凌厉漫画星芒 + 折线闪电冲破）：极速星芒环（`0.09s` 瞬间撑到满半径）+ 多角度交叉折线漫画闪电（抽帧感跳变）+ 局部夸张速度线束齐发，**严格收束在爆炸核心区，绝不做全屏灰白壁纸**；
  - `0.10 ~ 0.36s`（扁平硬切烟片甩出）：环周甩出 6~10 片倾斜扁平硬切卡通烟片与菱形碎片，初速极快随后急刹定格；
  - `0.36 ~ 1.05s`（极简收束）：扁平烟片以硬边环切瞬间清空，总时长比 `volumetric_cel` 更干脆迅猛（约 `1.0~1.1s`）。
- **物理与空间**：极高初速 + 强阻尼急停（`drag = 4.5`, `gravity = -0.15`）；大量使用贴合视角或斜切空间的扁平面片与速度拉伸条，强化 2D/3D 混搭的潮酷平面设计感。
- **色彩与双光照可读性**：纯白高光（`#FFFFFF`）+ 霓虹黄/炽橙（`#FFE600` / `#FF3D2E`）+ 极深墨黑底衬/粗描边（`#0B0910`），白昼像高对比贴纸一样炸眼，暗室靠高 HDR 折线闪电与星芒环刺破黑底。

#### 3) 严格匹配的工程实现（专职 Shader + 载体 + 贴图）
- **极速星芒环 & 扁平硬切烟片层**：
  - **专职 Shader**：`VFX_Stylized_CelExplosion.shader`（契约 `cel_mesh_explosion`，用于扁平缩放压薄的硬切烟片，确保 2~3 阶纯平硬边+黑描边）+ `VFX_Uber_FlowDissolve.shader`（`blendMode: alpha`, `dissolveSoftness <= 0.02`, 极锐利硬边裁切）
  - **载体与贴图**：
    - 极速星芒环：`vfx_polar_shock_disc.obj` / 水平及仰角 Quad + `style_cel_burst_ring.png` + `style_cel_comic_spikes.png`
    - 折线漫画闪电：多倾角 Quad / `billboard_emitter` + `style_cyber_electric_arc.png`（配合硬边赛璐璐色盘与黑衬，形成漫画手绘感折线闪电，**不带赛博扫描线与 RGB 色散**）
    - 扁平硬切烟片：压扁非均匀缩放（如 `scaleY = 0.25~0.38`）的 `vfx_cel_cloud_sphere.obj` 或 `billboard_emitter` 搭配 `dissolve_organic_fire.png` 硬切
    - 局部夸张动态速度线：`stretched_billboard`（`stretchedLengthScale = 4.5~6.0`）+ `mask_radial_sharp_core.png` / `mask_trail_taper.png`，严格约束在爆炸半径 `1.3x` 空间内。

#### 4) 视觉一票否决红线（Visual Veto Redlines）
- **VETO-KCOMIC-01**：退化成圆滚滚的 3D 大云球堆，与 `volumetric_cel` 看不出表达方向区别 → **直接打回**。
- **VETO-KCOMIC-02**：出现廉价全屏灰白放射壁纸式顿帧，或速度线乱飞出展台边界糊满全屏 → **直接打回**。
- **VETO-KCOMIC-03**：折线闪电出现赛博扫描线/全息网格/模糊光晕，丧失干脆平面漫画质感 → **直接打回**。

---

### Card 2A：`ink_wash` / `wet_diffusion`（国风水墨 — 宣纸湿边晕染墨云流）

> **Style ID**：`ink_wash` | **Expression Mode**：`wet_diffusion` | **Schema `styleProfile`**：`ink_wash`  
> **品鉴盘定位**：槽位 `[Row 1, Col 3]` — 温润大气的东方水墨宣纸化开路线，彻底终结 v3“黑色塑料尖瓣 / 枯树枝”灾难。

#### 1) 真实对标游戏与视觉拆解
- **核心对标**：《永劫无间》水墨主题特效、《墨境》《大神（Okami）》《黑神话：悟空》水墨动画章节。
- **肉眼拆解要点**：
  - 仿佛一滴饱满浓墨落入湿润宣纸或清水之中，瞬间蓬松舒展、柔和晕开成**富有呼吸感的五色水墨云团**：中心焦墨深沉、中段浓重过渡、外缘淡清通透，且在晕散边缘自然沉积出一圈细腻的**湿边聚墨（Wet-Edge Darkening）**；
  - 地面同步荡开一圈**柔润的宣纸水墨晕圈**，绝不是生硬几何圆盘，更不会因软粒子被吃隐身；
  - 中心仅在爆发初拍透出一抹**极克制的朱砂红（或暖淡金）爆心**，转瞬即被翻涌的墨云柔和吞没，留白充沛、诗意空灵。

#### 2) 美术表现与节奏设计
- **四拍节奏**：
  - `0.00 ~ 0.06s`（凝墨入水）：中心一粒极小焦墨核与微弱朱砂心点聚能，画面高度克制留白；
  - `0.06 ~ 0.24s`（骤然晕开）：多层软晕水墨云团与丝绸墨烟缕向外舒展膨胀，地面宣纸晕圈同步铺开，朱砂爆心达到短暂峰值（占总视觉面积 `<= 12%`）；
  - `0.24 ~ 0.85s`（宣纸流体渗化与湿边沉积）：流场 UV 温和推开墨纹，内部逐渐化淡、外缘浮现细腻湿边聚墨与宣纸纤维肌理；
  - `0.85 ~ 1.75s`（烟云淡清散尽）：朱砂先退、淡墨后散，按有机宣纸纹理轻柔消融，不留硬边残片。
- **物理与空间**：主墨云微弱抬升（`gravity = -0.12`）+ 平滑渐进阻尼（`drag = 2.6`），如墨入水中“初疾后缓、轻盈悬浮”；伴随少量柔和旋卷的墨烟缕。
- **色彩与双光照可读性**：严格五色墨阶（焦墨 `#06080C` → 浓墨 `#1E232B` → 重墨 `#363E4A` → 淡墨 `#6B7582` → 清晕透明），点睛朱砂 `#D92B1E`（占比 `<= 12%`）；**白昼**宣纸晕染墨韵极致清透；**暗室**由专职 Shader 内置 `_DarkroomMistRimColor`（柔和冷白雾 `#B8C4D4`）仅在低密度外晕轻托出层次，**绝不画发光白铁丝**！

#### 3) 严格匹配的工程实现（专职 Shader + 载体 + 贴图）
- **核心墨云与墨烟层**：
  - **专职 Shader**：**必须绑定 `VFX_Stylized_InkDiffusion.shader`**（契约 `ink_diffusion`，`VFXCore/Stylized Ink Diffusion`）
  - **载体**：面向相机/多倾角交叉软片 `billboard_emitter`（Quad 粒子）+ 少量大半径柔和贴地平面（`y = 0.05~0.08m`）；**绝对禁用 `vfx_ink_splash_fan.obj` 与刚性硬弯片！**
  - **贴图**：
    - 主晕染云团：`style_ink_cloud_wash.png`（`_MainTex`）
    - 飘逸辅助墨缕：`style_ink_wispy_smoke.png`（`_MainTex`）
    - 流体渗化与宣纸纤维：`noise_curl_turbulence.png` / `distort_rg_turbulence.png`（`_FlowTex`）+ `noise_fbm_cloud.png`（`_PaperGrainTex`）
  - **核心参数**：`blendMode: alpha`, `ZWrite Off`, `Cull Off`，开启湿边聚墨（`_WetEdgeWidth`）与宣纸肌理（`_PaperGrainStrength`）；`_AccentColor` 克制朱砂并随 `Custom1.z` 快速衰减；`_DarkroomMistStrength` 柔和托底；**所有贴地墨晕层强制 `_USE_SOFT_PARTICLES = 0`**，防止深度淡出吃掉 Alpha！
- **克制朱砂爆心层**：短寿命（`0.05 ~ 0.30s`）柔和内核粒子，由 `VFX_Stylized_InkDiffusion.shader` 内置 `_AccentColor` 驱动或极小半径柔核点缀。

#### 4) 视觉一票否决红线（Visual Veto Redlines）
- **VETO-INK-01**：画面出现任何**刚性黑色塑料尖瓣、硬弯片、蜘蛛腿、枯树枝或杂草状细黑条** → **直接 0 分打回**。
- **VETO-INK-02**：暗室中出现**生硬发光白/金铁丝描边**，或墨云在暗室完全死黑消失成一团不可读黑洞 → **直接 0 分打回**。
- **VETO-INK-03**：贴地宣纸墨晕因软粒子深度淡出隐身，或使用刀光 Shader `VFX_Stylized_InkSlash.shader` 冒充爆炸主体 → **直接 0 分打回**。
- **VETO-INK-04**：朱砂/金光泛滥超过视觉面积 20%，或出现现代几何圆环/卡通粗黑描边/光滑塑料球感 → **直接打回**。

---

### Card 2B：`ink_wash` / `calligraphy_splash`（国风水墨 — 狂草泼墨飞白流）

> **Style ID**：`ink_wash` | **Expression Mode**：`calligraphy_splash` | **Schema `styleProfile`**：`ink_wash`  
> **品鉴盘定位**：槽位 `[Row 2, Col 1]` — 豪迈凌厉的狂草挥毫泼墨路线，与 `wet_diffusion` 形成“温润宣纸云晕 vs 狂草飞白泼墨”同风格双路线对比。

#### 1) 真实对标游戏与视觉拆解
- **核心对标**：《永劫无间》狂草大招爆发、《墨境》水墨破招、《大神》笔神一闪、《王者荣耀》水墨皮肤爆发。
- **肉眼拆解要点**：
  - 爆发如饱蘸浓墨的大号狼毫猛然甩拍在巨幅宣纸上：**主爆发为充满飞白裂隙与放射墨溅的非对称泼墨炸裂**，配以几缕随气浪翻卷的**飘逸丝绸墨烟带**和向四面八方高速甩出的**细密飞墨滴**；
  - 严格贯彻国画**“计白当黑”的留白构图**：至少保留 35%~45% 不对称负空间呼吸缺口，大块浓墨、丝绸烟缕与细小墨点疏密对比强烈；
  - 虽比 `wet_diffusion` 更凌厉迅疾，但本质仍是**水墨渗透与飞白墨迹**，绝无 3D 塑料弯片硬度！

#### 2) 美术表现与节奏设计
- **四拍节奏**：
  - `0.00 ~ 0.05s`（落笔蓄锋）：极静留白，中心一滴浓墨凝滞；
  - `0.05 ~ 0.18s`（骤然泼墨挥甩）：`style_ink_splatter_burst.png` 多角度非对称骤然张开，高速细密飞墨滴呈放射状甩射而出，伴随一闪即逝的极克制朱砂/鎏金落款式爆点；
  - `0.15 ~ 0.65s`（丝绸墨烟翻卷与飞白渗化）：`style_ink_wispy_smoke.png` 丝绸烟缕沿切向轻盈飘散翻卷，泼墨边缘在 `InkDiffusion` 湿边算法下缓慢渗化拉丝；
  - `0.65 ~ 1.50s`（收笔留韵）：飞墨滴先沉落隐去，泼墨与丝绸墨烟按宣纸纤维逐段化清。
- **物理与空间**：泼墨主片高初速展开后强阻尼急停（`drag = 3.8`, `gravity = 0.05`）；丝绸墨烟缕轻盈盘旋上升（`gravity = -0.18`, 轻微角速度）；细密飞墨滴带真实墨汁下坠重力（`gravity = 0.75`, `stretchedLengthScale = 2.8`）。
- **色彩与双光照可读性**：浓焦墨（`#06080C` / `#161B22`）与飞白疏密为主调，辅以淡青墨烟（`#5B6573`）与 `<= 10%` 极克制朱砂印泥红（`#E02E20`）；暗室同样依靠 `InkDiffusion` 的柔和冷雾轮廓托出泼墨层次，零发光铁丝。

#### 3) 严格匹配的工程实现（专职 Shader + 载体 + 贴图）
- **狂草泼墨主体与丝绸烟缕层**：
  - **专职 Shader**：**必须绑定 `VFX_Stylized_InkDiffusion.shader`**（契约 `ink_diffusion`）
  - **载体**：非对称交叉倾角 Quad 面片 + 贴地泼墨平面（`_USE_SOFT_PARTICLES = 0`）；**严禁使用 `vfx_ink_splash_fan.obj`、`vfx_ink_brush_wave.obj` 或 `VFX_Stylized_InkSlash.shader`！**
  - **贴图**：
    - 主泼墨飞白爆裂：`style_ink_splatter_burst.png`（配合较大 `_PaperGrainStrength` 与适中湿边聚墨，呈现枯湿兼备的泼墨飞白）
    - 飘逸丝绸墨烟：`style_ink_wispy_smoke.png`（`_FlowTex` 驱动 S 形轻盈流动）
    - 渗化流场：`noise_curl_turbulence.png` + `noise_streak_vertical.png`（适度飞白纹理调制）
- **高速细密飞墨滴层**：`VFX_Stylized_InkDiffusion.shader` 或 `VFX_Uber_FlowDissolve.shader`（`stretched_billboard` + `mask_radial_sharp_core.png`，焦墨暗实色 + 暗室微雾边，大小悬殊、成簇疏密飞溅）。

#### 4) 视觉一票否决红线（Visual Veto Redlines）
- **VETO-CALLIG-01**：再次出现刚性 3D 黑弯片、尖刺塑料瓣、枯树枝/蜘蛛腿或套用 `InkSlash` 挖空成的细黑铁丝 → **直接 0 分打回**。
- **VETO-CALLIG-02**：泼墨贴满全屏变成死黑一团，丧失国画“计白当黑”留白疏密与丝绸墨烟流动韵律 → **直接打回**。
- **VETO-CALLIG-03**：与 `wet_diffusion` 雷同（全是软绵绵圆云而缺乏狂草泼墨飞白张力与高速飞墨滴） → **直接打回**。

---

### Card 3：`cyber_glitch` / `emp_shockwave`（硬核赛博 EMP — 电磁脉冲电弧故障流）

> **Style ID**：`cyber_glitch` | **Expression Mode**：`emp_shockwave` | **Schema `styleProfile`**：`cyber_glitch`  
> **品鉴盘定位**：槽位 `[Row 2, Col 2]` — 极致凌厉的现代战术射击 / 赛博动作游戏 EMP 电磁脉冲爆炸，彻底终结 v3“浮空水晶塔配绿砖”灾难。

#### 1) 真实对标游戏与视觉拆解
- **核心对标**：《无畏契约（VALORANT）》KAY/O 零点抑制与霓虹电爆、《赛博朋克 2077》电磁脉冲手雷、《绝区零》电属性感电爆裂。
- **肉眼拆解要点**：
  - 真正的赛博 EMP 爆炸绝不是原地转圈的科幻水晶雕塑，而是一次**极速扩张、令人神经一震的电磁能量释放**：
  - **光滑透明的空间折射 EMP 半球脉冲波**在 `0.22s` 内极速向外轰然撑开并伴随信号过载碎裂，边缘泛出锋利的电青/亮白等离子高光与若隐若现的六边形力场纹路，球壳内部保持通透折射而非实心塑料球；
  - 中心同时迸射出**高密度、极锐利的折线高压电弧网**，叠加在空间中以 `16fps` 数码顿挫节奏高频闪现/撕裂的**超薄扁平 RGB 色散故障切片条**；
  - 地面瞬发扩散一道锐利的**六边形科技干扰脉冲圈**，随后所有电子元素按数字抽帧瞬间熄灭清场，干脆冷峻、零拖泥带水。

#### 2) 美术表现与节奏设计
- **四拍节奏**：
  - `0.00 ~ 0.04s`（电磁奇点闪压）：中心电白高能点瞬闪，地面六边形干扰脉冲瞬间点亮；
  - `0.04 ~ 0.26s`（`0.22s` 极速 EMP 半球波扩张 + 高压电弧爆裂）：光滑折射 EMP 半球波从 `0.15 → 1.25` 极速撑开并过载碎裂；密集折线电弧网以 `16fps` 阶梯跳变闪烁抽打；
  - `0.08 ~ 0.48s`（超薄 RGB 故障切片高频撕裂）：水平扁平薄条带在三维空间中按阶梯时钟瞬移错位、RGB 三通道青/品红/白分离闪烁，严格零重力；
  - `0.48 ~ 0.95s`（数字断电式干脆截断）：无慢吞吞烟雾渐隐，脉冲波、电弧与故障条按方波帧快速闪烁两拍后彻底断电消失（总时长紧致犀利）。
- **物理与空间**：严格**零重力（`gravity = 0.0`）**；EMP 半球波初速极爆发、无漂浮实体方块；所有故障切片必须为**超薄二维扁平条带**（长宽比 `>= 6:1`，厚度趋近于 0），绝不做厚重积木块！
- **色彩与双光照可读性**：核心高纯度电白（`#E8FFFF`）+ 高压电青（`#00E5FF`）+ 色散撕裂品红（`#FF2A85`）+ 专职 Shader 内置深海电蓝暗衬（`_DarkCoreTint: #061428`），确保白昼天空下折线电弧、脉冲壳边缘与故障切条依然刀锋般清晰，暗室中通透冷冽且绝无灰雾洗屏。

#### 3) 严格匹配的工程实现（专职 Shader + 载体 + 贴图）
- **EMP 透明折射半球波层**：
  - **专职 Shader**：**必须绑定 `VFX_Stylized_CyberEMP.shader`**（契约 `cyber_emp`，`VFXCore/Stylized Cyber EMP`），**开启 `_USE_SCREEN_REFRACT`**
  - **载体**：光滑无缝球壳/半球壳（如程序化标准光滑半球/球体 Mesh，**严禁使用 `vfx_cyber_octa_cage.obj`、`vfx_cyber_laser_beam.obj`、`vfx_cyber_voxel_shard.obj`！**）
  - **贴图**：`style_cyber_hex_grid.png`（`_HexTex`，仅在波峰边缘闪现）+ `noise_voronoi_cells.png`（碎裂溶解遮罩）
  - **核心参数**：`_GlitchStepFps: 16.0`, `_RimPower: 2.8~3.6`（确保中心高度通透折射、边缘电光锐利，绝不变成实心青色球！），`_ChromaticOffset: 0.014~0.022`, `_GlitchSliceCount: 18~28`
- **密集高压折线电弧层**：
  - **专职 Shader**：`VFX_Stylized_CyberEMP.shader`（关闭屏幕折射、开启 RGB 色散与 `16fps` 阶梯故障跳变，保留适度 `_DarkCoreOpacity` 保障白昼清晰）
  - **载体与贴图**：多角度立体交叉 Quad / `billboard_emitter` + **`style_cyber_electric_arc.png`**
- **超薄扁平高频 RGB 故障切片层**：
  - **专职 Shader**：`VFX_Stylized_CyberEMP.shader`（高 `_GlitchStrength` + 强 RGB 三通道错位 + 方波闪断）
  - **载体与贴图**：超薄细长扁平 Quad 条带（非 3D 厚立方体！）+ `noise_streak_vertical.png` / `mask_trail_taper.png`
- **地面瞬发六边形干扰脉冲层**：
  - **专职 Shader**：`VFX_Stylized_CyberEMP.shader`（贴地 `y = 0.05m`，**无软粒子裁切**）
  - **载体与贴图**：水平平面 Quad / `vfx_polar_shock_disc.obj` + `style_cyber_hex_grid.png` + `mask_shockwave_ring.png`。

#### 4) 视觉一票否决红线（Visual Veto Redlines）
- **VETO-CYBER-01**：画面出现**浮空八面体水晶塔、垂直立柱机关塔或漂浮的立体绿/青积木厚砖块** → **直接 0 分打回**。
- **VETO-CYBER-02**：EMP 脉冲波渲染成不透明/半实心青色塑料球，缺少透明空间折射感与锐利高压折线电弧 → **直接 0 分打回**。
- **VETO-CYBER-03**：暗室顿帧或全局叠加出现全屏发灰发脏雾幕，或混入有机火焰云烟/自然下坠碎石 → **直接 0 分打回**。

---

### Card 4：`dark_fantasy` / `blackbody_combustion`（暗黑魔幻写实 — 外暗内明黑体燃烧浓烟流）

> **Style ID**：`dark_fantasy` | **Expression Mode**：`blackbody_combustion` | **Schema `styleProfile`**：`stylized_pbr`（`metadata.designMetadata.targetStyle: "dark_fantasy"`）  
> **品鉴盘定位**：槽位 `[Row 2, Col 3]` — 史诗级暗黑 ARPG 写实厚重燃烧爆炸，彻底终结 v3“塑料锯齿灯罩碗 + 发红橡皮泥碎石”灾难。

#### 1) 真实对标游戏与视觉拆解
- **核心对标**：《暗黑破坏神 4（Diablo IV）》《艾尔登法环（Elden Ring）》《黑神话：悟空》。
- **肉眼拆解要点**：
  - 暗黑魔幻写实爆炸的灵魂不是花哨几何壳，而是**“外暗内明”的真实体积燃烧物理**：外层是翻滚厚重、受光立体、带有明显明暗卷曲体积感的**深炭黑/焦灰浓烟**，牢牢裹住内腔从裂隙间透射而出的**黑体辐射炽热火核**（白热 → 熔岩橙红 → 暗血红余烬 → 被黑烟彻底吞没）；
  - 砸地瞬间在地面炸裂出真实贴合地形的**深度裂地焦坑 Decal**，热浪壳扭曲背景空气产生滚烫震荡实感；
  - 抛射而出的碎石是**低饱和哑光深黑玄武岩块**，沉重受重力砸落弹跳，表面干燥粗糙、**零卡通描边、零护盾发光边框**；漫天余烬火星借热对流缓慢旋升飘散。

#### 2) 美术表现与节奏设计
- **四拍节奏**：
  - `0.00 ~ 0.14s`（沉重砸地起爆）：地面深度裂坑 Decal 瞬间炸亮至炽橙白热，中心内外嵌套火烟球猛烈鼓涨，点光源强力照亮周边地面，**严禁任何漫画/赛博式全屏闪屏**；
  - `0.10 ~ 0.55s`（外暗内明体积翻滚 + 空气热浪 + 重力抛石）：外层厚重焦烟持续翻滚抬升并产生立体明暗转折，火核从浓烟内部裂缝透出高热橙红光；热浪壳向外扩张折射背景；哑光玄武岩碎石按强正重力抛物线高抛坠地；
  - `0.55 ~ 1.25s`（真实黑体冷却）：温度场 `coolProgress` 推进，白热收缩→炽橙转暗血红→最终完全冷却为厚重翻涌的黑灰焦烟；
  - `1.25 ~ 2.00s`（焦坑余温与余烬漫天）：地裂焦坑缓慢冷却变暗，细密炙热余烬借热升腾缓慢飘散。
- **物理与空间**：
  - 主体积燃烧烟火：微升热浮力（`gravity = -0.26`）+ 沉稳阻尼（`drag = 1.7`）+ 缓慢翻滚角速度，体量扎实不发飘；
  - 哑光玄武岩碎石：**强正重力（`gravity = +2.8`）** + 高爆发初速 + 真实三维翻滚（`angularVelocity = [-340, 340]`）；
  - 漫天余烬火星：热对流上升（`gravity = -0.50`）+ Curl 湍流缓慢飘荡（`noiseStrength = 0.85`）。
- **色彩与双光照可读性**：严格真实黑体温度阶（白热 `#FFF2CC` → 熔岩炽橙 `#FF4B08` → 血红余烬 `#6E0C04`）嵌套于低明度受光炭烟（亮部 `#3A3330` → 暗部 `#0D0B0B`）与深黑玄武岩（`#1E1B1A` / `#090808`）中；白昼下靠厚重黑烟与焦黑地坑建立极具压迫感的暗部体量，暗室下靠专职 Shader 内置影棚三维兜底光照亮浓烟体积转折，结合内腔黑体火核与地裂熔岩形成电影级层次。

#### 3) 严格匹配的工程实现（专职 Shader + 载体 + 贴图）
- **内外嵌套翻滚黑烟火球层**：
  - **专职 Shader**：**必须绑定 `VFX_Stylized_VolumetricCombustion.shader`**（契约 `volumetric_combustion`，`VFXCore/Stylized Volumetric Combustion`）
  - **载体**：内外双层嵌套结构——内腔火核与外层翻滚黑烟均使用带伪球法线（`_USE_BILLBOARD_SPHERE_NORMAL`）的软体积粒子 Billboard 或带顶点湍流鼓泡（`_USE_VERTEX_DISP`）的有机球体簇；**严禁使用 `vfx_fantasy_blast_crown.obj` 塑料锯齿皇冠碗！**
  - **贴图**：`noise_warped_flame.png` + `noise_fbm_cloud.png` + `noise_curl_turbulence.png` + `dissolve_organic_fire.png`
  - **核心参数**：`blendMode: alpha`, `ZWrite Off`，无任何卡通黑描边；通过 `Custom1.x` 驱动 `coolProgress` 从 `0.0 → 1.0` 完成白热→橙红→血红→黑灰浓烟的黑体冷却全过程；必须启用影棚安全兜底光照防暗室死黑。
- **真实重力哑光玄武岩碎石层**：
  - **专职 Shader**：**必须绑定 `VFX_Stylized_DarkRockLit.shader`**（契约 `dark_rock_lit`，`VFXCore/Stylized Dark Rock Lit`），`Opaque`, `ZWrite On`, `Cull Back`；**严禁套用 `VFX_Mesh_FresnelShield.shader`！**
  - **载体与贴图**：`vfx_shattered_rock_chunk.obj` + `noise_fbm_cloud.png`（岩石粗糙凹凸明暗调制）；`_EmberAmount` 仅限底面缝隙极克制微红且随 `Custom1.x` 在 `0.35s` 内冷却熄灭。
- **URP 深度裂地焦坑层**：`VFX_URP_Decal_GroundImpact.shader`（契约 `ground_decal`，`decal_projector`）+ `style_ground_cracks_decal.png` + `noise_voronoi_cracks.png`（熔岩偏炽橙红，严控在展台边界圈内）。
- **高温空气热浪折射层**：`VFX_Distortion_HeatHaze.shader`（契约 `heat_haze`，`distortion_shell`）+ `distort_rg_turbulence.png` + `mask_radial_soft_glow.png`。
- **漫天慢飘余烬火星与点光源**：`VFX_Uber_FlowDissolve.shader`（`billboard_emitter` + `mask_radial_sharp_core.png` + `lut_fire.png`）+ 瞬态衰减 `point_light`。

#### 4) 视觉一票否决红线（Visual Veto Redlines）
- **VETO-DARK-01**：画面出现**空心线框碗、锯齿塑料灯罩碗（`vfx_fantasy_blast_crown`）或单层漂浮亮橙火焰片** → **直接 0 分打回**。
- **VETO-DARK-02**：碎石块出现护盾发光边框、通体发红发亮像**“红色橡皮泥 / 发光塑料块”**，或缺少真实重力下坠感 → **直接 0 分打回**。
- **VETO-DARK-03**：**缺少外层厚重受光黑灰浓烟压暗**（只剩亮黄/亮橙一团像普通火球），或浓烟在暗室中死黑一团完全看不出立体翻滚体积 → **直接 0 分打回**。
- **VETO-DARK-04**：出现漫画粗黑描边、3 阶卡通色块或全屏黑白闪屏 → **直接打回**。

---

### 2.5 非爆炸品类边界说明（如 `melee_slash` 刀光）

为避免工程窗口混淆品类职责，明确以下跨品类边界：
- `VFX_Stylized_InkSlash.shader` 与 `vfx_ink_swept_ribbon.obj`、`style_ink_brush_slash.png` **仅用于 `melee_slash`（国风水墨刀光挥砍）**，严禁复用到任何 `ink_wash` 爆炸表达式中；
- `VFX_Mesh_FresnelShield.shader` 与 `VFX_Stylized_CyberPolar.shader` **仅用于能量护盾、持续法阵（`aura_field` / `shield`）与极坐标扫描特效**，严禁借用到 `dark_fantasy` 碎石或 `cyber_glitch` EMP 主体爆炸中。

---

## 3. 6 方向「爆炸视觉品鉴盘（Visual Tasting Board）」与差异总表

为了支持业务方（Tony）在同一风格下直观比较不同表达方向，v4 统一采用 **3×2 视觉品鉴盘** 作为标准交付验收视图：
- **白昼动态品鉴盘**：`TASTING_v4_6directions_daylight_3x2.gif`（含对应高潮帧静态拼图）
- **暗室动态品鉴盘**：`TASTING_v4_6directions_dark_3x2.gif`（含对应高潮帧静态拼图）
- **排布顺序（3 列 × 2 行）**：
  - Row 1：`[1A] anime_cel / volumetric_cel` | `[1B] anime_cel / kinetic_comic` | `[2A] ink_wash / wet_diffusion`
  - Row 2：`[2B] ink_wash / calligraphy_splash` | `[3] cyber_glitch / emp_shockwave` | `[4] dark_fantasy / blackbody_combustion`

| 槽位 | `targetStyle` / `expressionMode` | 真实对标游戏 | 主视觉造型语言 | 绑定专职 Shader | 核心标志性贴图 | 标志性节奏与物理签名 | 头号一票否决红线 |
| :-: | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **1A** | `anime_cel`<br>`volumetric_cel` | 《风之杖》《Hi-Fi RUSH》《原神》 | 3D 体积卡通火云簇 + 黑描边 + 局部星芒 | `VFX_Stylized_CelExplosion` | `style_cel_comic_spikes`<br>`style_cel_burst_ring` | 极短内缩 → 过冲定格 → 大弧形硬切破洞 | 全屏灰白壁纸顿帧 / 软糊烟雾 |
| **1B** | `anime_cel`<br>`kinetic_comic` | 《绝区零》《Hi-Fi RUSH》 | 极速星芒环 + 折线漫画闪电 + 扁平硬切烟片 | `VFX_Stylized_CelExplosion`<br>`VFX_Uber_FlowDissolve` | `style_cel_burst_ring`<br>`style_cyber_electric_arc` | 极迅猛平面冲击 + 夸张局部速度线 + 瞬时清空 | 退化成圆球烟堆 / 全屏乱飞速度线 |
| **2A** | `ink_wash`<br>`wet_diffusion` | 《永劫无间》《墨境》《黑神话》 | 宣纸湿边晕染墨云 + 柔和地晕 + 克制朱砂心 | **`VFX_Stylized_InkDiffusion`** | **`style_ink_cloud_wash`**<br>**`style_ink_wispy_smoke`** | 凝墨入水 → 流体湿边晕开 → 淡清化散 | 塑料尖瓣 / 蜘蛛腿 / 发光铁丝 / 地晕隐身 |
| **2B** | `ink_wash`<br>`calligraphy_splash` | 《永劫无间》《墨境》《大神》 | 狂草泼墨飞白 + 丝绸墨烟缕 + 高速细飞墨滴 | **`VFX_Stylized_InkDiffusion`** | `style_ink_splatter_burst`<br>**`style_ink_wispy_smoke`** | 落笔骤泼 → 飞墨甩射 + 烟缕翻卷 → 计白当黑留韵 | 刚性黑弯片 / `InkSlash` 挖空细丝 / 无留白 |
| **3** | `cyber_glitch`<br>`emp_shockwave` | 《无畏契约》KAY/O《2077》EMP | `0.22s` 透明折射 EMP 半球波 + 高压电弧 + 超薄 RGB 切条 | **`VFX_Stylized_CyberEMP`** | **`style_cyber_electric_arc`**<br>`style_cyber_hex_grid` | 零重力极速脉冲碎裂 + `16fps` 方波抽帧断电 | 浮空水晶塔 / 竖柱 / 绿积木厚砖 / 实心青球 |
| **4** | `dark_fantasy`<br>`blackbody_combustion` | 《暗黑 4》《艾尔登法环》《黑神话》 | 外暗受光黑灰浓烟裹内白热黑体火核 + 地裂 + 哑光碎岩 | **`VFX_Stylized_VolumetricCombustion`**<br>**`VFX_Stylized_DarkRockLit`**<br>`GroundImpact` / `HeatHaze` | `style_ground_cracks_decal`<br>`noise_warped_flame`<br>`noise_fbm_cloud` | 重击砸地 → 外黑内热翻滚冷却 + 强重力落石 + 漫天余烬 | 空心塑料灯罩碗 / 发红橡皮泥碎石 / 缺黑烟压暗 |

---

## 4. v4 工程与视觉门禁规范（告别伪指标，回归真实美术验收）

自 v4.0 起，所有自动化校验脚本（如 `tools/vfxpkg/test_style_director.py`）与人工/AI QA 审图流程统一切换为以下 **4 条实质门禁**：

1. **Style Contract 白名单与禁令门禁（替代 `Mesh Jaccard = 0.000`）**：
   - **废除**不同风格间 `Mesh Jaccard < 0.25 / == 0.000` 的机械约束；
   - **强制检查**：
     - `ink_wash` 爆炸包中 `vfx_ink_splash_fan`、`vfx_ink_brush_wave`、`ink_slash` 引用率必须严格为 **0%**，且主层必须绑定 `ink_diffusion`；
     - `cyber_glitch` 爆炸包中 `vfx_cyber_octa_cage`、`vfx_cyber_laser_beam`、`vfx_cyber_voxel_shard`、`fresnel_shield` 引用率必须严格为 **0%**，主层必须绑定 `cyber_emp`，全粒子层 `gravity == 0.0`；
     - `dark_fantasy` 爆炸包中 `vfx_fantasy_blast_crown`、`fresnel_shield` 引用率必须严格为 **0%**，主燃烧层必须绑定 `volumetric_combustion`，碎岩层必须绑定 `dark_rock_lit` 且 `gravity > 1.5`，必须包含 `ground_decal` 与 `heat_haze`；
     - 若工程执行中发现某项设计意图缺少对应的专职 Shader 能力，**严禁拿旧 Shader 硬凑，必须上报阻塞并先立项补 Shader**。
2. **渲染安全与双光照门禁**：
   - 所有贴地层（宣纸晕圈、地裂焦坑、六边形干扰地脉）必须显式关闭软粒子深度淡出（`useSoftParticles = false`），防止贴地隐身；
   - 全部 4 个专职 Shader 必须验证 `SRP Batcher: compatible` 且具备白昼高对比护航 + 暗室影棚安全兜底光照。
3. **跨引擎协议静态门禁**：
   - 所有生成的 `.vfxbundle` 仍需 100% 通过 `tools/vfxpkg/bundle_validator.py`（**0 Errors, 0 Warnings**）。
4. **Visual Veto First 视觉审图门禁（最高裁决权）**：
   - 严格执行 [docs/VFX_PROMPT_CONTRACT_V4.md](VFX_PROMPT_CONTRACT_V4.md) 的一票否决制审图协议：**任何视觉一票否决红线一旦命中，即使全部工程静态校验满分，视觉签放也一律判定 0 分打回**。
