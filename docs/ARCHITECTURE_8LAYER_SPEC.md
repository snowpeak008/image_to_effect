# VFX-Forge 8 层生产级全类型特效架构规范（ARCHITECTURE_8LAYER_SPEC）

> **版本**：v2.0.0（Full-Spectrum 6-Archetype 全类型通用底座）  
> **目标管线**：Unity 6 + URP 17（VFX Graph / Shader Graph / 6-Way Lightmap / Mesh Erosion / Ribbon Trails）  
> **定位**：面向**全类型商业级游戏实时特效**的 AI 驱动 8 层工业化生产框架，覆盖爆发流体、刀光挥砍、弹道射线、法阵护盾、持续环境流体与状态交互六大谱系。

---

## 0. 架构总览

```text
Layer 8 │ 艺术评审闭环 (Human-Anchored Art Review Loop: Gate 1 → Gate 2 → Gate 3)
────────┼──────────────────────────────────────────────────────────────────────
Layer 7 │ 性能预算层   (Performance Budget: Tris / Particles / Batches / VRAM / Overdraw)
────────┼──────────────────────────────────────────────────────────────────────
Layer 6 │ 渲染适配层   (Render Adapter: 4 Core Carriers + URP 17 ACES/Bloom + Dual Lighting)
────────┼──────────────────────────────────────────────────────────────────────
Layer 5 │ 节奏导演层   (Director & Timing: 3 Lifecycle State Machines + ms Cue Sheet)
────────┼──────────────────────────────────────────────────────────────────────
Layer 4 │ 组合规则层   (Composition Rules: Spatial Lock / Negative Space / Mass Hierarchy)
────────┼──────────────────────────────────────────────────────────────────────
Layer 3 │ 风格参数层   (Bounded Style Parameterization: Intra-Family Palette & Material Swap)
────────┼──────────────────────────────────────────────────────────────────────
Layer 2 │ 模块子特效   (Sub-Effect Modules: Full-Spectrum Atomic VFX Contracts)
────────┼──────────────────────────────────────────────────────────────────────
Layer 1 │ 现代资产池   (Asset Pool: CC0/MIT Provenance + 6-Archetype Tagging + Gate 1)
```

### 0.1 六大游戏特效全谱系（6 Core Archetypes）

任何游戏技能或环境特效均可归类并映射到以下六大核心谱系（支持复合跨类组合）：

| # | 谱系代号（Archetype ID） | 中文名称 | 典型商业游戏示例 | 核心依赖载体 |
| :-: | :--- | :--- | :--- | :--- |
| 1 | **`Burst_Impact`** | 爆发 / 爆炸 / 受击冲击 | 火球爆裂、地面砸击、重击破盾、受击火花 | `Flipbook_6Way` + `Decal_Particle_Swarm` + `Mesh_Erosion_Scroll` |
| 2 | **`Slash_Trail`** | 刀光 / 挥砍 / 武器拖尾 | 半月剑气、连招弧光、武器附魔拖尾、残影斩 | `Mesh_Erosion_Scroll` + `Ribbon_Beam_Trail` |
| 3 | **`Projectile_Beam`** | 弹道 / 射线 / 链式投射 | 法球飞行、持续激光射线、链式闪电、箭矢尾迹 | `Ribbon_Beam_Trail` + `Mesh_Erosion_Scroll` + `Decal_Particle_Swarm` |
| 4 | **`Zone_Shield_Aura`** | 法阵 / 地面区域 / 护盾 / 光环 | 召唤法阵、治疗/毒池、Fresnel 能量护盾、角色脚底光环 | `Mesh_Erosion_Scroll` + `Decal_Particle_Swarm` |
| 5 | **`Continuous_Fluid_Env`** | 持续流体 / 自然环境 | 篝火/火炬、毒雾瘴气、旋风龙卷、水花涟漪、雨雪浮尘 | `Flipbook_6Way` + `Mesh_Erosion_Scroll` + `Decal_Particle_Swarm` |
| 6 | **`Status_Interaction`** | 状态附着 / 溶解 / 传送 / 交互反馈 | 冰冻/灼烧/感电附着、角色溶解消散、传送门、掉落/升级光柱 | `Mesh_Erosion_Scroll` + `Decal_Particle_Swarm` + `Flipbook_6Way` |

---

## Layer 1：高质量现代资产池（Asset Pool）

### 1.1 分级准入标准（Quality Tiering）

