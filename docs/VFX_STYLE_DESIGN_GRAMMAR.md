# OpenVFX 风格化内容设计语法规范（`VFX_STYLE_DESIGN_GRAMMAR`）

> **架构定位**：Layer 1 语义意图（`vfx_intent.v1.json`）→ **风格设计导演（Style Design Director，`tools/vfxpkg/style_director.py`）** → Layer 2 跨引擎标准包（`.vfxbundle/vfx_spec.v1.json`）  
> **配套 Schema**：[vfx_intent.v1.schema.json](schemas/vfx_intent.v1.schema.json) | [vfx_spec.v1.schema.json](schemas/vfx_spec.v1.schema.json)  
> **核心铁律**：**风格化不是换皮（Re-skinning），而是按对应美术风格的造型语法、节奏物理、材质契约与负空间法则，从零重构整个特效的结构拓扑。**

---

## 1. 为什么必须采用「两层架构」告别浅层换皮

传统的“预设换色”方案（如仅在材质层替换色盘或贴图）存在结构性死穴：当基础配方由“圆滚滚的体积云球 + 圆形冲击波”构成时，无论把颜色改成赛博青紫还是水墨黑白，玩家看到的依然是一颗**染了色的卡通云球**——剪影错误、运动物理错误、节奏语言错误、负空间节奏错误。

OpenVFX v3 正式确立 **工业级两层分离架构**：

```text
┌────────────────────────────────────────────────────────────────────────────┐
│ Layer 1：语义设计意图层（vfx_intent.v1.json）                               │
│  • 只描述玩法与叙事需求：品类(archetype)、半径、高度、时长、峰值时刻、       │
│    节奏节拍(anticipation/impact/sustain/decay)、元素倾向、攻击性、光照环境  │
│  • 严禁锁死任何具体网格、贴图、Shader 或颜色配方                            │
└────────────────────────────────────┬───────────────────────────────────────┘
                                     ▼
┌────────────────────────────────────────────────────────────────────────────┐
│ Style Design Director（tools/vfxpkg/style_director.py）                    │
│  • 根据目标美术风格的设计语法，调用各自独立的拓扑构建器（Builder）           │
│  • 重新设计：图层数量与职责、异形 3D 网格选型、主视觉与程序化贴图组合、      │
│    Shader Contract、startDelay 节拍、重力/阻力/速度曲线、Impact Frame      │
└────────────────────────────────────┬───────────────────────────────────────┘
                                     ▼
┌────────────────────────────────────────────────────────────────────────────┐
│ Layer 2：标准跨引擎执行层（<effect>.vfxbundle/vfx_spec.v1.json）            │
│  • 4 套风格产出 4 份结构拓扑彻底不同的标准 OpenVFX v1.0 资产包              │
│  • 100% 通过 bundle_validator.py（0 Errors, 0 Warnings）                   │
│  • 同步附带 design_rationale.md 记录设计推理与反换皮校验签名                │
└────────────────────────────────────────────────────────────────────────────┘
```

### 六大设计轴（Six Design Axes）

每种美术风格都必须沿以下 **6 条正交设计轴** 独立立法，任何两套风格之间不允许共享同一套“基底骨架 + 调色参数”：

1. **剪影与几何拓扑（Silhouette & Geometry Topology）**：核心体积如何构成（凸包云簇 / 非对称泼墨扇面 / 多面棱晶与体素块 / 焦坑裂地与火焰皇冠）。
2. **节奏节拍与顿帧（Rhythm, Timing Beats & Impact Frame）**：蓄力内缩、爆发顿帧风格（黑白反相 / 宣纸留白 / RGB 色散 / 纯物理冲击）、弹性过冲或方波脉冲、残影消散曲线。
3. **运动物理与空间仿真（Motion Physics & Simulation）**：重力系数（负浮力 / 零重力离散 / 真实强重力抛物线）、速度衰减曲线、空气阻力、旋转与对齐方式（`local` / `velocity` / `world` / `view`）。
4. **Shader 契约与材质架构（Shader Contract & Blend Architecture）**：每个图层选用的 OpenVFX `shaderContract`、混合模式、剔除策略、溶解边缘锐度与明暗场景双通机制。
5. **贴图选型与纹理语言（Texture & Pattern Vocabulary）**：英雄级风格主视觉贴图（`stylized-hero-textures/`）与数学无缝程序化贴图（`proc-textures/`）的语义搭配。
6. **色彩、反差与负空间（Color, Contrast & Negative Space）**：高亮主色、暗衬描边、破局点睛色、留白比例，以及白昼/暗室双环境可读性保障。

