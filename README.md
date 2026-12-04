# Image to Smart — Unity 6 无序列帧多风格 VFX 与跨引擎 OpenVFX 工作流 (v3)

面向 **Unity 6 (`6000.3.24f1`) + URP 17** 的 **无序列帧（Flipbook-Free）多风格实时特效与跨引擎 OpenVFX 内容设计管线**：以 **Layer 1 语义设计意图（`vfx_intent.v1.json`）→ 风格设计导演（Style Design Director）→ Layer 2 跨引擎 `.vfxbundle`（14 种异形 3D Mesh + 单张无缝/主视觉贴图 + 语义化 Shader Contract）→ Unity 6 纯声明式编译** 为核心，真正做到 **风格化从零结构重设计（而非浅层换色换皮）**、零序列帧依赖、明暗双环境可读、跨项目 UPM 本地复用、资产与代码严格分离。

> **当前里程碑（v3 内容设计层「1 爆炸 → 4 真风格重设计」签放完成）**：
> - **Page 4（13~16，v3 真 4 风格内容重设计）**：同一份 `intent_burst_explosion.json` 经 `style_director.py` 重构拓扑（Mesh Jaccard = `0.000`）并由 `OpenVfxBundleCompiler` 100% 纯声明式编译出 `AnimeCel`（`9.1`）/ `InkWash`（`8.6`）/ `CyberGlitch`（`9.1`）/ `DarkFantasy`（`9.3`），通过独立二轮视觉终审（**设计均分 `9.23/10`、综合均分 `9.03/10` PASS**，反换皮剪影与展厅呈现 `9.2/10`），落地 **10 枚 20fps 高清对比 GIF** 与 **去色纯剪影反换皮验收图**；
> - **Page 3（9~12，v2 现代多风格与次时代）**：4 套现代多风格特效 + 同配方 OpenVFX 3 风格 live 换皮通过独立二轮商业签放（**主体 4 套均分 `8.48/10`，综合 5 项均分 `8.54/10`**），落地 **3 档亮暗环境画廊**、`VfxImpactFrameDriver`、`VfxGroundDecalDriver`、OpenVFX v1 规范/校验器/Unity 6 双向编译器及 **12 枚 v2 20fps 高清 GIF**；
> - **Page 1 & Page 2（1~8，v1 经典无序列帧核心）**：全 8 套经典无序列帧商业级 VFX（+ `FX_U6_Fireball_IceMod` LUT 换色与冰晶脉冲尖刺变体）通过独立视觉 QA 签放（二轮均分 **`8.56/10`**，`8.2~8.9/10`）、EditMode 单元测试 `14/14` 全绿、**13 枚 20fps 动态 GIF** 落地。

---

## 一、v3 内容设计层：两层跨引擎风格化架构（真正重设计，告别浅层换皮）

### 1. 核心理念升级：Layer 1 语义意图 → Style Design Director → Layer 2 配方包 → Unity 6 纯声明式编译

传统的“同骨架换色换皮”只能改变色盘或贴图，无法改变体积剪影、物理重力、顿帧节奏与负空间法则——一颗圆球云团无论怎么调色，在赛博或水墨里依然只是染了色的卡通云球。

OpenVFX v3 正式确立 **两层跨引擎内容设计架构**，将 **玩法/节奏语义** 与 **美术风格造型语法** 彻底解耦：

```text
Layer 1: 语义设计意图 (vfx_intent.v1.json)
  └─ 仅描述玩法与叙事约束：archetype、半径/高度、时长、峰值时刻、节奏节拍、攻击性、元素倾向与亮暗环境
          │
          ▼  tools/vfxpkg/style_director.py (遵循 docs/VFX_STYLE_DESIGN_GRAMMAR.md 6 大设计轴)
             ├─ 1. 剪影与几何拓扑   2. 节奏节拍与顿帧   3. 运动物理与空间仿真
             └─ 4. Shader 契约架构  5. 贴图与纹理语言   6. 色彩、反差与负空间
          │
          ▼
Layer 2: 风格原生跨引擎配方包 (<effect>.vfxbundle/vfx_spec.v1.json)
  └─ 4 套风格产出 4 份结构拓扑完全不同的标准 OpenVFX v1.0 资产包
     • 硬性反换皮断言：两两 Mesh Jaccard = 0.000（0% 几何原型重叠）
     • 8/8 真实资产 bundle 通过 bundle_validator.py（0 Errors, 0 Warnings）
          │
          ▼  packages/com.local.vfx-core/Editor/OpenVfx/OpenVfxBundleCompiler.cs
Unity 6 纯声明式自动装配（100% 驱动自 vfx_spec.v1.json，零手工拼装）
  └─ 支持 startDelay 节拍、重力/急刹阻力 (drag)、速度拉伸/水平贴地渲染、
     UPM VfxGroundDecalDriver 裂地贴花驱动、VfxImpactFrameDriver 多风格顿帧驱动自动装配
```