| 等级 | 准入定义 | 允许用途 |
| :--- | :--- | :--- |
| **`S`** | 物理仿真级或生产标准级源资产（如 OpenVDB 流体烘焙的 2K 64 帧 6-Way + 光流 + 黑体温度 Flipbook；规范 UV 的全类型低模 VFX Mesh；高精 PBR 碎岩/焦土） | Hero 主爆体、主烟体、核心刀光/护盾/射线网格、主焦痕 |
| **`A`** | 商业现代级辅助资产（清晰高频火星/闪光/法阵符环、无缝高频 Cellular/Voronoi/fBm 噪声、1K~2K 焦土/岩浆 PBR） | 火星、侵蚀遮罩、流光扰动、法阵圆环、溶解噪波、地表材质 |
| **`B`** | 仅限灰模占位或低权重辅层（分辨率偏低、无方向光照、或仅用于轮廓测试） | Gate 2 节奏灰模占位、远景辅助 |
| **`Reject`** | 任何像素风/早期低清白雾圆球、边缘硬裁切（Clipping）、版权不明/NC 协议、HTML 假包 | **禁止入库**，立即清除并记录剔除原因 |

### 1.2 版权合规与全谱系元数据契约
- `AssetPool/` 仅允许收录商用安全协议：**`CC0-1.0`**、**`MIT`**、**`Apache-2.0`**、**`BSD-2-Clause`**、**`BSD-3-Clause`**、**`Unlicense`**。严禁导入任何 `CC-BY-NC-*` 或版权不明文件。
- 所有入库资产必须在 `AssetPool/asset_pool_manifest.json` 中登记全谱系标签：
  - `archetypes`: 适用谱系数组（6 大谱系枚举）；
  - `carriers`: 适用渲染载体数组（4 大载体枚举）；
  - `lifecycles`: 适用生命周期数组（3 类状态机枚举）；
  - `source_url`、`spdx_license`、`sha256_samples`、`technical_meta`、`tier`、`gate1_status`。

### 1.3 现代 6-Way 体积贴图规范（Fluid Flipbook Contract）
每个核心火焰/烟雾/持续流体 Flipbook 资产组由 **4 张严格帧同步（8x8 = 64 帧，2048x2048，单帧 256x256）** 的贴图构成：
1. **`_6Way_RLT`（RGBA, Linear）**：`R = +X (Right)`、`G = -X (Left)`、`B = +Y (Top)`、`A = Alpha (Density/Opacity)`。
2. **`_6Way_BBF`（RGBA, Linear）**：`R = -Y (Bottom)`、`G = +Z (Back)`、`B = -Z (Front)`、`A = Ambient / Thickness`。
3. **`_MV`（RG, Linear）**：屏幕空间光流矢量（Motion Vector），消除低帧率跳帧卡顿。
4. **`_Temp`（R/RG, Linear/HDR）**：归一化黑体温度 / 自发光核心通道，驱动白炽→橙红→暗红余烬→浓烟一体化演化。

### 1.4 通用低模 VFX Mesh UV 契约（`AssetPool/03_Meshes/`）
所有网格侵蚀/流光基础模型严格控制在 **64~512 三角面**，并满足标准化 `[0, 1]` UV 约定：
- **刀光弧面（`slash_arc_180` / `slash_arc_240`）**：`U` 沿挥砍推进方向 `[0→1]`，`V` 沿内刃到外刃径向 `[0→1]`，头尾自然收尖。
- **护盾穹顶（`shield_dome`）**：平滑向外法线（支撑 Fresnel 边缘高光），`U` 环向无缝 `[0→1]`，`V` 底部到穹顶 `[0→1]`。
- **射线/光柱（`beam_cylinder`）**：外层圆柱 + 内芯结构，纵向 `V` 无缝滚动，横向 `U` 环绕无缝。
- **龙卷锥体（`tornado_cone`）**：螺旋上升锥壳，`U` 环向无缝 + `V` 纵向自下而上滚动。
- **冲击波环（`shockwave_ring`）**：贴地环带，`U` 环向无缝，`V` 内圈到外圈径向 `[0→1]`。

---

## Layer 2：模块化子特效（Sub-Effect Modules）

禁止把任何复杂技能写死成不可拆分的巨型单体粒子系统。所有特效均由跨谱系可复用的原子模块拼装，统一暴露基础接口（`Radius/Scale`, `Intensity`, `DurationScale`, `StyleProfile`, `LifecycleState`, `Seed`）：

