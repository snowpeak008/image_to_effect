# OpenVFX 工程与 QA 提示词同步协议 v4.0（`VFX_PROMPT_CONTRACT_V4`）

> **版本**：`v4.0`（与 [docs/VFX_STYLE_DESIGN_GRAMMAR.md](VFX_STYLE_DESIGN_GRAMMAR.md) v4.0 强绑定）  
> **适用对象**：统筹管理窗口（派单前校验）、AI 工程执行窗口（Shader / 贴图 / Prefab / Spec 生产）、独立视觉 QA 审图窗口（静帧 & 动图验收）。  
> **核心目的**：彻底杜绝 **“美术文档说一套、工程提示词写另一套、QA 按假清单和伪指标打 9 分”** 的三端割裂问题，确立 **先设计再内容、缺专职 Shader 强制阻塞、视觉一票否决优先（Visual Veto First）** 的铁律。

---

## 1. 三端同步铁律（Single Source of Truth）

1. **唯一真相源**：所有风格造型、专职 Shader、载体、贴图与红线均以 [VFX_STYLE_DESIGN_GRAMMAR.md](VFX_STYLE_DESIGN_GRAMMAR.md) v4.0 第 2 章的 **《Style Contract Card》** 为唯一权威源。
2. **先设计，再内容**：任何新增风格、新增 `expressionMode` 表达方向或变更视觉路线，**必须先同步更新 `VFX_STYLE_DESIGN_GRAMMAR.md` 与本协议**，再向工程窗口和 QA 窗口派单。
3. **强制携带契约键**：每一份工程派单 Brief 与 QA 审图 Brief，**必须显式声明目标 `(targetStyle, expressionMode)` 及其对应的 Card 编号**（如 `Card 2A: ink_wash / wet_diffusion`），严禁只写模糊的“做一个水墨爆炸 / 做一个赛博爆炸”。
4. **严禁伪指标污染 Prompt**：无论工程提示词还是 QA 提示词，**一律禁止**出现 `Mesh Jaccard = 0.000`、“为了不同而禁止共用基础载体”、“图层数越多越好”等工程伪指标。

---

## 2. 工程执行窗口提示词同步协议

### 2.1 工程执行四大铁律

1. **白名单锁定原则**：工程执行器（无论是编写 Python 生成器还是在 Unity 6 中组装 Prefab / Material）**只能选用对应 Style Contract Card 批准的专职 Shader、载体与贴图**。
2. **缺失能力强制阻塞协议（Missing Capability Escalation Rule）**：
   - 在执行过程中，如果发现现有项目**缺失** Card 所要求的专职 Shader 渲染能力（例如湿边聚墨、空间折射 EMP、外黑内热黑体燃烧、哑光暗岩）或缺失核心质感贴图：
   - **必须立即停止拼凑，向上级上报 `blocked`**，写明缺失的具体 Shader / 数学特性 / 贴图资产，**先立项开发专职 Shader 或生产贴图**；
   - **严禁拿不匹配的旧 Shader 硬凑！** 典型严禁硬凑清单：
     - 严禁拿刀光 `VFX_Stylized_InkSlash.shader` 冒充水墨爆炸主体；
     - 严禁拿护盾 `VFX_Mesh_FresnelShield.shader` 套在暗黑碎岩或赛博浮空水晶上；
     - 严禁拿单层 `VFX_Uber_FlowDissolve.shader` 硬撑暗黑外黑内明体积燃烧或赛博透明折射 EMP 球波。
3. **废除资产黑名单硬锁**：以下 v3 遗留错误网格/机制**严禁出现在任何 v4 爆炸 Prefab / Spec 中**：
   - 禁用网格：`vfx_ink_splash_fan.obj`、`vfx_ink_brush_wave.obj`（水墨爆炸禁用）、`vfx_cyber_octa_cage.obj`、`vfx_cyber_laser_beam.obj`、`vfx_cyber_voxel_shard.obj`、`vfx_fantasy_blast_crown.obj`；
   - 禁用效果：全屏灰白放射壁纸式顿帧（高底噪 `InvertedMonoFlash` / `ChromaticTintFlash`）、贴地层开启软粒子深度淡出（`_USE_SOFT_PARTICLES = 1`）。