#### 同一份 `intent_burst_explosion.json` 的 4 种真风格重设计对照（Mesh Jaccard = `0.000`）

| 风格 | 二轮终审（设计 / 综合） | 核心几何拓扑（零重叠） | 物理与节奏语法 | Impact Frame 顿帧 |
| :--- | :---: | :--- | :--- | :--- |
| **13. `AnimeCel`（日漫赛璐璐）** | `9.3` / **`9.1`** | 3D 漫画尖刺星核 + 粗黑描边硬边云簇 + 双层星芒冲击环 | 极速内缩蓄力 → 弹性过冲膨胀 + 微负浮力强阻力急刹 + 硬切圆弧溶解 | `InvertedMonoFlash`（黑白反相速度线） |
| **14. `InkWash`（国风水墨写意）** | `8.9` / **`8.6`** | **0% 圆球云团**：12 片阔笔浓墨巨扇 + 贴地旋扫毛笔墨浪 + 宣纸水墨晕染 + 单笔朱砂破局 | 凝墨蓄势 → 挥毫横扫甩开 → 宣纸横向慢晕染与枯笔飞白拉丝渐隐 | `WhiteInkFlash`（宣纸留白集中线） |
| **15. `CyberGlitch`（硬核赛博数据崩解）** | `9.3` / **`9.1`** | **0% 圆球云团**：双层反旋八面体棱镜笼 + 垂直品红激光柱 + 六边形扫描环 + 悬停体素碎片 | **严格零重力 (`gravity = 0`)** + 离散悬停锁死 + 方波故障脉冲与 RGB 色散 | `ChromaticTintFlash`（青/品红错位射线） |
| **16. `DarkFantasy`（暗黑魔幻厚重爆炸）** | `9.4` / **`9.3`** | 碗状撕裂火焰皇冠 + 深度重建熔岩裂地 Decal（`VfxGroundDecalDriver`）+ 3D 焦黑玄武岩落石 + 热浪畸变 | 强重力真实弹道抛物线（`gravity = 2.6`）+ 厚重灰烟升腾 + 熔岩地裂余烬冷却 | `None`（纯物理冲击与熔岩反差） |

---

### 2. v3 新增规范、工具与 14 种异形网格索引

- **风格内容设计语法总规范**：[`docs/VFX_STYLE_DESIGN_GRAMMAR.md`](docs/VFX_STYLE_DESIGN_GRAMMAR.md)（定义 6 大设计轴、4 大风格正交语法与反模式红线）
- **Layer 1 意图 Schema**：[`docs/schemas/vfx_intent.v1.schema.json`](docs/schemas/vfx_intent.v1.schema.json)
- **风格设计导演（Style Design Director）**：[`tools/vfxpkg/style_director.py`](tools/vfxpkg/style_director.py)（按目标风格调用独立拓扑构建器，输出标准 `.vfxbundle` 与 `design_rationale.md`）
- **反换皮与端到端回归测试**：[`tools/vfxpkg/test_style_director.py`](tools/vfxpkg/test_style_director.py)（校验 2 类意图 × 4 种风格 = 8 份真实资产包 0 Errors / 0 Warnings、全部 12 组两两 Mesh Jaccard = `0.000`、物理/Shader/顿帧差异化与参数缩放）
- **Layer 1 意图样例**：[`tools/vfxpkg/examples/`](tools/vfxpkg/examples/)（`intent_burst_explosion.json`、`intent_melee_slash.json`）
- **异形 3D 网格生成器（已升级至 14 种风格专用 `.obj` + `.glb`）**：[`tools/vfxpkg/mesh_sculptor.py`](tools/vfxpkg/mesh_sculptor.py)（在 v2 6 种基础异形网格上新增赛博八面体棱镜笼/体素碎块/激光柱/六边形环、水墨泼墨巨扇/毛笔墨浪、日漫星芒尖刺、魔幻火焰皇冠共 **14 种** 确定性网格，配合 [`tools/vfxpkg/self_test.py`](tools/vfxpkg/self_test.py) 全量几何与双向校验）
- **Unity 6 纯声明式编译器升级**：[`packages/com.local.vfx-core/Editor/OpenVfx/OpenVfxBundleCompiler.cs`](packages/com.local.vfx-core/Editor/OpenVfx/OpenVfxBundleCompiler.cs) & [`OpenVfxSpecModel.cs`](packages/com.local.vfx-core/Editor/OpenVfx/OpenVfxSpecModel.cs)（支持 `startDelay`、重力与急刹阻力、拉伸/水平渲染模式，并自动装配 UPM [`VfxGroundDecalDriver.cs`](packages/com.local.vfx-core/Runtime/Impact/VfxGroundDecalDriver.cs) 与 [`VfxImpactFrameDriver.cs`](packages/com.local.vfx-core/Runtime/Impact/VfxImpactFrameDriver.cs)）