| 模块分类 | 标准原子模块 | 主要服务谱系 | 核心职责 |
| :--- | :--- | :--- | :--- |
| **前兆与核心** | `Anticipation` / `FlashCore` | `Burst_Impact`、`Projectile_Beam`、`Zone_Shield_Aura` | 蓄力预警、瞬时高能过曝白芯与瞬态点光源 |
| **流体与体积** | `PrimaryFire6Way` / `SecondarySmoke6Way` / `LoopFluid6Way` | `Burst_Impact`、`Continuous_Fluid_Env`、`Status_Interaction` | 一体化爆发火烟或无缝循环篝火/毒雾/水汽 |
| **网格流光与侵蚀** | `SlashArcMesh` / `ShieldDomeMesh` / `BeamCoreMesh` / `TornadoVortexMesh` / `ShockwaveMesh` | `Slash_Trail`、`Zone_Shield_Aura`、`Projectile_Beam`、`Continuous_Fluid_Env`、`Burst_Impact` | UV 滚动流光、噪声侵蚀溶解、Fresnel 护盾边缘与受击波纹 |
| **丝带与链式轨迹** | `WeaponRibbonTrail` / `ProjectileRibbon` / `LightningArcRibbon` | `Slash_Trail`、`Projectile_Beam` | 跟随骨骼/弹体的连续拖尾与程序化闪电折线 |
| **地表与附着交互** | `GroundDecal` / `MagicCircleDecal` / `StatusOverlay` / `DebrisEmbers` | 全 6 大谱系 | 焦痕/法阵/冰霜贴花、角色状态附着溶解、飞溅碎岩与火星符文粒子群 |

---

## Layer 3：风格参数化（Bounded Style Parameterization）

### 3.1 同画风族有界迁移原则
风格参数化**严格限定在同一美术画风家族（Style Family）内部**运行。例如在 **Dark ARPG 写实暗黑魔幻族** 内，同一套 8 层模块（无论是爆发、刀光还是法阵护盾）可通过切换 `StyleProfile` 稳定迁移：
- **地狱火（Hellfire）**：黑体白黄→深橙红→炭黑焦烟 + 岩浆裂纹；
- **暗影腐化（Shadow / Fel）**：毒翠/幽紫高能芯→暗紫黑烟 + 腐蚀符阵；
- **冰霜奥术（Frost Arcane）**：冰蓝白高能闪光→寒雾晶尘 + 霜裂冰渣。

### 3.2 允许参数化的通道（StyleProfile Schema）
- `EmissiveGradientLUT`（黑体温度或流光梯度色带）
- `SecondaryAlbedoAndRimTint`（烟雾受光底色 / 护盾 Fresnel 边缘色 / 刀光尾焰色）
- `NoiseScrollAndErosionProfile`（噪声贴图槽位、UV 滚动速度、硬边/软边侵蚀阈值）
- `HeatEmissionIntensity`（受 Layer 6 ACES/Bloom 约束的 HDR 倍率）
- `DecalAndDebrisMaterialOverride`（地表焦痕/法阵纹理与物理碎屑材质替换）

### 3.3 硬性禁区
**严禁**试图通过“单个风格滑块 / 后处理滤镜”把写实物理流体强扭成日式二次元平涂赛璐璐或像素风。跨画风家族必须更换 Layer 1 对应画风家族的独立资产池，绝不混用。

---

## Layer 4：组合规则（Composition Rules）

1. **空间咬合比（Spatial Lock）**：
   - `Burst_Impact` / `Zone_Shield_Aura`：`GroundDecal` / `MagicCircleDecal` 半径与主爆体/护盾半径保持 **`1.0 : 1.0 ~ 1.3`** 咬合；
   - `Slash_Trail`：刀光弧面半径与武器长度对齐，弧面内缘紧贴刀锋轨迹，杜绝漂浮脱节；
   - `Projectile_Beam`：发射口（Muzzle）→ 弹体/光柱（Travel）→ 命中爆点（Impact）三段轴线与半径比例严格连贯。
2. **核心可读性与中心负空间（Readability & Negative Space）**：
   - 护盾/法阵类中心区域必须保持低不透明度与清晰边缘高光（Fresnel / 符文外环），严禁糊死角色轮廓；
   - 爆发/持续雾效需通过深度软粒子与中心层次控制，确保动作/ARPG 战场角色与受击框清晰可辨。
3. **主次体量层级（60 / 25 / 15 法则）**：
   - **主形（60%~70%）**：核心视觉载体（主爆体、主刀光弧、护盾穹顶、主射线光柱或主龙卷锥）；
   - **次形（20%~25%）**：次级结构（贴地滚烟/焦痕、副刀光拖尾、法阵符环、冲击环）；
   - **点缀（10%~15%）**：高频尺度参照物（火星、符文微粒、电弧跳点、飞溅碎石、水珠）。