---

## 2. 四大主流美术风格 VFX 内容设计语法

---

### 风格一：`anime_cel`（日漫 / 潮酷二次元赛璐璐）

> **OpenVFX `styleProfile` 映射**：`anime_cel`  
> **视觉气质**：作画张力、手绘漫画硬切块面、夸张蓄力与骤然弹性过冲（Snap Overshoot）、强轮廓暗衬与黑白反相顿帧。

#### 六大设计轴规范
1. **剪影与几何拓扑**：
   - **核心爆发**：3D 漫画尖刺星核（`vfx_cel_impact_spikes.obj`）作为第一帧炸裂穿刺剪影；
   - **主体积云团**：粗黑外描边硬边体积云簇（`vfx_cel_cloud_cluster.obj` + `vfx_cel_cloud_sphere.obj`），通过多颗非均匀球簇叠出作画感“卡渲烟花团”；
   - **冲击波环**：双层漫画硬边星芒环与爆炸轮廓（`vfx_polar_shock_disc.obj` 搭配 `style_cel_burst_ring.png` / `style_cel_comic_spikes.png`）；
   - **刀光品类（`melee_slash`）**：厚实硬边斩击弧带（`vfx_ink_swept_ribbon.obj` 经 `cel_mesh_explosion` 硬色阶重塑）+ 放射状漫画尖刺爆发（`vfx_cel_impact_spikes.obj`）+ 星芒爆闪与硬切火星。
2. **节奏节拍与顿帧**：
   - `0.00 ~ 0.06s`：**极短蓄力内缩（Anticipation Pinch）**——星核由 `1.25` 极速内缩至 `0.35` 聚能；
   - `0.06 ~ 0.13s`：**漫画高反差爆闪（Impact Frame: `InvertedMonoFlash`）**——2 拍黑白反相速度线顿帧 + 轻微镜头震动；
   - `0.06 ~ 0.35s`：**骤然弹性过冲膨胀（Snap Overshoot）**——云簇在 0.12s 内从 `0.15` 猛冲到 `1.32` 再回弹稳住至 `1.05`；
   - `0.35 ~ 1.60s`：**大圆弧硬切消散（Hard-Cut Circular Erosion）**——阶梯式破洞溶解（`dissolveSoftness <= 0.03`），干脆利落不拖泥带水。
3. **运动物理与空间仿真**：
   - 主体积云簇采用**轻微上升浮力（`gravity = -0.35`）+ 强空气阻力（`drag = 3.2`）**，初速快而瞬间刹停，形成作画定格般的“爆开即凝固”体积感；
   - 漫画星芒火花使用速度拉伸（`alignment = velocity`, `stretchedLengthScale = 2.8`），沿球面放射飞溅。
4. **Shader 契约与材质架构**：
   - 主云簇与尖刺核：`cel_mesh_explosion`（`blendMode: alpha`, `cullMode: back`, `celBands: 3`, `bandSharpness: 0.94`, `outlineWidth: 0.065`, `dissolveSoftness: 0.025`, `vertexDispAmp: 0.12`）；
   - 星芒冲击环：`flow_dissolve`（`blendMode: alpha`, `cullMode: off`, 锐利硬边阈值）；
   - 闪核与速度线：`flow_dissolve`（`blendMode: additive`, 高 HDR 爆闪）。
5. **贴图选型**：
   - 英雄贴图：`style_cel_comic_spikes.png`、`style_cel_burst_ring.png`；
   - 程序化贴图：`noise_fbm_cloud.png`、`noise_warped_flame.png`、`dissolve_organic_fire.png`、`mask_radial_sharp_core.png`、`lut_fire.png`（或按元素匹配 `lut_ice` / `lut_lightning`）。
6. **色彩、反差与负空间**：
   - 严格 3 阶明度分层：白热高光（`#FFF8DC`）→ 饱和暖橙/绯红中调（`#FF5A1F`）→ 深紫褐暗面（`#33152A`）+ 极深墨紫描边（`#120816`）；白昼下靠粗黑描边与实色 Alpha 极为锐利，暗室下靠 HDR 核提亮。