---

### 3. v3 实机成果导览（10 枚 20fps 高清动态 GIF + 去色纯剪影反换皮测试）

#### 旗舰对比 GIF 与单风格双环境 GIF（`vfx-lab-u6/Reports/showcase_gifs_v3/`，共 10 枚 + `gif_manifest_v3.json`）

全部 10 枚动态预览均采用锁定同机位与精确同步时间轴（32 帧 @ 20fps = `1.60s`、`F02 t=0.10s` 同帧实录三风格 Impact Frame 顿帧跃迁），经 `tools/gifgen` 256 色 Oklab 感知调色板编码，零坏帧、零截断：

| 文件名 | 类型 / 规格 | 内容说明 |
| :--- | :---: | :--- |
| **`COMPARE_true_4styles_explosion_daylight.gif`** | **★ 旗舰 2×2（849×903 @ 20fps）** | **白昼真实光照下「1 爆炸 → 4 真风格重设计」同帧同步对比**（`AnimeCel` / `InkWash` / `CyberGlitch` / `DarkFantasy`） |
| **`COMPARE_true_4styles_explosion_dark.gif`** | **★ 旗舰 2×2（849×903 @ 20fps）** | **暗室展示棚下「1 爆炸 → 4 真风格重设计」同帧同步对比**，集中呈现三套差异化 Impact Frame 顿帧与暗部轮廓可读性 |
| `v3_01_anime_cel_daylight.gif` / `v3_01_anime_cel_dark.gif` | 单套 512×512 @ 20fps | `FX_V3_Explosion_AnimeCel` — 日漫 3D 尖刺星核 + 硬边云簇 + 黑白反相顿帧（白昼 / 暗室） |
| `v3_02_ink_wash_daylight.gif` / `v3_02_ink_wash_dark.gif` | 单套 512×512 @ 20fps | `FX_V3_Explosion_InkWash` — 国风 12 片阔笔浓墨巨扇 + 贴地宣纸泼墨 + 枯笔飞白拉丝（白昼 / 暗室） |
| `v3_03_cyber_glitch_daylight.gif` / `v3_03_cyber_glitch_dark.gif` | 单套 512×512 @ 20fps | `FX_V3_Explosion_CyberGlitch` — 零重力八面体棱镜 + 垂直激光柱 + 六边形环 + 悬停体素块（白昼 / 暗室） |
| `v3_04_dark_fantasy_daylight.gif` / `v3_04_dark_fantasy_dark.gif` | 单套 512×512 @ 20fps | `FX_V3_Explosion_DarkFantasy` — 碗状火焰皇冠 + 熔岩裂地 Decal + 强重力玄武岩落石（白昼 / 暗室） |

#### 反换皮去色纯剪影测试与实拍验收图（`vfx-lab-u6/Reports/v3_true_styles/`）

- **`v3_4styles_silhouette_test.png`**（**★ 反换皮黄金验收图**）：将 4 套爆炸彻底去色转灰度与纯黑剪影并排盲测，不靠任何颜色即可一眼分辨漫画尖刺云团、开放阔笔墨扇、赛博几何棱镜高塔与魔幻皇冠落石地裂；
- `v3_4styles_explosion_daylight.png` / `v3_4styles_explosion_dark.png`：白昼与暗室 `t = 0.08s / 0.22s / 0.55s / 1.15s` 四关键帧高分辨率实拍对照；
- `gallery_page4_daylight.png` / `gallery_page4_dark.png`：画廊 Page 4 四展台白昼与暗室实机全览。

#### v3 一条命令 CLI 示例（同一份意图 → 4 种真风格 `.vfxbundle` + 双测试套件全验）

```powershell
# 1. 从同一份 Layer 1 意图，一条命令生成 4 种彻底重设计的标准 .vfxbundle（含自动 bundle_validator 校验）
python -B tools/vfxpkg/style_director.py `
  --intent tools/vfxpkg/examples/intent_burst_explosion.json `
  --style all `
  --out vfx-lab-u6/Reports/v3_bundles

# 2. 运行 v3 风格设计导演 & 反换皮回归测试（8/8 真实资产包 0 Errors 0 Warnings，Mesh Jaccard = 0.000）
python -B tools/vfxpkg/test_style_director.py