4. **物理连贯性铁律**：
   - 爆发类严禁二次冒烟割裂与失重横飘；持续类严禁明显循环接缝（Loop Seam）；刀光类严禁折角锯齿与匀速塑料扫光。
5. **画风家族一致性校验**：组合清单内所有模块的 `style_family` 必须严格一致，跨族混搭自动拦截。

---

## Layer 5：节奏 / 导演层（Director & Timing Layer）

全类型特效由统一的 **三类生命周期状态机（3 Lifecycle State Machines）** 驱动，全部强制应用非线性急刹曲线（Fast-Out / Hard-Ease），杜绝匀速线性呆板运动：

### 5.1 三类通用生命周期契约

| 状态机 | 适用谱系 | 节奏结构与控制信号 |
| :--- | :--- | :--- |
| **`OneShot`** | `Burst_Impact`、`Slash_Trail` | 毫秒级错拍一次性触发并自然衰减销毁（例：爆炸 `0.00s Flash → 0.02s Shockwave/Decal → 0.03s PrimaryFire → 0.04s Debris → 0.06s Smoke`；刀光 `0.00s 前摇起刃 → 0.03s 极速挥扫峰值 → 0.08s~0.28s 尾缘噪声侵蚀消散`） |
| **`Start → Loop → End`** | `Zone_Shield_Aura`、`Continuous_Fluid_Env`、`Status_Interaction` | **Start**（0.15~0.40s 快速展开/升起建形）→ **Loop**（无缝循环呼吸脉动、UV 滚动、持续微粒释放，接受外部停止信号）→ **End**（0.20~0.60s 破碎/塌缩/余烬退火干脆收尾） |
| **`Cast → Travel → Impact`** | `Projectile_Beam` | **Cast**（发射口聚能与后坐闪爆）→ **Travel**（弹体高速飞行拖尾 / 持续射线锁定抖动与受击端火花）→ **Impact**（命中瞬间无缝切换触发 `Burst_Impact` 子特效与地表/受击反馈） |

### 5.2 镜头、光照与受击反馈耦合
- 瞬态/持续点光源强度与核心能量曲线联动，附带高频微颤抑制死板感；
- 相机微震（Micro-Shake）仅用于 `OneShot` 峰值与 `Impact` 命中帧（`0.00s ~ 0.18s`），持续态严禁长震干扰视野。

---

## Layer 6：渲染适配层（Render Adapter Layer）

### 6.1 四大底层渲染载体（4 Core Render Carriers）

| 载体代号 | 核心着色机制（URP 17） | 覆盖场景 |
| :--- | :--- | :--- |
| **`Flipbook_6Way`** | 6-Way Lightmap 定向受光 + Motion Vector 光流插值 + Blackbody Temperature LUT | 爆发火烟、篝火、毒雾、蒸汽、水花飞溅 |
| **`Mesh_Erosion_Scroll`** | 自定义低模 UV 滚动 + 双层无缝噪声溶解侵蚀 + Fresnel 边缘发光 + Vertex Offset 扰动 | 刀光弧面、护盾穹顶、激光核心、龙卷锥、升级光柱、冲击波环 |
| **`Ribbon_Beam_Trail`** | VFX Graph Strip / TrailRenderer 丝带拉条 + 噪声扭曲 + 头部锐化/尾部衰减 | 武器挥砍拖尾、法球尾迹、链式闪电、持续射线 |
| **`Decal_Particle_Swarm`** | URP Decal Projector（Albedo/Normal/Emissive）+ GPU Instanced Mesh / Billboard 粒子群 | 召唤法阵、地裂焦痕、冰霜蔓延、碎岩飞溅、火星/符文/雨雪浮尘 |

### 6.2 色彩、双光照与双视角基线
- **色彩与 Bloom**：Linear Color Space + ACES Filmic Tonemapping；Bloom Threshold `1.0 ~ 1.2`、Intensity `0.18 ~ 0.30`，保证仅核心高能区发光不泛糊。
- **双光照验真**：全部 6 类特效必须在 **暗黑地牢（Dark Dungeon）** 与 **白昼庭院（Daylight Courtyard）** 两套灯光下同时可读（暗处有黑体/自发光层次，亮处有明确立体明暗与清晰轮廓）。
- **双视角验真**：50° 等距 ARPG 俯视 + 3/4 动作过肩视角，强制 Soft Particles 深度羽化消除穿插硬边。