#### 反模式与严禁项（Anti-Patterns）
- **严禁**软糊高透明云雾（`dissolveSoftness > 0.08` 或低对比高斯模糊烟团）；
- **严禁**慢吞吞的线性渐变膨胀/线性淡出（必须有蓄力压缩与弹性过冲曲线）；
- **严禁**纯暗底 Additive 叠糊导致白昼场景完全看不见轮廓；
- **严禁**使用写实裂地焦坑或赛博全息扫描线破坏二次元平面块面语言。

---

### 风格二：`ink_wash`（国风水墨写意）

> **OpenVFX `styleProfile` 映射**：`ink_wash`  
> **视觉气质**：东方书法笔意、计白当黑的负空间留白、枯笔飞白拉丝、焦墨厚重与一抹朱砂/鎏金破局。

#### 六大设计轴规范
1. **剪影与几何拓扑**：
   - **绝对禁用圆球云团！** 核心爆发由**非对称多层泼墨扇面（`vfx_ink_splash_fan.obj`）**构成，呈现笔锋横扫甩出的扇形张力与大面积留白缺口；
   - **贴地墨浪**：使用贴地挥毫墨浪弧带（`vfx_ink_brush_wave.obj`）贴近地表呈非闭合半圆/双弧旋扫，而非封闭正圆环；
   - **飞白主爆发与墨点**：主爆发面片使用 `style_ink_splatter_burst.png`（水平与多倾角交错），配合高速甩出的拉伸飞墨滴（`stretched_billboard`）与一抹极克制的**高饱和朱砂/鎏金破局核**（`vfx_ink_swept_ribbon.obj` 短弧笔锋）；
   - **刀光品类（`melee_slash`）**：主挥砍焦墨飞白弧带（`vfx_ink_swept_ribbon.obj`）+ 贴地泼墨余波扇面（`vfx_ink_brush_wave.obj`）+ 笔触飞墨甩滴 + 朱砂金锋线。
2. **节奏节拍与顿帧**：
   - `0.00 ~ 0.08s`：**凝墨一点蓄势（Ink Gathering Stillness）**——画面保持极克制留白，中心仅一滴浓墨与微弱金芒凝聚；
   - `0.08 ~ 0.28s`：**挥毫骤然泼墨飞白爆发 + 水墨顿帧（Impact Frame: `WhiteInkFlash`）**——宣纸负空间白闪顿帧（0.07s），扇面与墨浪瞬间甩开；
   - `0.28 ~ 1.60s`：**宣纸横向慢晕染与枯笔拉丝渐隐**——泼墨主体沿 U/V 缓慢横向晕开，边缘按枯笔纤维纹理撕裂渐隐，朱砂金芒先收、焦墨后散。
3. **运动物理与空间仿真**：
   - 泼墨扇面与墨浪采用**定向旋转挥毫（`angularVelocity` 强单向扫动）+ 极低重力（`gravity = 0.08`）+ 渐进阻尼（`drag = 2.4`）**，模拟毛笔运笔的“起势疾、收笔沉”；
   - 飞墨点带微弱重力下坠（`gravity = 0.65`）且速度拉伸（`stretchedLengthScale = 3.2`），落势如墨汁甩落宣纸。
4. **Shader 契约与材质架构**：
   - 泼墨扇面、墨浪与刀光主弧：`ink_slash`（`blendMode: alpha`, `cullMode: off`, `inkSharpness: 0.90`, `edgeCutoff: 0.34`, `inkRimGlow: 0.38`, `accentIntensity: 3.4`）；
   - 宣纸横向晕染副层与飞墨滴：`ribbon_trail` / `flow_dissolve`（`blendMode: alpha`, 暗焦墨 `#080A0E` 实色主体 + 银灰 Rim 保暗室轮廓）；
   - 朱砂/鎏金破局核：`ink_slash`（高 `accentIntensity`，单锋流金）。