4. **双光照与实拍自证**：工程窗口交付前必须在 `[Daylight]` 白昼与 `[Darkroom]` 暗室双光环境下完成实拍，并先自行对照对应 Card 的 Visual Veto Redlines 做一轮肉眼自检；自检命中任何否决项的产物**不得提交 QA**。

### 2.2 四大风格 × 6 方向工程白名单/黑名单速查表

| Card | `(targetStyle, expressionMode)` | 强制绑定专职 Shader（批准白名单） | 批准核心贴图与载体 | 绝对禁止（黑名单） |
| :-: | :--- | :--- | :--- | :--- |
| **1A** | `anime_cel` / `volumetric_cel` | `VFX_Stylized_CelExplosion.shader` + 辅助 `VFX_Uber_FlowDissolve.shader` | `vfx_cel_cloud_cluster/sphere`、`vfx_cel_impact_spikes`、`style_cel_comic_spikes`、`style_cel_burst_ring` | 全屏灰白放射壁纸顿帧、软糊低对比烟雾 |
| **1B** | `anime_cel` / `kinetic_comic` | `VFX_Stylized_CelExplosion.shader`（压扁硬切烟片）+ `VFX_Uber_FlowDissolve.shader` | `style_cel_burst_ring`、`style_cel_comic_spikes`、`style_cyber_electric_arc`（漫画色盘）、扁平 Quad、局部速度线 | 圆球大烟堆雷同 1A、全屏灰白壁纸、赛博扫描线 |
| **2A** | `ink_wash` / `wet_diffusion` | **`VFX_Stylized_InkDiffusion.shader`**（主层强制） | `style_ink_cloud_wash`、`style_ink_wispy_smoke`、`noise_curl_turbulence`、软片 Billboard + 贴地平面（`_USE_SOFT_PARTICLES=0`） | `vfx_ink_splash_fan`、`VFX_Stylized_InkSlash`、发光白/金铁丝、贴地软粒子 |
| **2B** | `ink_wash` / `calligraphy_splash` | **`VFX_Stylized_InkDiffusion.shader`**（主层强制） | `style_ink_splatter_burst`、`style_ink_wispy_smoke`、交叉 Quad + 高速细飞墨滴（`_USE_SOFT_PARTICLES=0`） | `vfx_ink_splash_fan`、`vfx_ink_brush_wave`、`VFX_Stylized_InkSlash`、死黑铺满无留白 |
| **3** | `cyber_glitch` / `emp_shockwave` | **`VFX_Stylized_CyberEMP.shader`**（开启 `_USE_SCREEN_REFRACT` 与 `16fps` 故障） | 光滑透明折射半球壳、`style_cyber_electric_arc`、超薄扁平 RGB 故障 Quad 条、`style_cyber_hex_grid` 地面脉冲 | `vfx_cyber_octa_cage`、`vfx_cyber_laser_beam`、`vfx_cyber_voxel_shard`、`VFX_Mesh_FresnelShield`、实心塑料青球 |
| **4** | `dark_fantasy` / `blackbody_combustion` | **`VFX_Stylized_VolumetricCombustion.shader`** + **`VFX_Stylized_DarkRockLit.shader`** + `VFX_URP_Decal_GroundImpact.shader` + `VFX_Distortion_HeatHaze.shader` | 伪球法线/有机体积黑烟火球、`vfx_shattered_rock_chunk`（哑光暗岩+强正重力）、`style_ground_cracks_decal`、热浪壳、漫天余烬 | `vfx_fantasy_blast_crown`、`VFX_Mesh_FresnelShield`（发红橡皮泥碎石）、单层亮火缺黑烟、卡通描边 |

### 2.3 工程执行提示词标准模板（派单直接复制使用）