---

## Layer 7：性能预算层（Performance Budget Layer）

针对 PC / 主机 60~120 FPS 下 **同屏 15~20 个异构技能并发** 设定单技能硬预算红线：

| 指标 | 单技能预算上限 | 并发压力红线（15~20 同屏） |
| :--- | :--- | :--- |
| **三角面数（Triangles）** | 爆发/碎岩 `<= 2,500 tris`；刀光/护盾/射线/法阵 `<= 800 tris` | `<= 45,000 tris` |
| **活跃粒子峰值（Active Particles）** | `<= 180`（VFX Graph GPU 模拟） | `<= 3,200` |
| **Draw Calls / Batches** | `<= 8 Batches`（SRP Batcher / GPU Instancing） | `<= 60 Batches` |
| **单套资产显存（Texture VRAM）** | 6-Way 流体组 `<= 24 MB`；流光/法阵/噪声组 `<= 6 MB` | 资产池共享复用，禁止按实例复制 |
| **屏幕 Overdraw** | 局部峰值 `<= 6x`，禁止 20+ 层透明片死叠 | GPU 粒子与透明渲染总耗时 `< 1.8 ms @ 1440p` |
| **全屏 GrabPass 禁用** | 禁用重度全屏拷贝，热扭曲/护盾折射按需轻量开关 | 严格控制 Shader 变体数 |

---

## Layer 8：艺术评审闭环（Human-Anchored Art Review Loop）

**彻底废除 AI 闭门自打高分。** 机器仅守工程确定性门禁（SHA256、非 HTML 坏包、分辨率/通道、面数、Draw Calls、零外部依赖）；所有视觉审美强制通过 **三道人工视觉闸门**：

| 闸门 | 触发节点 | 必交交付物 | 人类评审否决红线 |
| :--- | :--- | :--- | :--- |
| **Gate 1：单资产视觉闸门** | Phase 1B（入 Unity 拼装前） | 单资产转盘/播放 MP4 + 关键帧联络图（涵盖 6-Way Flipbook、低模 UV 流光测试、法阵/噪声预览） | 边缘硬裁切、明显跳帧或循环接缝、低清白雾球、UV 拉伸断裂 |
| **Gate 2：灰模节奏闸门** | Phase 2A（Unity 6 异构模块组合初版） | 双光照 12 帧前段 + 12 帧后段演进条（或 Start/Loop/End 三态联络图）+ 60fps 实播 MP4 | 错拍发软、匀速塑料感、火烟割裂、刀光漂浮脱节、护盾糊死角色 |
| **Gate 3：实播终版闸门** | Phase 2B（着色、灯光与并发压测封板） | 双光照 + 双视角终版实播 MP4 + 15~20 异构并发 Profiler 报告 | 过曝白板、暗部死黑、超性能预算、未达商业游戏可用水准 |

---

## 附录：Phase 2 首轮全类型可行性验证矩阵（预告）

为彻底证明本 8 层架构具备**全类型通用扩展性**（而非仅针对单一爆炸调参），Phase 2 将用**同一套 `com.vfxforge.core` 8 层底座**并行跑通 **3 类结构截然不同的异构特效** + **1 组同画风族有界风格迁移**：

1. **异构验证 A（`Burst_Impact` · `OneShot` · `Flipbook_6Way`）**：Dark ARPG 地狱火地面爆炸（2K 64 帧 6-Way 爆体 + 焦痕 Decal + 冲击环 + 碎岩火星）；
2. **异构验证 B（`Slash_Trail` · `OneShot` · `Mesh_Erosion_Scroll` + `Ribbon_Beam_Trail`）**：重刃炽焰半月斩（`vfx_mesh_slash_arc_240` 双层流光侵蚀 + 武器拖尾 + 斩击火花）；
3. **异构验证 C（`Zone_Shield_Aura` · `Start → Loop → End` · `Mesh_Erosion_Scroll` + `Decal_Particle_Swarm`）**：暗黑符文法阵 + Fresnel 能量护盾穹顶（`vfx_mesh_shield_dome` + 旋转法阵 Decal + 上升符文微粒，完整验证展开→持续循环→破碎收尾三态）；
4. **有界风格迁移验证**：在不改动模块骨架与导演节奏的前提下，通过 `StyleProfile` 将上述至少 1 类技能在 Dark ARPG 族内从 **地狱火（Hellfire）** 一键切换为 **暗影腐化（Shadow/Fel）** 或 **冰霜奥术（Frost Arcane）**。