5. **贴图选型**：
   - 英雄贴图：`style_ink_splatter_burst.png`、`style_ink_brush_slash.png`；
   - 程序化贴图：`noise_streak_vertical.png`（枯笔飞白拉丝核心）、`noise_curl_turbulence.png`（宣纸晕染流场）、`dissolve_organic_fire.png`（干笔撕裂消散）、`mask_trail_taper.png`、`mask_radial_sharp_core.png`。
6. **色彩、反差与负空间**：
   - 主体 80% 为五色墨阶（焦墨 `#06080C`、浓墨 `#141922`、淡墨灰 `#4A5260`），**仅 10%~15% 面积使用高饱和朱砂红（`#E82A1E`）或鎏金（`#F2B830`）作破局点睛**；
   - 暗室场景靠 Shader 内置 `inkRimGlow`（冷宣纸银边 `#CBD6E4`）自动勾出墨形，保证黑白背景双通；
   - 刻意保留至少 35% 以上的不对称负空间缺口，绝不堆满画面。

#### 反模式与严禁项（Anti-Patterns）
- **绝对严禁**引用 `vfx_cel_cloud_sphere`、`vfx_cel_cloud_cluster` 或任何球状体积烟团；
- **严禁**使用现代几何硬框、六边形网格、赛博扫描线或机械十字准星；
- **严禁**高饱和五彩霓虹铺满全屏（丧失“计白当黑”的留白意境与一抹破局克制感）；
- **严禁**用对称正圆球爆炸替代非对称挥毫扇面构图。

---

### 风格三：`cyber_glitch`（硬核赛博 / 电子数据崩解）

> **OpenVFX `styleProfile` 映射**：`cyber_glitch`  
> **视觉气质**：冷峻精密几何、全息线框锁定、方波抽帧脉冲、RGB 色散故障、无重力离散体素数据崩解。

#### 六大设计轴规范
1. **剪影与几何拓扑**：
   - **绝对禁用任何有机烟雾或圆球云团！** 核心由**双层切面八面体棱晶核（`vfx_cyber_octa_cage.obj`）**正反差速旋转构成；
   - **真六边形硬边雷达扫描环**：使用硬边六角棱环（`vfx_cyber_hex_ring.obj`）与六边形蜂窝贴图（`style_cyber_hex_grid.png`）替代任何圆形冲击波；
   - **垂直交叉激光切柱**：使用多轴向切割光束柱（`vfx_cyber_laser_beam.obj`）形成坐标轴十字能量击穿；
   - **立体数据块崩解**：沿三维爆发弹射的硬边体素碎片（`vfx_cyber_voxel_shard.obj`），构成电子数据解体尾迹；
   - **刀光品类（`melee_slash`）**：激光数据刃弧（`vfx_cyber_hex_ring.obj` 半弧切面 + `vfx_cyber_laser_beam.obj` 能量切线）+ 沿斩击轨迹离散抛出的体素数据块（`vfx_cyber_voxel_shard.obj`）+ 全息扫描故障残影。
2. **节奏节拍与顿帧**：
   - `0.00 ~ 0.06s`：**瞬时全息线框锁定位**——八面体棱晶与六边雷达环 0.05s 极速方波展开定位；
   - `0.06 ~ 0.13s`：**RGB 色散故障顿帧（Impact Frame: `ChromaticTintFlash`）**——电青/洋红 3-tap 色散闪烁 + 高频短微震；
   - `0.06 ~ 0.55s`：**阶梯抽帧感电子方波脉冲**——`scaleOverLifetime` 与 `emissionOverLifetime` 采用阶梯状多脉冲关键帧（如 `0.15→1.18→0.92→1.12→0.98`），配合高频率水平扫描线（`scanlineFreq: 56~72`）与故障错位（`glitchStrength: 0.42`）；
   - `0.55 ~ 1.60s`：**无重力离散弹射与扫描线擦除解体**——体素数据块零重力飘散并沿晶格阈值硬切擦除。
3. **运动物理与空间仿真**：
   - **全层严格零重力（`gravity = 0.0`）**，数据块初速急促、中段强线性阻尼刹停悬浮（`drag = 4.2`），最后按数字晶格硬切消隐；
   - 八面体双层棱晶反向匀速自旋（`angularVelocity` 恒定对称角速度），体现程序化机械精密感。