```markdown
# 工程执行任务：<任务标题>

## 1. 权威设计契约绑定（强制先读）
动手前必须先全文阅读：
- `docs/VFX_STYLE_DESIGN_GRAMMAR.md`（v4.0）对应卡片：<填写 Card 编号，如 Card 2A / 2B / 3 / 4>
- `docs/VFX_PROMPT_CONTRACT_V4.md`（v4.0）

本次目标组合：
- `targetStyle`: `<anime_cel | ink_wash | cyber_glitch | dark_fantasy>`
- `expressionMode`: `<volumetric_cel | kinetic_comic | wet_diffusion | calligraphy_splash | emp_shockwave | blackbody_combustion>`
- 真实对标游戏：<填入对应 Card 的对标游戏名>

## 2. 严格 Shader / 贴图 / 载体白名单与缺失阻塞规则
- **仅允许使用**对应 Style Contract Card 批准的专职 Shader：<列出具体 .shader 文件名>
- **仅允许使用**批准的核心贴图与载体：<列出具体贴图与载体>
- **严禁使用黑名单资产**：<列出对应 Card 严禁复用的旧网格/旧 Shader>
- **缺失能力强制阻塞红线**：如发现所需专职 Shader 尚未实现或缺少关键渲染特性（如湿边聚墨、空间折射、外黑内明黑体燃烧、哑光暗岩），**严禁拿旧 Shader（如 InkSlash / FresnelShield / 单层 FlowDissolve）硬凑**！立即停止并 `ffpane_report(status="blocked")` 请求先立项补 Shader 或贴图。
- **反伪指标声明**：严禁为追求 `Mesh Jaccard=0` 制造反物理怪异模型；允许按物理与美术真实需求合理复用基础载体（如 Quad Billboard、光滑半球壳）。

## 3. 双光照与视觉否决项自检（提交前必做）
1. 所有贴地层必须显式关闭软粒子深度淡出（`_USE_SOFT_PARTICLES = 0`）；
2. 必须在 `[Daylight]` 与 `[Darkroom]` 双光环境下完成实拍，并逐条肉眼核对对应 Card 的 **Visual Veto Redlines**；
3. 若自检命中任意 1 条 Visual Veto Redline，**必须在本窗口内修复至 0 否决项**，不得带伤提交 QA。
```

---

## 3. QA 审图提示词一票否决协议（Visual Veto First Protocol）

### 3.1 彻底杜绝“假高分”的四条 QA 铁律

v3 曾出现 QA 看着“Mesh Jaccard = 0.000、有地裂、有皇冠、图层齐全”就给塑料灯罩碗和浮空水晶塔打出 8.6~9.2 分的严重失职。自 v4.0 起，所有 QA 审图窗口必须遵守：

1. **严禁拿工程指标凑视觉分**：`Mesh Jaccard`、图层数量、粒子数量、脚本是否零报错、Shader 数学是否高级，**全部不计入视觉得分！** 哪怕工程架构满分，只要实拍画面丑或不对味，分数就是 0 分。
2. **肉眼第一印象优先（Blind First-Glance Rule）**：打开实拍静帧与动态品鉴盘 GIF 时，先以**真实玩家 / 高级游戏美术总监**的身份问自己一句：*“如果不看技术说明，只看画面本身，这像《永劫无间》/《无畏契约》/《暗黑 4》/《绝区零》的顶级特效，还是像塑料玩具/机关摆件/廉价贴图？”*
3. **两阶段强制裁决（Visual Veto First）**：
   - **Step 1：Visual Veto Check（否决项盲检）** — 只要命中任意 1 条一票否决红线，**该方向立即锁定 `0 / 10` 分并判定 `VETO REJECT`**，**直接中止该项细评**，绝不允许再用“构图不错 + 架构完整”拉回 7~8 分！
   - **Step 2：对标还原度与四维细评** — **只有当 Step 1 严格 `0 否决项`** 且第一眼观感真实贴合对标游戏气质时，才进入构图/双光照/动效节奏细评。
4. **必须结合动态品鉴盘与静帧双验证**：不仅看单张高潮帧，必须同时审视 `t=0.06~0.10s`（起爆/顿帧）、`t=0.22~0.30s`（高潮主形态）、`t=0.55~1.15s`（消散冷却）及 `Daylight` + `Darkroom` 3×2 品鉴盘 GIF，防止“静帧凑巧好看、动起来僵硬穿帮”或“暗室全屏灰雾逃逸”。

### 3.2 四大风格 Visual Veto Check 强制盲检红线表（命中任意 1 条 = 0 分打回）