# 3. 确定性生成全部 14 种风格异形 3D 网格 (.obj + .glb) 并运行全套自检
python -B tools/vfxpkg/mesh_sculptor.py --out _asset_inbox/vfx-meshes-glb --manifest
python -B tools/vfxpkg/self_test.py
```

---

## 二、v2 现代多风格 & 跨引擎 OpenVFX 工作流

### 1. 多风格 & 多品类覆盖能力

v2 彻底打破“纯黑背景 + Additive 糊光”局限，在保留 v1 四大基础 Shader 的同时，新增 **4 个现代风格化 URP 17 Shader**、**3 档亮暗环境实时切换** 与 **电影级 Impact Frame 顿帧驱动**，全面覆盖 **传统粒子、3D 赛璐璐体积网格爆破、国风水墨飞白 + Impact Frame、Unity 6 GPU VFX Graph 万级粒子架构、URP 深度重建地面 Decal + 3D 崩裂玄武岩** 等五大品类：

#### 新增 4 个现代风格化 URP 17 Shader（`packages/com.local.vfx-core/Shaders/Stylized/`）

| Shader 文件 | Inspector 菜单路径 | 核心视觉特性与明暗双通机制 |
| :--- | :--- | :--- |
| `VFX_Stylized_CelExplosion.shader` | `VFXCore/Stylized Cel Explosion` | 3D 赛璐璐体积网格爆破：3 阶离散色块、顶点沸腾位移、暗色硬轮廓描边、大弧形硬切溶解；内置 **`_USE_CYBER_SCANLINE`** 局部变体，可在同一 Mesh 架构上直接切换赛博水平扫描线 + 故障色散风格 |
| `VFX_Stylized_InkSlash.shader` | `VFXCore/Stylized Ink Slash` | 国风水墨飞白斩击：深焦墨主体 + 枯笔飞白拉丝 + 暗室银白微边光（`_InkRimGlowColor`）+ HDR 朱砂/鎏金刀脊点睛，白昼浓黑锐利、暗室不死黑 |
| `VFX_Stylized_CyberPolar.shader` | `VFXCore/Stylized Cyber Polar` | 赛博/科幻极坐标冲击波与全息旋涡：极坐标流纹、深青黑背板托底（白昼防泛白）、高频扫描线、3 通道 RGB 色散与故障脉冲 |
| `VFX_URP_Decal_GroundImpact.shader` | `VFXCore/URP Decal Ground Impact` | **零 DBuffer 深度重建体积贴花**：仅依赖 URP `Depth Texture`（无需开启 DBuffer Decals Renderer Feature），挂载标准 Cube（`Cull Front` + `ZTest Greater`）即贴合任意地形/斜坡，零 Z-Fighting，支持炭黑焦坑、脉动熔岩裂缝与冷却曲线（配套 UPM 运行时驱动 `VfxGroundDecalDriver.cs`） |

#### 3 档亮暗环境实时切换与 Impact Frame 顿帧驱动

- **3 档亮暗环境（`VfxGalleryEnvironment.cs`）**：在画廊运行态下支持 **`B` 键** 或顶部 HUD **`Dark | Gray | Day`** 按钮一键无卡顿切换 **暗室展示棚（`Darkroom`）/ 中灰棚拍（`NeutralGray`）/ 真实白昼（`Daylight`）**，同步切换天空盒、主平行光、环境光、地坪明度与后处理曝光，即时验证特效在明暗场景下的轮廓可读性。
- **多风格电影级顿帧（`VfxImpactFrameDriver.cs`）**：支持 `InvertedMonoFlash`（黑白反相集中线）、`WhiteInkFlash`（宣纸留白水墨闪）、`ChromaticTintFlash`（赛博青/品红错位射线）等风格化 Impact Frame 驱动，在精确时间窗内触发 1~3 帧高反差顿帧，兼顾白昼与暗室爆发张力。

---

### 2. Page 3 现代多风格 20fps 高清 GIF 导览（12 枚）

所有 v2 动态预览位于本地沙盒目录 `vfx-lab-u6/Reports/showcase_gifs_v2/`（由 `tools/gifgen` **256 色 Oklab 感知调色板抗色带编码**生成，20fps、无限循环、零坏帧，清单见 `gif_manifest_v2.json`）：

#### 旗舰合辑与跨风格/亮暗对照（4 枚）

| 文件名 | 内容说明 |
| :--- | :--- |
| **`GRID_page3_modern_daylight_2x2.gif`** | **★ 重点推荐**：白昼真实光照下 Page 3 四套现代多风格特效 2×2 同步展板（赛璐璐爆炸 / 国风水墨顿帧 / 赛博旋涡 / 裂地贴花玄武岩） |
| `GRID_page3_modern_dark_2x2.gif` | 暗室展示棚下 Page 3 四套现代多风格特效 2×2 同步展板 |
| `COMPARE_openvfx_3styles_live.gif` | v2 同配方 `.vfxbundle` 一键换皮 3×1 实时对比（`anime_cel` vs `cyber_glitch` vs `ink_wash`，可与 v3 `COMPARE_true_4styles_explosion_*.gif` 直观对比「浅层换皮 vs 真正内容重设计」的代差） |
| **`COMPARE_dark_vs_daylight_hero.gif`** | **★ 重点推荐**：暗室 vs 白昼 2×2 同帧对照（上行 `09 Cel Explosion`，下行 `10 Ink Slash Impact`），直观验证明暗双通可读性 |

#### 单特效双环境高清循环 GIF（8 枚，512×512 @ 20fps）

| 序号 | 白昼版 (`Daylight`) | 暗室版 (`Darkroom`) | 对应特效与技术品类 |
| :---: | :--- | :--- | :--- |
| 09 | `09_cel_explosion_daylight.gif` | `09_cel_explosion_dark.gif` | `FX_U6_CelExplosion` — 3D 赛璐璐体积网格爆破 + 大弧形动漫残烟 |
| 10 | **`10_ink_slash_impact_daylight.gif`** | `10_ink_slash_impact_dark.gif` | `FX_U6_InkSlashImpact` — **★ 重点推荐**：国风水墨弯月飞白斩击 + 高反差黑白 Impact Frame 顿帧 |
| 11 | `11_cyber_swirl_daylight.gif` | `11_cyber_swirl_dark.gif` | `FX_U6_VfxGraphCyberSwirl` — Unity 6 GPU VFX Graph 万级粒子架构倒锥沙漏赛博旋涡 |
| 12 | `12_ground_crater_decal_daylight.gif` | `12_ground_crater_decal_dark.gif` | `FX_U6_GroundCraterDecal` — URP 零 DBuffer 深度重建裂地贴花 + 3D 崩裂玄武岩 |

---

### 3. 跨引擎 OpenVFX 开放规范 v1 与 `.vfxbundle` 双向桥接

OpenVFX v1 将特效抽象为引擎无关的自包含 `.vfxbundle/` 目录（`vfx_spec.v1.json` + 标准 `.obj`/`.glb` 网格 + 无损 `.png` 贴图），实现 **声明式配方定义、离线静态校验、Unity 6 双向导入导出与纯声明式编译**：

- **规范与校验索引**：
  - 开放协议规范：[`docs/OPENVFX_SPEC_V1.md`](docs/OPENVFX_SPEC_V1.md)（`openvfx.spec/1.0`，含坐标系转换、`shaderContract` 注册表、`styleProfile` 体系与 2D 预留字段）
  - 机器校验 Schema：[`docs/schemas/vfx_spec.v1.schema.json`](docs/schemas/vfx_spec.v1.schema.json)
  - 离线包校验器：[`tools/vfxpkg/bundle_validator.py`](tools/vfxpkg/bundle_validator.py)（Schema + 跨引用 + `.obj`/`.glb` 几何法线 UV + `.png` 二进制深检）
  - 异形 3D 网格生成器：[`tools/vfxpkg/mesh_sculptor.py`](tools/vfxpkg/mesh_sculptor.py)（确定性生成 **14 种** 现代风格异形 `.obj` + `.glb` 网格，含 `COLOR_0` 顶点色渐隐）
  - Unity 6 双向桥接：[`packages/com.local.vfx-core/Editor/OpenVfx/`](packages/com.local.vfx-core/Editor/OpenVfx/)（支持菜单 `VFX Core / OpenVFX / ...` 与无头 CLI）

#### 实测端到端命令示例（导出 → 校验 → 编译）

```powershell
# 0. 可选：确定性生成 14 种异形 3D VFX 网格 (.obj + .glb) 并运行全套工具链自检
python -B tools/vfxpkg/mesh_sculptor.py --out _asset_inbox/vfx-meshes-glb --manifest
python -B tools/vfxpkg/self_test.py