4. **Shader 契约与材质架构**：
   - 六边形雷达环与全息光束：`cyber_polar`（`usePolarUv: true`, `useScanlines: true`, `useGlitch: true`, `scanlineFreq: 64.0`, `chromaticOffset: 0.016`, `glitchStrength: 0.42`, `backplateStrength: 0.65` 保白昼可读性）；
   - 双层八面体棱晶核：`fresnel_shield`（`blendMode: alpha`, `cullMode: off`, 强硬边 Fresnel 线框轮廓 + 深色全息内衬）；
   - 体素数据块：`cyber_polar`（`blendMode: alpha_clip` 或 `alpha` 硬切晶格溶解 `dissolveSoftness: 0.01`）。
5. **贴图选型**：
   - 英雄贴图：`style_cyber_hex_grid.png`；
   - 程序化贴图：`noise_voronoi_cells.png`（数字晶格/数据块切分）、`dissolve_crystalline_ice.png`（硬边几何折线溶解）、`noise_streak_vertical.png`（激光与故障条纹）、`mask_shockwave_ring.png`、`lut_lightning.png` / `lut_ice.png`。
6. **色彩、反差与负空间**：
   - 主色为冷电青（`#00F0FF`）与故障洋红（`#FF1F8E`）强互补撞色，配合深靛黑全息底衬（`#08111F`, `backplateStrength >= 0.55`）确保白昼环境下扫描线与棱晶线框依然锐利清晰，绝不发白融进天空。

#### 反模式与严禁项（Anti-Patterns）
- **绝对严禁**引用 `vfx_cel_cloud_sphere`、`vfx_cel_cloud_cluster` 或任何有机烟雾/火焰球；
- **严禁**使用普通圆环贴图或有机火焰噪声（`noise_warped_flame.png` / `noise_fbm_cloud.png`）替代六边形硬边与晶格噪声；
- **严禁**出现自然重力下坠碎石或柔和火焰羽化溶解（`dissolveSoftness > 0.04`）；
- **严禁**使用水墨笔触或漫画黑粗描边。

---

### 风格四：`dark_fantasy`（暗黑魔幻 / 厚重写实风格化）

> **OpenVFX `styleProfile` 映射**：`stylized_pbr`（OpenVFX v1.0 Schema 标准映射，并在 `metadata.designMetadata.targetStyle` 中显式标注 `"dark_fantasy"`）  
> **视觉气质**：物理重量感、撕裂地表与熔岩余烬、厚重烟火层次、真实抛物线碎石弹道与空气热浪折射。

#### 六大设计轴规范
1. **剪影与几何拓扑**：
   - **URP 深度重建裂地焦坑（`decal_projector`）**：贴合地表的焦黑裂坑与白热熔岩缝隙（`ground_decal` + `style_ground_cracks_decal.png`），为整场爆炸奠定不可动摇的“砸地重量感”；
   - **撕裂火焰冲击皇冠（`vfx_fantasy_blast_crown.obj`）**：向上炸裂绽放的锯齿状火焰皇冠壳体，形成极具侵略性的暗黑爆发剪影；
   - **重力抛物线崩裂玄武岩块（`vfx_shattered_rock_chunk.obj`）**：棱角分明的焦灼碎岩，按真实重力抛物线高速崩飞并翻滚坠地；
   - **灼热空气折射热浪壳（`distortion_shell`）**：基于 `vfx_spiral_vortex_shell.obj` + `heat_haze` 扭曲背景画面，产生强烈的高温空气震荡实感；
   - **升腾炙热余烬与厚重灰烟**：底层厚重灰炭烟雾（`flow_dissolve`, `blendMode: alpha`, 低明度深灰褐）+ 向上缓慢漂浮旋升的炙热火星余烬 + 爆发点光源（`point_light`）实时照亮地表。
   - **刀光品类（`melee_slash`）**：撕裂暗火重刃弧（`vfx_spiral_vortex_shell.obj` 扭曲斩波 + `vfx_fantasy_blast_crown.obj` 破空炎冠）+ 沿地劈裂熔岩焦痕贴花（`decal_projector`）+ 空气热浪折射（`heat_haze`）+ 崩溅灼热碎屑与升腾火星。