| 风格 | 红线编号 | 视觉一票否决现象（肉眼盲检） | 裁决结果 |
| :--- | :---: | :--- | :---: |
| **国风水墨** (`ink_wash`) | `VETO-INK-01` | 出现**塑料尖瓣、刚性黑弯片、蜘蛛腿、枯树枝或杂草状黑细条** | **0 分打回** |
| **国风水墨** (`ink_wash`) | `VETO-INK-02` | 暗室出现**生硬发光白/金铁丝描边**，或墨云暗室死黑完全不可读 | **0 分打回** |
| **国风水墨** (`ink_wash`) | `VETO-INK-03` | 贴地宣纸墨晕隐身消失，或仍拿刀光 `InkSlash` 做爆炸主体 | **0 分打回** |
| **硬核赛博** (`cyber_glitch`) | `VETO-CYBER-01` | 出现**浮空水晶 / 八面体水晶塔 / 垂直立柱机关塔 / 漂浮积木厚砖（绿砖/青砖）** | **0 分打回** |
| **硬核赛博** (`cyber_glitch`) | `VETO-CYBER-02` | EMP 脉冲波成不透明/半实心塑料青球，缺乏透明空间折射与高压折线电弧 | **0 分打回** |
| **硬核赛博** (`cyber_glitch`) | `VETO-CYBER-03` | 暗室出现全屏发灰发脏雾幕，或混入有机火焰云烟/重力下坠碎石 | **0 分打回** |
| **暗黑魔幻** (`dark_fantasy`) | `VETO-DARK-01` | 出现**空心线框碗 / 锯齿塑料灯罩碗（`blast_crown`）/ 单层飘浮火片** | **0 分打回** |
| **暗黑魔幻** (`dark_fantasy`) | `VETO-DARK-02` | 碎石出现护盾发光边框、像**“发红橡皮泥 / 发光塑料块”**或无重力下坠 | **0 分打回** |
| **暗黑魔幻** (`dark_fantasy`) | `VETO-DARK-03` | **缺少外层厚重受光黑灰浓烟压暗**（只剩亮橙火团），或暗室黑烟死黑无体积 | **0 分打回** |
| **日式赛璐璐** (`anime_cel`) | `VETO-CEL-01` | 出现**廉价全屏灰白放射壁纸式顿帧**或粗糙全屏灰白速度线盖住画幅 | **0 分打回** |
| **日式赛璐璐** (`anime_cel`) | `VETO-CEL-02` | 云团退化为软糊半透明烟雾、缺失 3 阶硬切色块与清晰黑描边 | **0 分打回** |
| **日式赛璐璐** (`anime_cel`) | `VETO-KCOMIC-01` | `kinetic_comic` 方向退化成圆球大烟堆，与 `volumetric_cel` 无本质区分 | **0 分打回** |

### 3.3 Stage 2 细评权重与签放线（仅在 0 否决项后生效）

| 评审维度 | 权重 | 核心评分标准 |
| :--- | :-: | :--- |
| **1. 风格纯粹度与真实对标还原** | **35%** | 去掉文字标签后，能否 0.2 秒内联想到对应对标游戏（如《风之杖》/《绝区零》/《永劫无间》/《无畏契约》KAY/O /《暗黑 4》）的真实特效质感 |
| **2. 白昼 / 暗室双光照可读性** | **25%** | 白昼天空下轮廓与主视觉锐利不发白；暗室下主体层次立体通透、无死黑无灰雾洗屏 |
| **3. 动效节奏、物理规律与方向区分度** | **20%** | 起爆/峰值/消散四拍清晰、物理重力与阻尼符合风格；同风格双方向（1A vs 1B、2A vs 2B）在 3×2 品鉴盘中肉眼差异鲜明 |
| **4. 构图、体量平衡与工程洁净度** | **20%** | 0 粉材质、0 方框硬边截断、严格收敛在展台边界内；3×2 品鉴盘 6 槽位视觉体量均衡，无明显塌陷或溢出 |

- **签放线（PASS）**：**全部 6 个方向均达成 `0 否决项`**，且单个方向综合分 **`>= 8.0 / 10`**、全场均分 **`>= 8.5 / 10`**。
- **任意方向命中 >= 1 条否决项**：无论其余方向多好，该方向计 **`0.0` 分**，整盘裁决 **`VETO REJECT`**，必须附带可执行的根因与手术单打回修复。

### 3.4 QA 审图提示词标准模板（派单直接复制使用）