# 1. 从 Unity 6 Prefab 导出引擎无关的 .vfxbundle/
$env:OPENVFX_PREFAB        = "Assets/VFXCore/Batch3/FX_U6_CelExplosion.prefab"
$env:OPENVFX_OUT_BUNDLE    = "vfx-lab-u6/Reports/bundles/fx_cel_explosion.vfxbundle"
$env:OPENVFX_STYLE_PROFILE = "anime_cel"
$env:OPENVFX_CATEGORY      = "burst"
& $env:UNITY6_EXE -batchmode -quit -projectPath vfx-lab-u6 `
  -executeMethod Local.VfxCore.Editor.OpenVfx.OpenVfxCli.ExportBundleFromEnv

# 2. 使用 Python 校验器对导出的 .vfxbundle 进行离线深度校验
python -B tools/vfxpkg/bundle_validator.py vfx-lab-u6/Reports/bundles/fx_cel_explosion.vfxbundle `
  --schema docs/schemas/vfx_spec.v1.schema.json

# 3. 将 .vfxbundle 编译为 Unity 6 Prefab & Materials（支持直接编译 v3 Style Director 生成的风格原生包）
#    OPENVFX_STYLE_OVERRIDE 可选值：anime_cel | ink_wash | cyber_glitch | stylized_pbr（留空则保留包内原生风格）
$env:OPENVFX_IN_BUNDLE      = "vfx-lab-u6/Reports/bundles/fx_cel_explosion.vfxbundle"
$env:OPENVFX_OUT_ASSET_DIR  = "Assets/VFXCore/Batch3/CompiledFromOpenVfx/StyleSwapInkWash"
$env:OPENVFX_STYLE_OVERRIDE = "ink_wash"
$env:OPENVFX_PREFAB_NAME    = "FX_OpenVfx_StyleSwap_InkWash"
& $env:UNITY6_EXE -batchmode -quit -projectPath vfx-lab-u6 `
  -executeMethod Local.VfxCore.Editor.OpenVfx.OpenVfxCli.CompileBundleFromEnv
```