2. **节奏节拍与顿帧**：
   - `0.00 ~ 0.18s`：**重击砸地瞬发裂坑与火焰冲击皇冠**——地面裂纹瞬时点亮至白热峰值，冲击皇冠猛然张开，点光源高能闪耀；**不使用轻浮漫画全屏黑白闪**（保持写实厚重沉浸感，或仅用极低强度相机震动）；
   - `0.10 ~ 0.85s`：**真实重力抛射碎岩与热浪壳扩张**——玄武岩块受重力抛物线起落，空气热浪壳向外推移扭曲背景；
   - `0.85 ~ 1.80s`：**熔岩由白热缓慢冷却为暗炭余烬 + 升腾火星与余烟**——地裂贴花持续留存并缓慢降温，余烬借热对流缓慢上升。
3. **运动物理与空间仿真**：
   - **玄武岩块强正重力（`gravity = 2.6`）** + 初始高速爆发（`speed = [6.0, 11.5]`）+ 真实三维翻滚（`angularVelocity = [-320, 320]`），体现沉重质量感；
   - **炙热火星余烬负重力热升腾（`gravity = -0.55`）+ Curl 湍流扰动（`noiseStrength = 0.85`）**；
   - **厚重灰烟缓慢抬升（`gravity = -0.22`, `drag = 1.6`）**，生命周期长，承托火光不发飘。
4. **Shader 契约与材质架构**：
   - 地面裂坑：`ground_decal`（`blendMode: alpha`, `cullMode: front`, `projectionMode: depth_volume`, `crackThreshold: 0.36`, `coolDownProgress` 随时间演化）；
   - 火焰冲击皇冠与厚重烟火：`flow_dissolve`（`blendMode: alpha` 承重灰烟 + `blendMode: additive` 炙热熔岩边，`dissolveSoftness: 0.14`, 焦灼亮边 `edgeWidth: 0.12`）；
   - 崩裂碎岩：`fresnel_shield` 或 `flow_dissolve`（`blendMode: opaque` / `alpha`, 暗黑玄武岩本体 + 炙热裂边 Fresnel）；
   - 热浪壳：`heat_haze`（`distortStrength: 0.045`, `chromaticOffset: 0.006`, `depthAwareDistortion: true`）。
5. **贴图选型**：
   - 英雄贴图：`style_ground_cracks_decal.png`；
   - 程序化贴图：`noise_warped_flame.png`、`noise_voronoi_cracks.png`、`noise_curl_turbulence.png`、`distort_rg_turbulence.png`、`dissolve_organic_fire.png`、`mask_radial_soft_glow.png`、`mask_radial_sharp_core.png`、`lut_fire.png` / `lut_shadow.png`。
6. **色彩、反差与负空间**：
   - 遵循黑体辐射冷却梯度：白热核心（`#FFF3D1`）→ 熔岩金橙（`#FF5E14`）→ 暗血红余烬（`#8C1508`）→ 焦黑玄武岩与炭灰烟（`#181414` / `#2A2422`）；
   - 以大面积深暗焦烟与地表焦坑压住白昼亮度，以高动态熔岩裂纹和点光源撑起暗室层次。

#### 反模式与严禁项（Anti-Patterns）
- **严禁**使用漫画粗黑描边（`outlineWidth > 0` 的赛璐璐轮廓）或 3 阶离散卡通色块（`cel_mesh_explosion`）；
- **严禁**使用赛博全息扫描线、六边形雷达网或 RGB 故障条纹；
- **严禁**出现悬浮无重力碎石块（`gravity <= 0` 的岩石粒子违背厚重写实物理底线）；
- **严禁**缺少地面交互层（`burst_explosion` 必须包含 `ground_decal` 裂地焦坑与 `heat_haze` 空气热浪）。

---

## 3. 四套爆炸设计结构差异矩阵（`burst_explosion` 对比）

下表直观证明：从**同一份** `intent_burst_explosion.json` 出发，Style Design Director 编译出的 4 份 `.vfxbundle` 在结构拓扑上是 **4 个彻底不同的特效设计**，而非换皮：