```markdown
# 独立视觉 QA 审图任务：<批次名称，如 v4 6方向爆炸视觉品鉴盘终审>

## 1. 角色与铁律（强制先读）
你是独立第三方高级游戏特效美术总监（只读审图，严禁改代码）。审图前必须先读取：
- `docs/VFX_STYLE_DESIGN_GRAMMAR.md`（v4.0 全部 6 张 Style Contract Cards）
- `docs/VFX_PROMPT_CONTRACT_V4.md`（v4.0 一票否决协议）

**核心纪律**：
- **严禁**把 `Mesh Jaccard`、图层数、粒子数、代码复杂度或工程清单当视觉高分依据！
- **只看实拍图与动图本身**，以对标商业游戏（《风之杖》《绝区零》《永劫无间》《墨境》《无畏契约》《暗黑4》《艾尔登法环》）的真实美术眼光冷酷裁决。

## 2. 必看审图素材清单
- 白昼 / 暗室 3×2 视觉品鉴盘：`TASTING_v4_6directions_daylight_3x2.gif`、`TASTING_v4_6directions_dark_3x2.gif`
- 各关键帧高分静帧：<填入实际路径，至少覆盖起爆/顿帧、高潮峰值、消散阶段与双光照>

## 3. 两阶段强制审图流程（严禁跳过 Step 1！）
### Step 1：Visual Veto Check（否决项盲检）
逐槽位检查以下一票否决红线，逐条输出 `[PASS]` 或 `[VETO FAIL]` 并附实拍肉眼证据：
1. `ink_wash`（2A/2B）：是否出现塑料尖瓣 / 刚性黑弯片 / 蜘蛛腿 / 发光铁丝 / 地晕隐身 / `InkSlash` 做爆炸主体？
2. `cyber_glitch`（3）：是否出现浮空水晶 / 立柱机关塔 / 漂浮积木厚砖 / 实心青塑料球 / 全屏暗室灰雾？
3. `dark_fantasy`（4）：是否出现空心线框碗 / 锯齿灯罩碗 / 发红橡皮泥碎石 / 缺外层厚重黑烟压暗 / 暗室死黑？
4. `anime_cel`（1A/1B）：是否出现廉价全屏灰白放射壁纸式顿帧 / 软糊烟雾 / 1B 退化成圆球堆？

**裁决硬规则**：命中任意 1 条 `[VETO FAIL]` 的方向直接判定 **`0 / 10`（VETO REJECT）**，严禁给和稀泥分数，直接追踪根因并开具可执行修复单！

### Step 2：对标还原度与四维细评（仅限 0 否决项的方向）
对通过 Step 1 的方向，按 35% 对标还原 + 25% 双光照可读 + 20% 节奏物理与区分度 + 20% 构图体量打分；全部方向 0 否决项且单项 >= 8.0、均分 >= 8.5 方可签发 **PASS**。

## 4. 强制报告输出结构
报告必须包含：
1. **最终裁决**（`PASS` / `VETO REJECT` / `REWORK`）与 **6 方向 Visual Veto 盲检汇总表**；
2. **分槽位肉眼审阅与四维评分表**（命中否决项者直接记 `0.0 / VETO FAIL`）；
3. **根因核验与精准修复单**（对所有未通过项定位到具体 Shader / 贴图 / Prefab 参数，若缺专职 Shader 能力须明确建议立项补 Shader）。
```

---

## 4. 统筹管理窗口派单前「5 点三端同步预检清单」

在开启任何新一轮工程或 QA 窗口前，统筹管理者必须核对以下 5 条（全部打勾方可派单）：

- [ ] **设计先行**：目标 `(targetStyle, expressionMode)` 是否已在 `docs/VFX_STYLE_DESIGN_GRAMMAR.md` v4.0 中拥有完整的 4 栏 Style Contract Card？
- [ ] **专职底座就绪**：该 Card 绑定的专职 Shader 与核心英雄贴图是否已存在于仓库？若不存在，是否已先立项开发专职 Shader/贴图而非让内容窗口硬凑？
- [ ] **黑名单已显式注入**：工程 Brief 中是否已明确禁用了 v3 废除网格、错配 Shader 与廉价全屏灰白壁纸顿帧？
- [ ] **无伪指标残余**：工程与 QA Brief 中是否已彻底清除 `Mesh Jaccard = 0.000` 等机械指标？
- [ ] **Visual Veto 已前置**：QA Brief 是否强制要求先执行 Stage 1 否决项盲检（命中即 0 分打回），并同时交付白昼 + 暗室 3×2 视觉品鉴盘？