#### 面向 Unreal Engine 5 / Godot 4 / 2D 管线的跨引擎扩展路线

- **通用资产层 100% 引擎无关**：默认导出 `rhs_y_up` 右手坐标系标准 `.glb` / `.obj` + 无损 `.png` + `vfx_spec.v1.json`，内置 `engineHints.{unity, unreal, godot}` 节点/材质映射元数据；
- **Unreal Engine 5（Niagara）**：依据 `coordSpace`（`rhs_y_up` → Z-Up `×100 cm`）与 8+1 语义 `shaderContract` 映射至 `NS_OpenVFX_*` Niagara 模板、`M_OpenVFX_*` Surface / `DeferredDecal` 材质；
- **Godot 4（GPUParticles3D / Decal）**：原生同源 `rhs_y_up` + `.glb`，按 `engineHints.godot` 编译为 `GPUParticles3D` / `MeshInstance3D` / `Decal` 场景与对应 `.gdshader`；
- **2D 管线前向兼容**：规范已内置 `dimension: "2D"` 与 `canvas2d`（`renderSpace`、`sortingLayer`、`sortingOrder`、`pixelsPerUnit`、`spriteShaderMode`）及 2D 校验用例，平滑延伸至 Unity URP 2D / UGUI、UE5 Paper2D / UMG 与 Godot `GPUParticles2D`。

---

## 三、4 页 × 16 套交互式画廊快速体验（`VFXShowcaseGallery.unity`）

1. 使用 **Unity `6000.3.24f1`** 打开本地工程目录 `vfx-lab-u6/`；
2. 打开 Build Settings 0 号主场景：`vfx-lab-u6/Assets/VFXCore/Gallery/VFXShowcaseGallery.unity`；
3. 点击顶部 **Play** 按钮进入 **4 页 × 16 套** 3D 交互展厅。

### 4 页 × 16 套特效总览

| 页码 | 展台编号 | 特效列表 | 定位与独立 QA 签放成绩 |
| :---: | :---: | :--- | :--- |
| **Page 1** | **1 ~ 4** | `01 Fireball`（+ `IceMod` 冰晶脉冲变体）、`02 IceSpikeBurst`、`03 ArcSlash`、`04 EnergyShield` | Batch 1 基础元素核心（无序列帧基础四大 Shader 体系） |
| **Page 2** | **5 ~ 8** | `05 LightningStrike`、`06 MagicCircleAura`、`07 MeteorImpact`、`08 PoisonVortex` | Batch 2 进阶复合特效（Page 1~2 全 8 套二轮 QA 均分 **`8.56/10`**） |
| **Page 3** | **9 ~ 12** | `09 CelExplosion`、`10 InkSlashImpact`、`11 VfxGraphCyberSwirl`、`12 GroundCraterDecal` | 现代多风格与次时代（二轮 QA **主体均分 `8.48/10`，综合 `8.54/10`**，明暗双环境签放） |
| **Page 4** | **13 ~ 16** | **`13 AnimeCel` (`9.1`)**、**`14 InkWash` (`8.6`)**、**`15 CyberGlitch` (`9.1`)**、**`16 DarkFantasy` (`9.3`)** | **★ v3 真 4 风格内容重设计**：同一份 `intent_burst_explosion.json` 100% 纯声明式编译，Mesh Jaccard = `0.000`，独立二轮终审 **设计均分 `9.23/10`、综合均分 `9.03/10` PASS** |

### 展厅快捷键与交互操作

| 操作 / 快捷键 | 功能 |
| :--- | :--- |
| **点击展台** 或按 **`1` ~ `4`** | 镜头平滑聚焦到当前页对应展台 |
| **鼠标左键拖拽** | 360° 环绕旋转观察特效各角度细节 |
| **鼠标滚轮** | 推近 / 拉远焦距缩放 |
| **`←` / `→`** | 翻页切换 **Page 1 / Page 2 / Page 3 / Page 4** 展厅 |
| **`B` 键** 或顶部 HUD **`Dark \| Gray \| Day`** | 实时切换 **3 档亮暗环境**（`Darkroom` / `NeutralGray` / `Daylight`） |
| **底部元素按钮** | 一键实时切换 **6 元素 LUT**（Fire / Ice / Lightning / Poison / Holy / Shadow） |
| **底部倍速按钮** | 一键切换 **`0.25x` / `0.5x` / `1x`** 慢放审阅爆发、溶解与 Impact Frame 顿帧细节 |
| **`ESC`** | 返回展厅总览视角 |
| **`H`** | 隐藏 / 显示 HUD 界面（纯净截屏/录屏模式） |