| 设计维度 | `anime_cel`（日漫赛璐璐） | `ink_wash`（国风水墨写意） | `cyber_glitch`（硬核赛博崩解） | `dark_fantasy`（暗黑魔幻厚重） |
| :--- | :--- | :--- | :--- | :--- |
| **Schema `styleProfile`** | `anime_cel` | `ink_wash` | `cyber_glitch` | `stylized_pbr` |
| **核心 3D 网格拓扑** | `vfx_cel_impact_spikes`<br>`vfx_cel_cloud_cluster`<br>`vfx_cel_cloud_sphere`<br>`vfx_polar_shock_disc` | `vfx_ink_splash_fan`<br>`vfx_ink_brush_wave`<br>`vfx_ink_swept_ribbon` | `vfx_cyber_octa_cage`<br>`vfx_cyber_hex_ring`<br>`vfx_cyber_laser_beam`<br>`vfx_cyber_voxel_shard` | `vfx_fantasy_blast_crown`<br>`vfx_shattered_rock_chunk`<br>`vfx_spiral_vortex_shell` |
| **核心 Shader 契约组合** | `cel_mesh_explosion`<br>`flow_dissolve` | `ink_slash`<br>`ribbon_trail`<br>`flow_dissolve` | `fresnel_shield`<br>`cyber_polar` | `ground_decal`<br>`flow_dissolve`<br>`heat_haze`<br>`fresnel_shield` |
| **标志性英雄贴图** | `style_cel_comic_spikes`<br>`style_cel_burst_ring` | `style_ink_splatter_burst`<br>`style_ink_brush_slash` | `style_cyber_hex_grid` | `style_ground_cracks_decal` |
| **主层运动物理** | 轻负重力 `-0.35` + 高阻尼 `3.2`（爆开急刹定格） | 极低重力 `0.08` + 单向挥毫扫转 + 落墨 `0.65` | 严格零重力 `0.0` + 离散高速急停悬浮 `4.2` | 强正重力碎岩 `+2.6` + 热升腾余烬 `-0.55` |
| **节奏与顿帧设计** | `0.00~0.06s` 内缩蓄力 → `InvertedMonoFlash` 黑白反相顿帧 → 过冲硬切 | `0.00~0.08s` 凝墨留白 → `WhiteInkFlash` 宣纸白闪顿帧 → 横向慢晕染 | `0.00~0.05s` 全息线框锁定 → `ChromaticTintFlash` 色散顿帧 → 方波脉冲擦除 | `0.00s` 瞬发裂坑与炎冠 → 物理微震无卡通闪屏 → 熔岩慢冷却余烬 |
| **特殊图层类型** | `mesh_emitter` + `billboard_emitter`(stretched) + `point_light` | `mesh_emitter` + `ribbon_trail` + `billboard_emitter`(stretched) | `static_mesh`(交叉激光) + `mesh_emitter`(双层棱晶/体素) + `point_light` | `decal_projector`(裂地焦坑) + `distortion_shell`(热浪) + `mesh_emitter`(碎岩/炎冠) + `point_light` |
| **严禁复用的反模式** | 软糊烟雾 / 线性慢淡出 | 任何圆球云团 (`cloud_sphere/cluster`) / 几何硬框 | 任何有机烟云 / 圆环 / 重力下坠 | 漫画描边 / 扫描线 / 无重力悬浮碎石 |

---

## 4. 自动化“反换皮”工程门禁规范

为防止未来迭代中退化回“改参数换色”，`tools/vfxpkg/test_style_director.py` 强制执行以下机器验证门禁：

1. **几何拓扑独立性门禁**：同一意图下任意两种风格的引用 Mesh 集合两两 **Jaccard 相似度 `< 0.25`**（爆炸品类目标为 `0.00`，即完全零共用网格）。
2. **风格禁令红线门禁**：`ink_wash` 与 `cyber_glitch` 爆炸包中 `vfx_cel_cloud_sphere`、`vfx_cel_cloud_cluster` 引用率必须严格为 **0%**；`dark_fantasy` 爆炸必须包含 `ground_decal` + `heat_haze` + 正重力刚体碎块；`cyber_glitch` 爆炸全粒子层重力必须为 `0.0`。
3. **材质契约与物理多样性门禁**：4 套风格的 `shaderContract` 集合、图层数/职责组合、核心重力/延迟/渲染模式指纹必须两两不同。
4. **跨引擎协议零警告门禁**：所有生成的 `.vfxbundle` 必须 100% 通过 `tools/vfxpkg/bundle_validator.py` 校验，达到 **0 Errors, 0 Warnings**。