---

## 四、v1 经典 8 套 20fps 高清动态 GIF 导览（13 枚）

Batch 1 & Batch 2 动态预览位于本地沙盒目录 `vfx-lab-u6/Reports/showcase_gifs/`（由 `tools/gifgen` **256 色 Oklab 感知调色板抗色带编码**生成，20fps、零坏帧，清单见 `gif_manifest.json`）：

### 核心总览与对照 GIF（4 枚）

| 文件名 | 内容说明 |
| :--- | :--- |
| `SHOWCASE_All8_Master_4x2.gif` | **经典 8 套特效 4×2 同步总览墙** |
| `SHOWCASE_Page1_Grid_2x2.gif` | Page 1 四套特效 2×2 同步展板（火球 / 冰刺 / 弧斩 / 护盾） |
| `SHOWCASE_Page2_Grid_2x2.gif` | Page 2 四套特效 2×2 同步展板（落雷 / 魔法阵 / 陨石 / 毒旋涡） |
| `SHOWCASE_1Click_LUT_Fire_vs_Ice.gif` | **元素变体对照**（`Fireball` vs `FX_U6_Fireball_IceMod`：LUT 换色 + 叠加冰晶脉冲尖刺变体） |

### 单特效高清循环 GIF（9 枚，512×512 @ 20fps）

| 序号 | 文件名 | 对应特效 |
| :---: | :--- | :--- |
| 01 | `01_FX_U6_Fireball.gif` | 烈焰火球（火焰罩 + 拖尾 + 火星 + 热浪） |
| 01b | `01b_FX_U6_Fireball_IceMod.gif` | 寒冰火球（LUT 换色 + 叠加冰晶脉冲尖刺变体） |
| 02 | `02_FX_U6_IceSpikeBurst.gif` | 寒冰尖刺爆发（3D 晶体 + 贴地深度交界 + 寒霜爆裂） |
| 03 | `03_FX_U6_ArcSlash.gif` | 弧形刀光斩击（扇形拖尾 + 尾部溶解拉丝） |
| 04 | `04_FX_U6_EnergyShield.gif` | 能量护盾（半球 Fresnel + 双层流纹 + 顶点波纹 + 地面交界线） |
| 05 | `05_FX_U6_LightningStrike.gif` | 落雷轰击（高能雷柱 + 地面冲击环 + 飞溅电弧） |
| 06 | `06_FX_U6_MagicCircleAura.gif` | 魔法阵光环（多层旋转符文环 + 上升能量柱） |
| 07 | `07_FX_U6_MeteorImpact.gif` | 陨石天降撞击（拖尾陨石 + 爆燃冲击波 + 碎屑余烬） |
| 08 | `08_FX_U6_PoisonVortex.gif` | 剧毒旋涡（双层扭曲毒柱 + 涡旋孢子 + 地面腐雾） |

---

## 五、跨项目稳定工作流结构与一键命令

本仓库仅对纯源码、Shader、工具脚本与工程规范进行版本管理，跨项目可直接复用：

### 目录与模块总览

| 路径 | 定位与核心资产 |
| :--- | :--- |
| `packages/com.local.vfx-core/` | **Unity 6 本地 UPM 核心包**：v1 四套通用 URP 17 Shader + v2 四套现代风格化 Shader（`Shaders/Stylized/`）+ `VFXCommon.hlsl` + 8 标准 UNorm8 3D Mesh 生成器 + `VfxParamTool` + **OpenVFX v3 纯声明式编译器与双向桥接**（`Editor/OpenVfx/`，支持 `startDelay`/重力阻力/拉伸水平渲染）+ **3 档亮暗画廊与 Impact/Decal 驱动**（`Runtime/Gallery/`、`Runtime/Impact/VfxImpactFrameDriver.cs`、`Runtime/Impact/VfxGroundDecalDriver.cs`）（详见 [`packages/com.local.vfx-core/README.md`](packages/com.local.vfx-core/README.md)） |
| `tools/vfxpkg/` | **OpenVFX v3 风格设计导演、校验与异形网格工具集**：`style_director.py`（Layer 1 → 4 风格重设计导演）、`test_style_director.py`（反换皮与 8 包回归单测）、`examples/`（Layer 1 意图样例）、`mesh_sculptor.py`（**14 种** 风格异形 `.obj`/`.glb` 确定性生成）、`bundle_validator.py`（`.vfxbundle` 静态深检）、`self_test.py`（端到端自检）（详见 [`tools/vfxpkg/README.md`](tools/vfxpkg/README.md)） |
| `tools/texgen/` | **确定性程序化贴图与 6 元素 LUT 生成器**：纯 Python（`numpy` + `Pillow`），同 `--seed` 字节级复现，输出 512×512 严格周期无缝噪声、四边归零粒子遮罩与 256×4 六元素 LUT（详见 [`tools/texgen/README.md`](tools/texgen/README.md)） |
| `tools/gifgen/` | **暗底/明底抗色带 256 色 Oklab GIF 与多宫格合成器**：零外部二进制依赖，解决暗底泛绿/色带/闪烁与体积膨胀，支持 `single`、`grid`（2×2 / 4×2 / 3×1）与 `contact-sheet`（详见 [`tools/gifgen/README.md`](tools/gifgen/README.md)） |
| `docs/VFX_STYLE_DESIGN_GRAMMAR.md` | **OpenVFX v3 风格化内容设计语法规范**（6 大正交设计轴、4 大主流风格内容重设计语法与反模式，配套 Layer 1 Schema [`docs/schemas/vfx_intent.v1.schema.json`](docs/schemas/vfx_intent.v1.schema.json)） |
| `docs/OPENVFX_SPEC_V1.md` | **OpenVFX 开放跨引擎实时特效规范 v1.0**（配套 Layer 2 Schema [`docs/schemas/vfx_spec.v1.schema.json`](docs/schemas/vfx_spec.v1.schema.json)） |
| `docs/VFX_PIPELINE_U6.md` | **Unity 6 无序列帧 VFX 管线总规范**（URP 17 渲染基线、Custom Vertex Streams 协议、命名与目录约束、QA 门禁） |
| `docs/RECIPES_BATCH1.md` | **Batch 1 四套特效蓝图**（Fireball / IceSpikeBurst / ArcSlash / EnergyShield） |
| `docs/RECIPES_BATCH2.md` | **Batch 2 四套特效蓝图**（LightningStrike / MagicCircleAura / MeteorImpact / PoisonVortex） |
| `F:\workwork\tools\Comfy-Desktop` | **跨项目公用 ComfyUI 路径**（用于按需 AI 生成单张核心无缝贴图；启用与接入说明见该目录下 `README_SHARED_TOOL.md`） |

### 常用一键命令

#### 1. 在任意 Unity 6 工程中引入本地 UPM 包

在目标工程 `Packages/manifest.json` 的 `dependencies` 中加入：

```json
"com.local.vfx-core": "file:../packages/com.local.vfx-core"
```

#### 2. 从同一份语义意图生成 4 种真风格 `.vfxbundle` 并跑全套验证

```bash
python -B tools/vfxpkg/style_director.py --intent tools/vfxpkg/examples/intent_burst_explosion.json --style all --out vfx-lab-u6/Reports/v3_bundles
python -B tools/vfxpkg/test_style_director.py
```

#### 3. 确定性生成程序化贴图库 + 6 元素 LUT 并跑 QA 校验

```bash
python tools/texgen/generate_vfx_textures.py --out _asset_inbox/proc-textures --size 512 --seed 42 --verify
```

#### 4. 生成 14 种风格异形 3D 网格与 OpenVFX 工具链自检

```bash
python -B tools/vfxpkg/mesh_sculptor.py --out _asset_inbox/vfx-meshes-glb --manifest
python -B tools/vfxpkg/self_test.py
```

#### 5. 合成 256 色 Oklab 抗色带高清 GIF / 多宫格展示图 & 运行自检

```bash
# 运行 tools/gifgen 端到端自检（含 Oklab 抗色带 A/B 基准测试）
python tools/gifgen/self_test.py

# 单特效 20fps 循环 GIF
python tools/gifgen/gif_composer.py single --frames-dir <frames_dir> --out <out.gif> --fps 20 --size 512 --crossfade-frames 4 --max-mb 6.0

# 多特效同步多宫格 GIF（2x2 或 4x2）
python tools/gifgen/gif_composer.py grid --inputs "A=<dir1>" "B=<dir2>" "C=<dir3>" "D=<dir4>" --cols 2 --cell-size 360 --fps 20 --out <grid.gif>
```

---

## 六、本地工作区约定（资产与代码严格分离）

以下本地目录已配置在 `.gitignore` 中，不提交至 git 仓库，确保仓内 **零 EULA 素材、零二进制贴图大包、零平台临时文件**：

| 目录 | 用途 | 版本控制 |
| :--- | :--- | :--- |
| `vfx-lab-u6/` | Unity 6 主开发与验证沙盒工程（含 4 页画廊场景、Prefabs 与 `Reports/showcase_gifs/`、`Reports/showcase_gifs_v2/`、`Reports/showcase_gifs_v3/`、`Reports/v3_true_styles/` 预览成品） | 忽略 |
| `_asset_inbox/` | 原始素材收件箱（程序化输出、14 种异形 `.obj`/`.glb` 网格、风格英雄主视觉贴图、CC0 素材包） | 忽略 |
| `.ffpane/tasks/`、`.ffpane/threads/`、`.workbench/` 等 | 本地协作与运行临时目录 | 忽略 |
