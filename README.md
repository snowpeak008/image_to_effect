# Image to Smart — Unity 6 商业生产级 VFX 与跨引擎 OpenVFX 工作流 (v8.2)

面向 **Unity 6 (`6000.3.24f1`) + URP 17** 的 **商业生产级实时特效与跨引擎 OpenVFX 内容设计管线**：在 v1~v4 无序列帧程序化多风格底座、v5/v5.5 离线 6-Way 流体管线与 v7 初代真 3D 体积原型之上，**v8.2 在诚实复盘 v7“宏观火短烟长不外扩 + 地表比例失调”（原 AI 自评 8.3 → 人类复盘重锚 `6.2 / 10`）教训并升级反虚高审图 Skill 铁律 5 四红线（5A/5B/5C/5D）后，完整跑通 `v7 (6.2 教训) → v8.1 R1 (7.3 铁面 REWORK) → v8.2 R2 (8.3 / 10 PASS SIGN-OFF)` 真反虚高闭环**，落地「耦合双场火缩烟扩 + `64³` 无缝 3D 噪声 + 零 IGN 半调噪点（84 步自适应壳层 + 2 步二分精化）+ 正交 3D Domain Warping + 地表 `1:1.0~1.3` 严密空间咬合」纯代码自研实战技能真 3D 体积爆炎（`FX_V8_DarkFantasy_CombatBlast`），全包累计 **14 套 SRP Batcher 兼容 URP 17 Shader（2 Production + 8 Stylized + 4 Core）**，实现明暗双环境与实战庭院可交付、跨项目 UPM 本地复用、资产与代码严格分离。

> **当前里程碑（v8.2 — 干脆利落实战技能双场真 3D 体积爆炎 `FX_V8_DarkFantasy_CombatBlast`，升级版 5D 人类红线独立复审 `PASS · 8.3 / 10`）**：
> - **v8.2 双场真 3D 体积爆炎与真反虚高闭环（EditMode `39 / 39` 全绿，100% 兼容 v7）**：直面 `v7 (6.2 / 10)` 火光短小无收缩、烟云锁框死扛 1.72s 黑墙、7m 浮云顶 3.4m 小坑与 768px IGN 斜网噪点的五大宏观与微工艺教训，在 `VFX_Production_VolumetricBlast3D.shader`（SRP Batcher 55/55 全对齐，`fxc.exe /WX` **32/32 变体 0 警告 0 错误**）与 `VfxVolumetricBlastDriver.cs`（Unity 6000.3.24f1 + URP 17 实编译 0 警告 0 错误）中首创 **单一体积耦合双场「饱满火球 `0.05~0.24s` 爆发 → `0.24~0.72s` 慢剥离再加速向心收缩 × 烟云反向径向真外扩 `1.30~1.36x`（驱动层 `1.63x`）并质量守恒平滑变稀于 `1.38~1.45s` 干脆清屏」**，同步升级 **`64³` 无缝周期 3D 噪声（`42.58 ms`）+ 零 IGN 半调噪点（84 步自适应壳层 + 2 步二分精化）+ 正交 3D Domain Warping**（768px 高频棋盘指标 `0.375~0.494` 全线优于 2K 预烘焙基线 `v5.5 (0.527)`，彻底打破 45° 斜带），并在 Combat Courtyard 达成 `4.2m` 焦坑 + 极坐标湍流撕裂冲击波（告别 MOBA 扁平黄圈）+ 32 簇可见贴地 Base Surge 尘裙 + 大块玄武岩飞石 + 贯穿 `0.10~1.20s` 火星余烬 + `+133.4%` 动态点光的 **`1:1.0~1.3` 严密空间咬合**；升级版反虚高审图 Skill 四红线（5A/5B/5C/5D）成功在 R1 铁面打回 **`7.3 / 10 REWORK`**，并在 R2 实测复验三项硬伤全部清零后签放 **`8.3 / 10 PASS (SIGN-OFF)`**（36 帧 @ 20fps `1.80s` 严格 `0.000000` 闭环），同时坦诚记录 3 项冲刺 `8.7+` 的 P1 精修空间；
> - **v7 初代真 3D 体积原型历史复盘（人类重锚 `6.2 / 10` 反虚高教训）**：成功完成 100% 原创 URP 17 多瓣融合真 3D 光线步进破冰，但当年 AI 审图虚高给出 `8.3 / 10` 掩盖了 5 大宏观短板（火光短小无非线性收缩、烟团原地锁框死扛 1.72s 黑墙、7.0m 浮云配 3.4m 小坑比例失调、768px IGN 斜网噪点与结构节奏失焦），现诚实重锚定为 **`6.2 / 10`** 并永久写入审图 Skill 铁律 5D 警示；
> - **v6 / v6.1 历史反面教训（已废弃，人类实判 `3.5 / 10`）**：为治理 v5.5 烟团冻僵而误追人为大风横飘位移、薄雾半透明占比与后期坑口补发冷烟等工程指标，导致 AI 自评虚高至 `8.3` 而人类第一眼直接判为 `35/100 (3.5/10)` 翻车（主爆体量散架、地裂抢戏、漏气烟囱二次冒烟），已正式废弃并永久刻入审图 Skill 铁律 5 警示；
> - **v5 / v5.5 商业生产级离线流体基线（人类锚定 `7.0 / 10`）**：打通无头 Mantaflow 64 帧 2K 6-Way/光流烘培与 5 种水密玄武岩工具链（`tools/vfx_bake/`）、`VFX_Production_6WayMotionVector.shader` 与 `VfxPostProcessImpulse.cs`（EditMode `30/30` 全绿）；在统一人类直觉标尺下作为扎实 6-Way 贴片基线锚定 **`7.0 / 10`**（起爆体量扎实、碎岩锐利，但受限于平面叠片与高阻尼烘培，0.45s 后烟团原地冻僵）；
> - **v4「6 方向爆炸视觉品鉴盘」（4 风格 × 6 表达方向，人类锚定 `5.9 / 10` 原型基线）**：彻底废除 v3 伪工程指标 `Mesh Jaccard = 0.000` 与塑料弯片/水晶塔/空心碗等错误载体，新增 **4 个专职 URP 17 Shader**，完成 6 方向白昼/暗室视觉验证（在商业实景标尺下客观重锚定为 `5.9/10` 单图缩放半成品基线），落地 **14 枚 20fps 高清动图** 与 **2 张高清总览验收图**；
> - **Page 4（13~16，v3 历史探索：两层跨引擎重设计）**：验证了 Layer 1 意图（`vfx_intent.v1.json`）→ Style Design Director → Layer 2 `.vfxbundle` → Unity 6 纯声明式编译链路（10 枚对比 GIF），并在 v4 中针对水墨/赛博/暗黑三套风格完成美术根因纠偏与专职 Shader 重建；
> - **Page 3（9~12，v2 现代多风格与次时代）**：4 套现代多风格特效 + 同配方 OpenVFX 3 风格 live 换皮，落地 **3 档亮暗环境画廊**、`VfxImpactFrameDriver`、`VfxGroundDecalDriver`、OpenVFX v1 规范/校验器/Unity 6 双向编译器及 **12 枚 v2 20fps 高清 GIF**；
> - **Page 1 & Page 2（1~8，v1 经典无序列帧核心）**：全 8 套经典无序列帧 VFX（+ `FX_U6_Fireball_IceMod` LUT 换色与冰晶脉冲尖刺变体）与 **13 枚 20fps 动态 GIF** 落地。

---

## 一、v8.2 干脆利落实战技能双场真 3D 体积爆炎（`FX_V8_DarkFantasy_CombatBlast`，独立复审 `8.3 / 10 PASS`）

### 1. 完整诚实演进标尺与反虚高实战闭环（`v7 6.2 教训 → v8.1 R1 7.3 REWORK → v8.2 R2 8.3 PASS`）

在 v7 走通 100% 原创真 3D 体积光线步进后，团队直面了第二次关键的“**只盯局部微红线、忽略宏观实战结构与节奏**”反虚高教训：v7 虽规避了 v6.1 的散架薄雾与二次冒烟，当年 AI 终审却虚高打出 `8.3 / 10`，实际经人类逐帧复盘暴露出五大宏观短板——火光短小且缺乏由外向内非线性加速收缩、烟云 `0.32s` 后锁框不外扩、死扛 `1.72s` 静态黑墙、`7.0m` 浮云顶 `3.4m` 小焦坑比例失调，以及无 TAA 下的 768px IGN 斜网半调颗粒。

为此，团队先将 `v7` 诚实重锚定为 **`6.2 / 10`** 并把 4 项宏观硬标写入审图 Skill **红线 5D（5D-1..5D-4）**，随后在 v8 中以全新耦合双场架构迎考——**这套反虚高标尺立刻在 R1 实战生效，铁面打回 `v8.1 R1 (7.3 / 10 REWORK)`**（实锤 IGN 斜网残留 + 45° 斜带、中后段三边千像素切框 + `1.08s` 断崖 + 红腹脏斑、MOBA 扁平黄圈 + Base Surge 隐身 + `0.25s` 后火星断档），倒逼完成 v8.2 定点返工并在 **R2 独立复审实现三项硬伤全部清零，稳健签放 `8.3 / 10 PASS (SIGN-OFF)`**：

| 代际 / 参照锚点 | 统一人类评分标尺 | 定位与诚实工程评价 |
| :--- | :---: | :--- |
| **`v4` 原型基线**（`V4_06`） | **`5.9 / 10`** | 单图缩放溶解 AI 半成品，缺真实体积翻卷与实景动态打光 |
| **`Pyro Technix 1.21`**（只读参考） | **`6.0 / 10`** | **仅作只读解剖零拷贝参照锚点**：空棚无光照对称单球体，验证了真 3D 体积着色思路但缺实景与非对称层次 |
| **`v7` 初代 3D 原型**（人类复盘教训） | **`6.2 / 10`** | **反虚高教训锚点（当年 AI 误评 8.3）**：跑通原创 3D 光线步进破冰，但火光短小无收缩、烟死扛 `1.72s` 不外扩、地坑 `3.4m` 顶 `7m` 云比例失调、768px IGN 半调颗粒重 |
| **`v5.5` 6-Way 贴片基线** | **`7.0 / 10`** | 扎实 6-Way 商业基线：起爆体量厚重、碎岩锐利，但 `t > 0.45s` 后烟团原地冻僵成静态块且存在平面贴片穿插 |
| **`v6.1` 刷指标翻车版**（废弃教训） | **`3.5 / 10`** | **永久反面教材（已废弃）**：追逐人为横飘位移/薄雾占比指标导致主爆体量散架、地裂抢戏与“漏气烟囱”二次冒烟 |
| **`v8.1 R1` 初版双场爆炎**（铁面打回） | **`7.3 / 10 REWORK`** | **5D 审图实战生效样本**：火球饱满收缩与 `1.45s` 时长过关，但被 R1 实锤 IGN 半调网点（`0.691~0.726`）、45° 斜带、三边千像素切框、`1.08s` 断崖、扁平 MOBA 黄圈与火星断档，铁面拒签 |
| **`v8.2 R2` 实战技能真 3D 爆炎**（当前里程碑） | **`8.3 / 10 PASS`** | **商业生产级签放（`SIGN-OFF`）**：单一体积双场火缩烟扩 + `64³` 噪声 + 零 IGN 半调 + 正交 3D Domain Warping + 地表 `1:1.0~1.3` 咬合，R1 三大硬伤全部清零、铁律 1~5 零触发，EditMode **`39 / 39 PASS`** |

### 2. 四大核心自研突破

| 自研模块 | 源码位置与工程门禁 | 核心图形学突破与实测指标 |
| :--- | :--- | :--- |
| **1. 耦合双场「饱满火球非线性加速收缩 × 烟云反向外扩变稀」** | [`VFX_Production_VolumetricBlast3D.shader`](packages/com.local.vfx-core/Shaders/Production/VFX_Production_VolumetricBlast3D.shader) + [`VfxVolumetricBlastDriver.cs`](packages/com.local.vfx-core/Runtime/Impact/VfxVolumetricBlastDriver.cs) + [`Shaders/Production/README.md`](packages/com.local.vfx-core/Shaders/Production/README.md)<br>（SRP Batcher **55/55** 属性 1:1 对齐，`fxc.exe /WX` **32/32 变体 0 警告 0 错误**；Unity `6000.3.24f1` + URP 17 双配置 `TreatWarningsAsErrors` **0 警告 0 错误**） | • **单一体积场、零接缝、100% 兼容 v7**：新增 `_FireFieldEnable`（默认 `0.0`）与 `BlastCadenceProfile.V8CombatSkill`（默认保持 `V7Volumetric`），所有既有 v7 Prefab 与测试零破坏；<br>• **火球非线性加速收缩**：`0.05~0.24s` 饱满立体爆发（彻底杜绝 v7 `0.10s` 被黑烟掐小）→ `0.24~0.72s` 经“外缘慢剥离 → 加速向心坍缩入喉 → 干脆收熄”由同一 5 阶湍流啃噬火边并经 `#513000` 焦褐桥梁防粉红；<br>• **烟云反向外扩 + 干脆清屏**：烟云围绕稳重重心（水平跨度仅 `20.5px`、零横飘）同步向外径向扩散 **`1.30~1.36x`**（驱动层 `smokeSpreadFactor` 展宽 **`1.63x`**，高度 `+30.3%`），自 `0.40s` 启动质量守恒平滑变稀、`0.62s` 由内向外渐进镂空、`0.85~1.47s` 三次缓释彻底消灭 `1.08s` 断崖，于 **`1.38~1.45s` 干脆清屏**（36 帧 @ 20fps, `1.80s` `frame_0000 == frame_0035` 严格 **`0.000000`** 像素级闭环） |
| **2. `64³` 无缝 3D 噪声 + 零 IGN 半调 + 正交 3D Domain Warping** | [`VFX_Production_VolumetricBlast3D.shader`](packages/com.local.vfx-core/Shaders/Production/VFX_Production_VolumetricBlast3D.shader) + [`VfxVolumetricBlastDriver.cs`](packages/com.local.vfx-core/Runtime/Impact/VfxVolumetricBlastDriver.cs) | • **线性 `O(N³)` LUT 预计算 `64³` 无缝周期 `Texture3D`**：纯 C# 进程静态缓存（`sharedNoiseVolume32` / `sharedNoiseVolume64`），`64³` 首次生成实测仅 **`42.58 ms`**（`32³ = 5.54 ms`），X/Y/Z 跨边 1 体素最大差 `9/255` 严格无缝；<br>• **零 IGN 半调噪点（84 步自适应壳层 + 2 步二分精化）**：v8 分支将无 TAA 静态屏幕空间 IGN 抖动降至 `0.0`，主射线 `_MaxSteps = 84` 配合壳层加密步长 `0.40 * stepLenWS`（步长不变 Beer-Lambert 积分）+ 首次命中表面 **2 步二分等值面精化**，768px 实测全帧高频棋盘格指标 `chk/grad = 0.375~0.494`（`chkL = 0.93~2.77`），**全线优于无噪 2K 预烘焙基线 `v5.5 (0.527, chkL=3.12)`**，较 `v7 (0.995, chkL=8.46)` 与 R1 暴降超 50%；<br>• **正交 3D Domain Warping 打破 45° 斜带**：`EvalV8DomainWarp`（双相移正交 3D 扭曲 + 垂直对流主导）配合 FBM 八度交替轴置换旋转与 Worley 菜花穹顶权重 `0.57`，彻底打散 R1 顽固 45° 平行斜暗带，塑造多尺度立体火山花菜团块 |
| **3. 地表 `1:1.0~1.3` 严密空间咬合与多层次实战总装** | Combat Courtyard 实战庭院 `FX_V8_DarkFantasy_CombatBlast`（完整隔离 `Batch6~Batch8` 历史资产） | • **`~1:1.05` 严密嵌套咬合**：`4.2m` 焦坑 + 极坐标湍流撕裂冲击波（灼白内缘→暗橙灰烟尘外羽，彻底告别 MOBA 扁平黄圈）+ **32 簇可见贴地 Base Surge 翻滚尘裙**（直径 `5.4m`，彻底填平火球与外环间裸砖断层）与主火球底座严密焊合；<br>• **多尺度物理交互与实景点光**：大块水密玄武岩飞石（0 贴花穿帮）+ `220` 颗弹跳火星与 `160` 颗 Curl 缓升余烬**贯通 `0.10~1.20s`** 消除断档；动态点光峰值 `120.8` 照亮庭院石柱与红砖 **`+133.4%`**（全帧亮度 `+53.4%`）；`craterBounceBoost` 于 `0.85s` 随地坑冷却归零，彻底清零 `0.82~1.10s` 红腹脏斑；右/顶画框切边 **`0 / 0px`**（较 R1 暴降 `98.5%~100%`） |
| **4. 反虚高审图 Skill 四红线（5A / 5B / 5C / 5D）实战闭环** | [`.agents/skills/vfx-production-critic/SKILL.md`](.agents/skills/vfx-production-critic/SKILL.md) & 字节级镜像 [`docs/VFX_PRODUCTION_CRITIC_SKILL.md`](docs/VFX_PRODUCTION_CRITIC_SKILL.md)<br>（SHA-256 严格一致：`f729f76f...594414a9`） | 在原三红线（5A 体量主次 / 5B 一体火转烟零二次冒烟 / 5C 稳重心真沸腾）基础上固化 **红线 5D 四项宏观与清晰度硬标**：**5D-1** 火光饱满非线性收缩（`<= 6.5`）、**5D-2** 烟云真外扩与 `1.4~1.6s` 干脆时长（`<= 6.5`）、**5D-3** 地表与爆体 `1:1.0~1.3` 咬合比例（`<= 6.5`）、**5D-4** 768px 原始帧清晰度与内容表达（不达标硬扣 `>= -0.5`）；实战中成功在 R1 铁面打回 `7.3 REWORK` 并在 R2 全量像素复算核验后签放 `8.3 PASS` |

### 3. `v8.1 R1 (7.3 REWORK) → v8.2 R2 (8.3 PASS)` 复审闭环与 3 项诚实 P1 精修空间

- **R2 独立终审结算**：基础视觉质量分 **`9.4 / 10`** − 商业 6 特征总扣分 **`-1.1`** = **`8.3 / 10`**，全部铁律 1~5 与人类直觉四红线（`5A / 5B / 5C / 5D-1..5D-4`）**零触发、0 条 P0 硬伤**，裁决 **`PASS (SIGN-OFF)`**（稳健跨过 `8.2` 商业签放线，诚实定位于 `v8.1 R1=7.3` 之上 `+1.0`、`v5.5=7.0` 之上 `+1.3`、`v7=6.2` 之上 `+2.1`）；
- **自动化回归门禁**：Unity 6 EditMode 全套自动化测试升级至 **`39 / 39 PASS`**（`0 failed`，完整覆盖 Batch3 ~ Batch9 含 v7 兼容性与 v8.2 双场曲线/64³ 噪声校验）。

#### 坦诚记录：R2 独立终审留出的 3 项冲刺 `8.7+` P1 精修空间（来自铁律 4 主美挑刺）

即便 v8.2 已以 `8.3 / 10` 通过商业生产级签放，100% 放大 12 张 768px 原始单帧仍暴露出 3 项可继续冲刺 `8.7+` 的真实工艺精修点，诚实留档于此：
1. **`0.05~0.10s` 下腹零抖动微弱射线切片层纹**：v8 分支 `jitterAmp = 0.0` 彻底根除了 IGN 半调斜网，但在 `0.05~0.10s` 最高灭绝率火球下腹陡坡区（`y=420..540`）引入轻度同心弧形切片层纹（下腹二阶差分比 `d2y/d2x = 2.15 / 1.74` vs `v5.5 0.10s = 1.10`），且 `0.05s` 核心中心略偏白亮；后续可在高梯度火壳段局部再加密步长至 `0.28 * stepLenWS`（或叠加极小幅度连续 3D 世界空间低频相位偏移）并微降 `0.05s` 火光增益 `8%~10%`；
2. **8 点钟方向冲击波微细亮条与外翻仰角质感**：`0.05~0.10s` 地面撕裂冲击波在 8 点钟方向伸出一条突兀的淡黄微细亮条，正前方 6 点钟锯齿前缘略带扁平碎斑贴片感，且白昼 `0.30s` 贴地 Base Surge 尘裙立体受光脊线偏弱；后续拟锁定极坐标角频率整数倍消除 `0/2π` 接缝、改用 `12°~18°` 外翻仰角薄锥壳热浪并为尘裙补强法线高光脊线；
3. **白昼余烬 HDR 闪烁亮度、后段外扩平台与统计口径微调**：为防切框，`0.75~1.10s` 外扩跨度进入 `654~668px` 平台期且 `0.75s / 1.00s` 左缘仍有 `13~15px` 极微薄烟尖角轻擦；白昼 `0.95s` 下余烬偏小偏暗红，缺少炽金→深红 HDR 闪烁温度层次；拼图自动横幅 `Outward Smoke Spread` 口径需剥离初帧地面宽冲击波以免与真实 `1.30~1.36x` 烟云外扩冲突。

#### v8.2 实景展示产出路径索引（位于本地沙盒 `vfx-lab-u6/`，不入主仓）

> `vfx-lab-u6/` 为本地 Unity 6 沙盒工程与大体积渲染产物目录（已由 `.gitignore` 隔离，**不提交至主代码仓**），所有 v8.2 独立复审铁证与 20fps 同框对比动图均落盘于以下本地路径：
> - **独立复审 5 张高分辨率铁证、768px 原始帧与 36 帧闭环动图**：`vfx-lab-u6/Reports/v8_combat_blast_benchmark/`（含 `v8_early_motion_strip_12f.png`、`v8_late_evolution_strip_12f.png`、`v55_v7_v8_three_way_compare.png`、`v8_courtyard_daylight_vs_dusk.png`、`v8_postfx_and_lighting_proof.png`、`v8_combat_blast_20fps.gif`、`raw/` 768px 原始帧与 `sequence_manifest.json`）；
> - **v8.2 20fps 高清同框对比动图与 H.264 MP4 展厅**：`vfx-lab-u6/Reports/showcase_gifs_v8/`（含 `COMPARE_v7_vs_v8_combat_blast`、`COMPARE_v55_vs_v8_combat_blast`、`V8_HERO_combat_blast_dusk`、`V8_HERO_combat_blast_daylight` 双格式 `.gif`/`.mp4` 及 `gif_manifest_v8.json`）。

---

## 二、v7 初代原创真 3D 体积爆炎原型归档（`FX_V7_DarkFantasy_VolumetricBlast`，人类复盘重锚 `6.2 / 10` 教训）

> **⚠️ 反虚高复盘警示（已由 v8.2 全面超越接管）**：下方完整保留 v7 当年走通 100% 原创 URP 17 真 3D 体积光线步进的工程与实测记录，不做粉饰抹除。事后经人类肉眼复盘确认，**v7 当年 AI 终审给出的 `8.3 / 10` 存在明显宏观虚高，在升级后的统一 5D 人类标尺下客观重锚定为 `6.2 / 10`**：其虽跑通了真 3D 体积渲染与 5A/5B/5C 防散架底线，但在宏观实战节奏与空间比例上存在 5 大硬伤——火光短小且缺乏非线性加速收缩、`0.32s` 后烟团原地锁框不外扩、黑烟死扛 `1.72s` 遮挡视野、`7.0m` 浮云配 `3.4m` 小焦坑比例失调，以及无 TAA 下的 768px IGN 斜网颗粒。这些教训直接催生了审图 Skill **红线 5D** 与 **v8.2 耦合双场架构**。

### 1. 演进脉络与 v6.1 反面教训（v7 立项背景）

在长期迭代中，团队先在 v6.1 踩过一次“**工程指标绑架视觉直觉**”大坑：v6.1 为了消除 v5.5 在 `0.45s` 后的烟团冻僵，引入了人为大风横向位移、高半透明羽雾比例与后期冷烟补发等局部指标——旧版 AI 审图按这些指标给 v6.1 刷出了 `8.3 / 10`，但**人类第一眼肉眼验收直接判为 `35 / 100 (3.5 / 10)` 彻底翻车**：主爆团薄成散架干冰烟、地面焦坑反客为主、坑口在 `t > 0.40s` 像漏气烟囱一样二次冒冷烟。v7 痛定思痛转向 **100% 原创真 3D 体积光线步进** 完成渲染底层破冰，并经人类复盘把宏观结构短板彻底交给 v8.2 根治。

### 2. 三大核心自研技术亮点

| 自研模块 | 源码位置与工程门禁 | 核心图形学突破与实测指标 |
| :--- | :--- | :--- |
| **1. 100% 原创 URP 17 真 3D 体积爆炎 Shader** | [`VFX_Production_VolumetricBlast3D.shader`](packages/com.local.vfx-core/Shaders/Production/VFX_Production_VolumetricBlast3D.shader) + [`Shaders/Production/README.md`](packages/com.local.vfx-core/Shaders/Production/README.md)<br>（`VFXCore/Production Volumetric Blast 3D`，DirectX `fxc.exe /WX` **32/32 变体 0 警告 0 错误**，SRP Batcher 47/47 严格对齐） | • **非对称 5 瓣融合体积**：背面包围盒（`Cull Front`）解析射线 AABB 求交 + 多项式 C¹ 平滑并集 `SmoothMinPoly` 融合 5 瓣非对称火山云（高耸主冠 + 左右错高肩瓣 + 低矮贴地裙瓣），相机在体积内外均零穿帮；<br>• **5 阶 Perlin 折叠 + Worley 圆顶菜花湍流**：独立融合折叠 Perlin 主褶皱与未折叠反相 Worley 细胞圆顶 + 差分涡旋滚转，塑造真 3D 菜花沸腾结构；<br>• **3 轴体积法线 + 4 步 Beer-Lambert 定向自阴影**：可见壳层计算 3 轴有限差分 3D 体积法线 `EvalVolumeNormal`，叠加沿 `GetMainLight()` 的 4 步指数间距 Beer-Lambert 自阴影、双瓣 Henyey-Greenstein 散射、地坑暖底光与冷银月光脊线；<br>• **6 段黑体-焦炭热力学色阶（零发粉）**：`#FFFAE9` 白热爆核 HDR → `#E3BF5D` 炽金 → `#DF3F19` 滚烫熔橙 → `#513000` 焦褐去粉桥梁 → `#120C0B` 极黑火山碳烟 → `#363131` 暗夜可读外缘炭灰；<br>• **深度缓冲软贴合 + 由内向外 3D 湍流掏空**：URP 场景深度软裁切绕过石砖地面与 5 根石柱零硬切线；尾段 `hollowSdf` 优先穿透低湍流沟壑由内向外掏空成烟拱并平滑羽化消散 |
| **2. 100% 原创纯 C# 3D 噪声与确定性驱动** | [`VfxVolumetricBlastDriver.cs`](packages/com.local.vfx-core/Runtime/Impact/VfxVolumetricBlastDriver.cs)<br>（Unity `6000.3.24f1` + URP 17 双配置 `TreatWarningsAsErrors` 实编译 **0 警告 0 错误**） | • **进程缓存无缝 `32³` 4 通道周期 `Texture3D`**：纯 C# 首次懒加载并全局复用（R/G/B 分别为 Period 4/8/16 无缝周期 3D Perlin 梯度噪声，A 为 Period 4 反相 3D Worley 圆顶噪声），零外部贴图依赖，未绑定时自动回退解析 3D Hash 噪声绝不黑屏；<br>• **确定性 `StepSimulation(t)` + `MaterialPropertyBlock` 零材质泄漏**：实现 `IVfxReplayable`，27/27 `Shader.PropertyToID` 全匹配；严格保障 `t=0.00s` 静寂隐藏、中段 `Opacity=1.0` 扎实立体、`frame_0000` vs `frame_0047` 严格 **`0.000000`** 像素级闭环 |
| **3. 反虚高审图 Skill 纠偏（铁律 5 人类直觉三红线）** | [`.agents/skills/vfx-production-critic/SKILL.md`](.agents/skills/vfx-production-critic/SKILL.md) & 字节级镜像 [`docs/VFX_PRODUCTION_CRITIC_SKILL.md`](docs/VFX_PRODUCTION_CRITIC_SKILL.md)<br>（SHA-256 严格一致：`6697220d...68a228e3`） | 永久废除鼓励大风横飘刷位移、压薄成灰纱与坑口补冷烟的错误条款，固化 **铁律 5「人类第一眼直觉三红线」**：<br>• **5A 压倒性体量与主次**（主爆云必须压倒性大于地裂，中段严禁薄成干冰雾塌空，违者 `<= 5.5`）；<br>• **5B 一体火转烟与零二次冒烟**（火烟必须同体自然冷却，严禁 `t > 0.40s` 漏气烟囱式二次吐烟，违者 `<= 5.5`）；<br>• **5C 稳重心真沸腾而非乱横飘**（急膨→急刹→稳重缓升，乱横飘直接 `<= 5.5`；`0.45s` 后冻僵成静块直接 `<= 6.5`） |

### 3. Combat Courtyard 实景总装、当年实测记录与已于 v8.2 根治的 P1 精修项

在 Unity 6 Combat Courtyard 实战庭院（完整保留 `Batch6_V5Production` 70 分基线与原场景不动）完成 6 层协同总装 `FX_V7_DarkFantasy_VolumetricBlast`（主 3D 体积爆炎 `7.0×5.6×7.0` + 约 60% 宽度的克制焦坑 + 锐利爆炸火线/微星火/余烬 + 5 变体水密玄武岩碎块与迎爆定向热边 + 中空冲击波环 + `VfxPostProcessImpulse` 动态点光），当年实测记录如下（事后在 5D 人类标尺下重锚定为 `6.2 / 10`）：

- **终审结算**：基础视觉质量分 **`9.1 / 10`** − 商业 6 特征总扣分 **`-0.8`** = **`8.3 / 10`**，6 道硬锁与铁律 5 三红线（5A/5B/5C）**全部 `PASS` / 零触发**，裁决 **`PASS (SIGN-OFF)`**；
- **双光照与动态实证**：白昼（`DirLight=2.45`）3D 菜花受光亮面与暗谷自阴影立体雕塑感扎实；黄昏 `t=0.10s` 动态点光峰值 **`102.7`**，全图亮度 **`+70.9%`**、石柱与石砖环境亮度 **`+149.9%`**；`0.50~1.35s` 独立复核水平质心跨度仅 `10.88px`（零横飘），`1.15~1.45s` 由内向外真实掏空露正中石柱，上空烟区像素差严格单调递减归零（零二次冒烟），48 帧 `frame_0000` vs `frame_0047` 严格 **`0.000000`** 闭环；
- **自动化回归**：Unity 6 EditMode 测试升级至 **`36 / 36 PASS`**（原有 33 条全部绿灯 + 新增 3 条 `VfxBatch8VolumetricBlastTests`）。

#### 坦诚记录：留待后续冲刺 `8.7+` 的 3 项 P1 精修项（来自独立终审铁律 4 挑刺）

即便 v7 已以 `8.3 / 10` 通过商业生产级签放，768px 原始帧放大审视仍暴露出 3 项真实工艺短板，诚实记录于此供后续迭代定向根治：
1. **无 TAA 单 Pass 射线步进下的静态 IGN 半调颗粒（Halftone Stipple Grain）**：离线抓帧与无 TAA 管线缺少时间域降噪，静态屏幕空间 `BlastIGN` 抖动在白昼中灰烟瓣与火边留下可辨斜网颗粒；后续拟引入命中壳层自适应半步长加密 + 表面二分定位 + 蓝噪声时间相位偏移 / TAA；
2. **`32³` 体积噪声微细节柔棉度与外缘微量浮沫**：`NoiseVolumeSize = 32` 支撑 5 阶细节偏柔，中后段高 `_Displacement` 在外缘偶尔刺出微量孤立浮沫小点，且 `0.25~0.30s` 火核偶见轻微横条纹；后续拟升级至 **`64³`**（仅 1 MB 显存）+ 轻度 3D Curl 域扭曲 + 外包壳径向衰减封顶；
3. **黄昏中段碳烟底腹暖反弹光与前段空中飞石体量偏保守**：黄昏 `0.65~1.05s` 失火后焦坑对底部烟瓣的暖橙反弹光（`craterBounce`）偏弱、顶部暗烟略融夜空；同时 `0.15~0.25s` 空中飞石剪影略弱于 v5.5 且 `0.14s` 二次火花发射半径偏窄；后续拟抬高地坑暖底光与冷银月光逆光轮廓、略放宽二次火花发射球与放大飞石尺度/热边。

#### v7 实景展示产出路径索引（位于本地沙盒 `vfx-lab-u6/`，不入主仓）

> `vfx-lab-u6/` 为本地 Unity 6 沙盒工程与大体积渲染产物目录（已由 `.gitignore` 隔离，不提交至主代码仓），所有 v7 实拍验证与 20fps 对比动图均落盘于以下路径：
> - **独立终审 5 张高分辨率铁证与 48 帧闭环动图**：`vfx-lab-u6/Reports/v7_volumetric_benchmark/`（含 `v7_early_motion_strip_12f.png`、`v7_late_evolution_strip_12f.png`、`v55_vs_v7_volumetric_compare.png`、`v7_courtyard_daylight_vs_dusk.png`、`v7_postfx_and_lighting_proof.png`、`v7_dark_fantasy_volumetric_20fps.gif` 与 `sequence_manifest.json`）；
> - **v7 20fps 高清同框对比动图与 H.264 MP4 展厅**：`vfx-lab-u6/Reports/showcase_gifs_v7/`（含 `COMPARE_v55_vs_v7_volumetric_blast`、`COMPARE_v4_vs_v7_dark_fantasy_courtyard`、`V7_HERO_dark_fantasy_courtyard_dusk`、`V7_HERO_dark_fantasy_courtyard_daylight` 及 `gif_manifest_v7.json`）。

---

## 三、v6 / v6.1 历史反面教训归档（已废弃：刷位移/薄雾工程指标翻车，人类实判 `3.5 / 10`）

> **⚠️ 历史反面教训警示（已于 v7 正式废弃）**：下方保留 v6 / v6.1 当时的工程设计记录与参数实录，不做抹除粉饰。事后经人类肉眼直觉验收实锤，**v6.1 真实观感仅 `35 / 100 (3.5 / 10)`**——其为消除 v5.5 僵烟而片面追逐“高半透明羽雾占比 + 大幅向右横飘位移 + 后期坑口补发冷烟”，导致主爆云薄成散架干冰烟、地面焦坑反客为主、坑口出现“漏气烟囱”式二次冒烟；当年旧版审图规则给出了虚假的 `8.3 / 10`。该次翻车直接催生了 **v7 审图 Skill 铁律 5「人类第一眼直觉三红线」** 与 **100% 原创真 3D 体积爆炎架构**。

### 1. 当年立项背景（v5.5 0.45s 僵烟痛点与错误求解方向）

v5.5 虽在仅覆盖前段 `0.05~0.60s` 的旧审图标尺下评得 `8.7 / 10`，但 20fps 全程动图实测直接暴露出商业实时特效最致命的两大动效短板：
- **f25 后定格成“实心肉坨”**：旧版 Mantaflow 高 `DRAG` 阻尼与高体密度截断叠加静态大球排布，使烟雾在 `t > 0.65s` 彻底失去热浮力上涌与流体变形，退化为悬停半空、边界厚重硬实、仅靠整体 Alpha 变淡成幽灵壳的一坨坨“暗黑菜花肉坨”；
- **缺乏“动与静的转化关系”**：既没有起爆前极紧微动向爆裂的蓄势落差，也没有刚体碎石急刹归静与轻盈残烟持续漂流之间的鲜明对比，且碎石仍带有 360° 均匀琥珀亮边。

为此，项目首先自我加严标尺——在反虚高审图 Skill 中新增 **铁律 5**（强制加拍 `0.65~1.80s` 中后段 12 帧连续流动演进条并焊死 5A/5B/5C 三道天花板硬锁）。按同一把新铁律 5 标尺冷酷重审，**v5.5 真实得分仅为 `5.9 / 10`（同时命中 5A 定格僵烟 `<= 6.5`、5B 实心肉坨 `<= 6.8`、5C 缺动静转化 `<= 7.0`）**，由此驱动 v6 / v6.1 从离线流体、实时 Shader 到 Unity 演出结构的全链路彻底重写。

### 2. 四大核心底层升级

| 升级模块 | 源码位置与门禁 | 核心突破与实测量化指标 |
| :--- | :--- | :--- |
| **1. Blender 5.3 双持续流动羽烟预设与防定格自检** | [`tools/vfx_bake/bake_explosion_6way.py`](tools/vfx_bake/bake_explosion_6way.py)（向后兼容旧 `hero_fireball` / `billow_smoke`） | 去除高阻尼 `DRAG`，引入贯穿 64 帧的持续上升 `WIND` / 动态 `TURBULENCE` / `VORTEX`、对数烟雾自然消散与亚线性羽化密度链，新增两套 2K 8×8 持续流动预设与强制 **`lateFrameFlowCheck`** 自检：<br>• **`--preset flowing_plume`**（`seed=202605`）：`f24=63.5%` / `f44=60.0%` 半透明羽化过渡带、`lateMeanFlowPx = 5.93px`（f25→f55 持续流动）、有效厚度自然消散 **`-91.2%`**、`minSafetyMargin = 12.11%`、光流 MAE `-30.14%`；<br>• **`--preset wispy_roll`**（`seed=202609`）：6 组非对称扁长烟浪发射体（拒绝球形肉坨），`f24=57.4%` / `f44=54.4%` 半透明羽化、`f30→f55` 质心持续位移 **`24.88px`**、有效厚度消散 `-75.3%`、光流 MAE `-38.47%` |
| **2. 6-Way 实时流动平流与羽状撕裂溶解** | [`VFX_Production_6WayMotionVector.shader`](packages/com.local.vfx-core/Shaders/Production/VFX_Production_6WayMotionVector.shader) + [`Shaders/Production/README.md`](packages/com.local.vfx-core/Shaders/Production/README.md)（**16/16 FXC `/WX` 0 告警**，SRP Batcher 全兼容） | 新增 6 项 100% 向后兼容属性：零额外贴图槽程序化 C2 双倍频流体 UV 平流（`_SmokeFlowSpeed` / `_SmokeFlowDistort` / `_SmokeFlowFreq`，单格边缘软衰减安全区 + 格内 `clamp` 严防跨格渗色）、柔和半透明密度曲线 **`_SmokeDensityGamma`** 与随生命周期由外缘薄烟撕碎飘散的羽状溶解 **`_WispyErodeStrength`** / `_WispyErodeSoftness` |
| **3. 碎岩世界空间迎爆定向 + 径向衰减热边** | [`VFX_Stylized_DarkRockLit.shader`](packages/com.local.vfx-core/Shaders/Stylized/VFX_Stylized_DarkRockLit.shader)（**32/32 FXC `/WX` 0 告警**，SRP Batcher 全兼容） | 新增 `_BlastCenterWS` / `_BlastRimDirectional` / `_BlastRimFalloffStart` / `_BlastRimFalloffEnd` 4 项向后兼容属性：仅在迎爆侧受火光透射勾勒热边、背爆侧自然压暗，并随飞离爆心平滑熄灭，彻底根除落地碎岩 360° 琥珀假亮边 |
| **4. 反虚高审图 Skill 铁律 5 升级** | [`.agents/skills/vfx-production-critic/SKILL.md`](.agents/skills/vfx-production-critic/SKILL.md) & 字节级镜像 [`docs/VFX_PRODUCTION_CRITIC_SKILL.md`](docs/VFX_PRODUCTION_CRITIC_SKILL.md) | 强制双演进条（前段 `0.05~0.60s` + **中后段 `0.65~1.80s` 12 帧连续流动演进条**），焊死三道独立天花板硬锁：**5A 防定格僵烟（`<= 6.5`）**、**5B 防实心肉坨（`<= 6.8`）**、**5C 强制【动静转化解剖】（`<= 7.0`）** |

### 3. v6.1 实测战绩与动静转化四拍闭环（`FX_V6_DarkFantasy_FlowingExplosion`）

在 Unity 6 实战庭院中彻底拆除 v5.5 的 10 团静止大球排布，以双流动羽烟图集 + 实时 UV 平流羽化 + 定向热边玄武岩重建 **四拍动静转化演出闭环**：
1. **静蓄（`0.00 ~ 0.10s`）**：纯静月光庭院 → `0.05s` 贴地紧聚蓄能火核与 65 条地面向心吸气尘丝，建立起爆前紧绷收压；
2. **极动（`0.10 ~ 0.30s`）**：白热爆闪、冲击波横扫与玄武岩放射炸飞，动态点光峰值 `88.7` 将庭院实景亮度拉升 **`+112.8%`**，火核顺滑收敛包裹于翻滚深火山炭烟内部（R1 上层颗粒噪渣与分层断层清零）；
3. **动转流（`0.30 ~ 0.95s`）**：空气阻力急刹后转入深火山炭灰羽烟持续向上攀升并受气流牵引向右漂流（累计右漂 **`+81.7px`**、上移峰值 `+22.9px`、透出后方石柱砖缝），同时玄武岩碎块于 **`0.85s`** 弹跳刹停归静；
4. **流转静（`1.05 ~ 2.35s`）**：地面焦坑与全部落地碎石彻底死静不动（`groundStillDiff = 0.00385`），上方中性银灰轻烟缕缕飘散（彻底清除 R1 冰霜蓝雾与色温倒挂），形成 **`27.98×` 动静反差**，并于 48 帧严格 **`0.000000`** 像素级闭环。

#### 统一铁律 5 残酷标尺实测跃迁（EditMode 自动化测试 **`33/33` 全绿**）

| 迭代代际 | 基础质量分 | 商业 6 特征扣分 | 铁律 5A / 5B / 5C | 天花板硬锁 | 统一铁律 5 最终得分 | 裁决与核心实证 |
| :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| **v5.5 基线**（旧静帧 `8.7` 重审） | `8.1` | `-2.2` | `FAIL / FAIL / FAIL` | **`<= 6.5`**（三锁全中） | **`5.9 / 10`** | **`REWORK`**：20fps 实拍暴露 `f25` 后原地定格成实心菜花肉坨、缺动静对比与 360° 琥珀碎石边 |
| **v6 R1**（流动重构初版） | `8.6` | `-1.2` | `PASS / PASS / PASS` | `无`（硬锁全解） | **`7.4 / 10`** | **`REWORK`**：彻底打通持续流动与羽烟通透，实锤 3 刀毛病（上层火核噪渣、中段全幅橘红彩雾、尾段冰霜蓝雾） |
| **v6.1 R2**（3 刀外科精调终审） | **`8.9`** | **`-0.6`** | **`PASS / PASS / PASS`** | **`无`（6 道硬锁全过）** | **`8.3 / 10`** | **`PASS / SIGN-OFF`**：较 v5.5 净涨 **`+2.4`** 分（较 R1 `+0.9`），R1 3 刀全部 `CLOSED`、四拍动静全 `PASS`、`+112.8%` 实景点光、`27.98×` 动静反差、`0.000000` 闭环 |

#### v6.1 高清 20fps 对比动图与 H.264 MP4 验货导览（`vfx-lab-u6/Reports/showcase_gifs_v6/` + `gif_manifest_v6.json`）

全部 4 组资产均为 **48 帧 @ `20fps`（`0.00s ~ 2.35s` 完整 `2.40s` 闭环，`maxMagenta = 0.000%`）**，同步提供 2-pass 调色板 GIF 与 `libx264 crf=16` H.264 MP4：

| 文件名（`.gif` / `.mp4` 双格式） | 分辨率 | 内容说明 |
| :--- | :---: | :--- |
| **`COMPARE_v55_vs_v61_flowing_smoke`** | **`1120 × 620`** | **★ 头号王牌同机位同步对比**：左 `v5.5 静态肉坨 (5.9/10 Law 5)` vs 右 `v6.1 真流动火山烟 (8.3/10 PASS)`，直观对照持续上涌右漂、半透明羽烟、定向哑光碎岩与四拍动静转化代差 |
| **`COMPARE_v4_vs_v61_dark_fantasy_courtyard`** | **`1120 × 620`** | **跨代全量飞跃对比**：左 `v4 单图缩放原型 (5.9/10)` vs 右 `v6.1 真流动生产级爆炸 (8.3/10 PASS)` |
| `V61_HERO_dark_fantasy_courtyard_dusk` | `640 × 640` | `FX_V6_DarkFantasy_FlowingExplosion` 黄昏实战庭院单机位完整演进（`+112.8%` 点光与中性银灰尾烟） |
| `V61_HERO_dark_fantasy_courtyard_daylight` | `640 × 640` | `FX_V6_DarkFantasy_FlowingExplosion` 白昼强光实战庭院验收（直观呈现透出石柱砖缝的羽状深炭真烟） |

---

## 四、v5 / v5.5 商业生产级特效管线（历史 `7.0 / 10` 扎实 6-Way 基线，0.45s 后烟团冻僵）

### 1. 核心突破背景：直面 v4“单图缩放 60 分 AI 半成品”天花板与评分虚高痛点

v4 完成了 4 大风格的造型方向纠偏，但按一线商业游戏资深特效主美标准冷酷复盘，仍存在两大结构性短板：
- **单图缩放视觉天花板**：纯程序化单图/球壳做“等比放大 + 旋转 + 噪声边缘溶解”，缺乏真实 3D 烟火内部涡旋翻卷、六轴体积自阴影与爆心内透光、多形态物理碎岩及真实场景动态打光，实机观感停留在 **`5.8 ~ 6.3 / 10` 的 AI 原型半成品档**；
- **空棚静态闭门评分虚高**：在空荡灰白格子棚里仅凭少量静帧打分，容易将原型通胀至 `8.7~8.9` 分，掩盖跳帧、切边、缺多尺度微粒与场景脱离等生产缺陷。

为此，v5 / v5.5 建立了一套 **零商业付费资产库依赖、全脚本化可复现** 的本地离线物理流体 + 实时渲染 + 残酷盲审闭环（架构规范见 [`docs/VFX_PRODUCTION_PIPELINE_V5.md`](docs/VFX_PRODUCTION_PIPELINE_V5.md)）：正式继续禁止传统低帧率硬跳帧 2D Sprite Sheet，同时将 **Blender 3D Mantaflow 离线烘培的多预设独立 Seed 6-Way + 2D Motion Vector 体积图集** 确立为商业生产核心载体。

```text
Layer 1: Steam Blender 5.3 无头物理仿真与多通道烘培（tools/vfx_bake/）
         ├─ Mantaflow res=96 + Noise ×2 (192 有效分辨率) → Cycles CUDA (RTX 3060 Ti, 8.86×) + OIDN 去噪
         ├─ 多预设独立 Seed（--preset hero_fireball / billow_smoke + --seed）产出 64 帧 8×8 2048×2048 四件套
         └─ 5 种水密物理碎裂玄武岩 (.obj, 310~410 tris) + 48 射线 BVH 凹缝 AO 顶点色
          │
          ▼
Layer 2: Unity 6 商业级实时渲染、AAA 材质升级与导演打击感底座（packages/com.local.vfx-core/）
         ├─ VFX_Production_6WayMotionVector.shader（SRP Batcher、防跨格渗色光流双帧插值、真世界空间径向爆心内反弹光 + 黄昏月光顶缘）
         ├─ VfxPostProcessImpulse.cs（URP Global Volume 毫秒脉冲 + 多频震屏 + 动态黑体爆燃点光源）
         └─ AAA 3 项协同升级：GroundImpact（厚重烟熏焦炭底晕 + 径向由外向内冷熄）、DarkRockLit（爆心逆光热边）、HeatHaze（中空环形冲击波 0 切柱）
          │
          ▼
Layer 3: 反虚高「商业标杆 VFX 审图 Skill」（.agents/skills/vfx-production-critic/SKILL.md）
         └─ 12 帧 dt=0.05s 连续条硬锁 + v4 vs v5/v5.5 同框对比 + 商业 6 特征硬扣 + 实战庭院双光照 + 强制 3 大主美挑刺
```

### 2. 三大新增核心模块（含 v5.5 深度雕琢升级）

#### 模块 A · Steam Blender 5.3 无头流体与碎岩烘培工具链（`tools/vfx_bake/`）

| 脚本路径 | 核心能力与实测基线 |
| :--- | :--- |
| [`tools/vfx_bake/probe_blender.py`](tools/vfx_bake/probe_blender.py) | 无头探针与性能基准：验证 Steam `Blender 5.3.0` `--background --factory-startup` 零弹窗启动（`478 ms`）、`RTX 3060 Ti` **Cycles CUDA `8.86×`** 相对 CPU 加速（256² 32 spp 约 `1.08 s/帧`），实测淘汰体积下全 0 的 Cycles Vector Pass，确立纯 NumPy 4 级金字塔光流主路线（f05→f06 残差 MAE 降低 `62.3%`） |
| [`tools/vfx_bake/bake_explosion_6way.py`](tools/vfx_bake/bake_explosion_6way.py) | 生产级 64 帧 `8×8` `2048×2048` 流体四件套烘培（支持 `--preset {hero_fireball,billow_smoke}` 与 `--seed <int>`）：Mantaflow **`res=96` + Noise `×2`**（192 有效分辨率）解算 + Cycles CUDA 6 轴光照与物理黑体自发光 + 4 级金字塔密集光流，内置 6 轴方向量化自检、安全边距自动构图、0 孤立飞点净化与临时 `.vdb` 清理；**v5 主火球**（`hero_fireball`）光流 MAE `-44.54%`、`maxDispPx=3.2657`、`>= 7.42%` 留白；**v5.5 第 2 套独立 Seed 翻滚暗炭浓烟**（`billow_smoke`, `seed=202612`）实测 **0 边框溢出、`8.98%` 留白、光流 MAE `-36.1%`、`maxDispCellUv=0.011432`** |
| [`tools/vfx_bake/bake_fractured_rocks.py`](tools/vfx_bake/bake_fractured_rocks.py) | 物理碎裂玄武岩族生成：Voronoi 多平面切削产出 **5 种形态迥异的 100% 水密玄武岩**（`v5_basalt_chunk_01~05.obj`，`310~410 tris`，0 边界边/0 非流形边/0 NaN）+ **48 射线 BVH 光追凹缝 AO 顶点色** + Smart UV 展开 + 右手系 Y-up 导出与影棚校验图 |

#### 模块 B · Unity 6 生产级实时渲染、AAA 着色器升级与导演级打击感底座（`packages/com.local.vfx-core/`）

> **v5.5 工程门禁**：全部 4 项 AAA 着色器与驱动升级均保持 **100% 向后兼容**，全量通过 **84/84 DirectX FXC `/WX` 变体真编译** 与 **`dotnet build` 0 告警**校验。

| 核心资产 | 定位与工程关键特性（含 v5.5 AAA 升级） |
| :--- | :--- |
| [`VFX_Production_6WayMotionVector.shader`](packages/com.local.vfx-core/Shaders/Production/VFX_Production_6WayMotionVector.shader) | **生产级 6-Way + 光流流体着色器**（`VFXCore/Production 6-Way MotionVector`，详见 [`Shaders/Production/README.md`](packages/com.local.vfx-core/Shaders/Production/README.md)）：URP 17 + **SRP Batcher** 100% 兼容、全 `shader_feature_local`；支持 Shuriken Flipbook 与单 Quad 双模式、半纹素钳位防跨格渗色双帧光流插值、6-Way 主光（暗室兜底）+ 半球环境光 + 黑体自发光与软粒子；**v5.5 升级**：新增**真世界空间径向爆心内反弹光**（迎爆内壁暖橙透亮、背爆厚重炭黑）与**黄昏月光顶缘轮廓光**（夜空不吃底） |
| [`VfxPostProcessImpulse.cs`](packages/com.local.vfx-core/Runtime/Impact/VfxPostProcessImpulse.cs) | **URP 导演级打击感驱动**（实现 `IVfxReplayable` 与确定性 `StepSimulation`，同步在 [`Local.VfxCore.Runtime.asmdef`](packages/com.local.vfx-core/Runtime/Local.VfxCore.Runtime.asmdef) 接入 URP 17 运行时引用）：高优先级运行时 Global `Volume`（`priority=120`，零资产污染、销毁自动释放）毫秒曲线驱动 Bloom / ChromaticAberration / Vignette / LensDistortion + 多频衰减镜头震动 + 黑体冷却动态场景点光源 |
| [`VFX_URP_Decal_GroundImpact.shader`](packages/com.local.vfx-core/Shaders/Stylized/VFX_URP_Decal_GroundImpact.shader) + [`VfxGroundDecalDriver.cs`](packages/com.local.vfx-core/Runtime/Impact/VfxGroundDecalDriver.cs) | **裂地贴花径向撕裂 + 熏黑冷熄升级**：在 v5 三次 EaseOut 径向撕裂展开（`startDelay` 前严格隐身杜绝抢跑）基础上，**v5.5 升级**新增**厚重烟熏焦炭底晕**与**径向由外向内热冷却**（外梢裂纹率先冷黑熄灭刻入石砖、中心凹坑保留余温，彻底消除红线贴纸感） |
| [`VFX_Stylized_DarkRockLit.shader`](packages/com.local.vfx-core/Shaders/Stylized/VFX_Stylized_DarkRockLit.shader) | **玄武岩碎块爆心逆光热边升级**：在哑光玄武岩受光与 `Queue=2960` 防贴花穿帮基础上，**v5.5 升级**新增**玄武岩爆心炽热逆光热边（Fresnel Blast Rim Glow）**，起爆瞬间亮核前碎石边缘受火光透射勾勒，落地后随粒子生命周期冷却回哑光暗炭 |
| [`VFX_Distortion_HeatHaze.shader`](packages/com.local.vfx-core/Shaders/VFX_Distortion_HeatHaze.shader) | **热浪折射防锯齿 + 中空冲击波升级**：在 v5 平滑 `smoothstep` 深度衰减与球壳 Fresnel 柔衰减基础上，**v5.5 升级**新增**中空环形冲击波模式（Hollow Ring Shockwave，中心 0 畸变防切柱）**，彻底消除背景石柱与天际线折痕/锯齿切片 |

#### 模块 C · 反虚高「商业标杆 VFX 审图 Skill」与 v5 架构规范

- **审图 Skill 与镜像**：[`.agents/skills/vfx-production-critic/SKILL.md`](.agents/skills/vfx-production-critic/SKILL.md)（文档镜像 [`docs/VFX_PRODUCTION_CRITIC_SKILL.md`](docs/VFX_PRODUCTION_CRITIC_SKILL.md)）
- **v5 管线规范**：[`docs/VFX_PRODUCTION_PIPELINE_V5.md`](docs/VFX_PRODUCTION_PIPELINE_V5.md)（含 4 层工业管线与跨风格零重算复用蓝图）
- **4 条强制反虚高硬锁**：
  1. **12 帧 `dt=0.05s` 连续演进条体检**：呈现静态图片缩放旋转淡出直接硬锁 **`<= 6.5`**，存在明显 8×8 跳帧/切边硬锁 `<= 6.8`；
  2. **`v4 vs v5` 同框对比 + 商业大作 6 特征逐项硬扣**：对标《暗黑破坏神 4》/《黑神话：悟空》/《流放之路 2》，就流体翻卷、6 向自阴影内透、多尺度微粒密度（不足千级硬锁 `<= 7.3`）、精准 4 拍节奏、后处理打击感、实景光照融合 6 项硬扣；
  3. **Combat Courtyard 实战庭院双光照验收**：拒绝仅靠空棚打高分，核验石砖/柱体 PBR 实时受光、地裂/碎岩物理交互与白昼可读性；
  4. **强制 8 年经验主美 3 大最刺眼毛病**：即便总分 `>= 8.0` 签放，仍强制定位 3 个最刺眼真实工艺短板（帧号、现象、代码根因与改法），禁用空洞吹捧修辞。

### 3. 首块旗舰标杆四代实测战绩：`FX_V5_DarkFantasy_ProductionExplosion`

严格按反虚高残酷商业标尺完成四代同框实拍检验，Unity 6 EditMode 自动化测试升级为 **`30/30` 全绿**，实测跃迁如下：

| 迭代代际 | 商业 6 特征扣分 | 触发天花板硬锁 | 最终商业得分 | 裁决与定位 | 核心实证 |
| :--- | :---: | :---: | :---: | :---: | :--- |
| **v4 基线**（`V4_06`） | `-5.7` | `<= 6.5` / `<= 7.3` | **`5.9 / 10`** | `REWORK`（AI 半成品） | 单图缩放溶解、中后段呈灰雾、单一低模碎岩、缺实战场景照亮 |
| **v5 R1**（首版装配） | `-1.8` | `<= 7.3` + 3×P0 | **`7.0 / 10`** | `REWORK`（独游过渡） | 实锤 5 刀源码根因：石砖程序纹理 `std=1.9` 平滑泥塑、热浪硬 `step` 切柱锯齿、6-Way 队列倒挂与米老鼠对称、地裂 `t=0.00s` 抢跑、小微粒仅 `465` 颗 |
| **v5 R2**（5 刀外科精调后） | `-0.8` | `无`（全解） | **`8.2 / 10`** | `PASS / SIGN-OFF` | 较 v4 累计 `+2.3` 分（较 R1 `+1.2`），跨入 `8.0~8.8` 商业可交付档：石砖 `std=22.91`（12× 复活）+ 峰值点光场景照亮 `+99.3%`、0 锯齿切片、前景暗烟包覆亮核、5 种碎岩 + `2,130` 颗多尺度微粒、48 帧像素级闭环 |
| **v5.5 R3**（AAA 深度雕琢后） | **`-0.5`**（**6 特征全 `PASS`**） | **`无`（0 硬锁 / 0 P0 / 0 回退）** | **`8.7 / 10`** | **`PASS / SIGN-OFF`** | **较 v4 累计 `+2.8` 分（较 R2 再涨 `+0.5`），稳居 `8.0~8.8` 商业生产级上沿标杆**：双独立 Seed 2K 流体图集去叠片 + 世界径向爆心反弹光 + 黄昏月光顶缘（特征 2 `0.0` 扣分）；焦坑厚重熏黑底晕与由外向内冷熄融地；玄武岩爆心热边 + 100% 落地冷却 + 抛物线黑烟拖尾；中空冲击波环 0 柱边折痕/锯齿；晚拍孤立长红线清零；48 帧首尾像素级无缝闭环（`mean_abs_diff = 0.000000`） |

#### v5 / v5.5 高清对比动图与 H.264 MP4 验货导览（`vfx-lab-u6/Reports/showcase_gifs_v5/` + `gif_manifest_v5.json`）

全部 3 组资产均为 **48 帧 @ `20fps`（`0.00s ~ 2.35s` 完整 `2.40s` 闭环，`maxMagenta = 0.000%`）**，同步提供 2-pass 调色板 GIF 与 `libx264 crf=16` H.264 MP4：

| 文件名（`.gif` / `.mp4` 双格式） | 分辨率 | 内容说明 |
| :--- | :---: | :--- |
| **`COMPARE_v4_vs_v5_dark_fantasy_courtyard`** | **`1120 × 620`** | **★ 旗舰同机位同步对比**：左 `v4 (5.9/10)` vs 右 `v5.5 R3 (8.7/10)`，直观展现双独立 Seed 6-Way 翻滚体积、径向爆心反弹光、5 种带热边碎岩、`2,130` 粒子、熏黑冷熄焦坑与庭院石柱动态照亮代差 |
| `V5_HERO_dark_fantasy_courtyard_dusk` | `640 × 640` | `FX_V5_DarkFantasy_ProductionExplosion` 黄昏实战庭院单机位完整演进（含黄昏月光烟顶轮廓） |
| `V5_HERO_dark_fantasy_courtyard_daylight` | `640 × 640` | `FX_V5_DarkFantasy_ProductionExplosion` 白昼强光实战庭院验收（检验双图集厚重黑烟体积、熏黑焦坑与 0 热浪切柱） |

---

## 五、v4「先设计、再内容」三端同步体系与 6 方向爆炸视觉品鉴盘

### 1. 核心理念升级：废除伪指标，确立「三端同步 + Style Contract Cards + Visual Veto First」

v3 阶段验证了日式赛璐璐（`VFX_Stylized_CelExplosion.shader`）的正确路线，但在水墨、赛博与暗黑三套风格上暴露出 **“美术设计—工程实现—审图提示词”三端割裂** 与 **伪工程指标绑架美术** 的根因问题。v4 通过 [`docs/VFX_STYLE_DESIGN_GRAMMAR.md`](docs/VFX_STYLE_DESIGN_GRAMMAR.md)（v4.0）与 [`docs/VFX_PROMPT_CONTRACT_V4.md`](docs/VFX_PROMPT_CONTRACT_V4.md) 彻底重构内容生产规范：

- **永久废除 v3 伪工程指标与错误载体**：
  - 废除机械门禁 `Mesh Jaccard = 0.000`（不再为凑“零共用网格”硬造反物理模型，允许按真实物理/美术需求合理选用 Billboard、光滑折射半球、哑光碎石等基础载体）；
  - 废除水墨塑料弯片（`vfx_ink_splash_fan` + `InkSlash` 冒充爆炸主体）、赛博浮空八面体水晶塔/竖柱/绿砖（`vfx_cyber_octa_cage` / `laser_beam` / `voxel_shard`）、暗黑空心锯齿碗（`vfx_fantasy_blast_crown`）与护盾发光“红橡皮泥”碎岩，以及全屏灰白放射壁纸式廉价顿帧。
- **建立 Style Contract Cards（唯一真源）与缺失能力强制阻塞**：
  - 每一种 `(targetStyle, expressionMode)` 由固定的 4 栏 **Style Contract Card**（真实对标拆解 / 美术与节奏 / 专职 Shader·载体·贴图白名单 / 视觉否决红线）唯一锁定；
  - 缺专职 Shader 即触发 `BLOCKED` 立项补 Shader，**严禁拿旧 Shader 硬凑**；
  - 正式支持 **同一美术风格下探索多种爆炸表达方向（`expressionMode`）**（如日式赛璐璐双路线 `1A volumetric_cel` vs `1B kinetic_comic`、国风水墨双路线 `2A wet_diffusion` vs `2B calligraphy_splash`）。
- **Visual Veto First（视觉一票否决制 QA）**：
  - 严禁将 `Mesh Jaccard`、图层数、粒子数等工程指标计入视觉得分；
  - 审图强制两阶段：**Step 1 盲检视觉一票否决红线**（命中任意 1 条即锁定 `0/10` 分 `VETO REJECT`），**Step 2 仅在严格 0 否决项后** 才按真实对标贴合度、双光照可读性、节奏演化与构图洁净度细评签放。

```text
Layer 1: 语义设计意图 (vfx_intent.v1.json) + (targetStyle, expressionMode)
          │
          ▼  Style Contract Card（docs/VFX_STYLE_DESIGN_GRAMMAR.md v4.0 — 唯一真源）
             ├─ 真实对标拆解  ├─ 美术与节奏  ├─ 专职 Shader/载体/贴图白名单  └─ Visual Veto 红线
             └─ 缺失专职渲染能力 → 强制 BLOCKED 先立项补专职 URP 17 Shader，严禁旧 Shader 硬凑
          │
          ▼  Unity 6 URP 17 专职 Shader 底座（12 个 URP 17 Shader：8 Stylized + 4 Core）
             └─ 同步构建「6 方向爆炸视觉品鉴盘」（Daylight & Darkroom 双光照 3×2 实拍）
          │
          ▼  Visual Veto First 独立审图门禁（docs/VFX_PROMPT_CONTRACT_V4.md）
             └─ Step 1 零否决项红线盲检 → Step 2 四维细评（6/6 全员 >= 8.5，均分 8.7/10 PASS）
```

---

### 2. 新增 4 个专职 URP 17 Shader（全包总计 8 Stylized + 4 Core = 12 个 URP 17 Shader）

本次 v4 在 [`packages/com.local.vfx-core/Shaders/Stylized/`](packages/com.local.vfx-core/Shaders/Stylized/README.md) 下新增 **4 个专职风格化 URP 17 Shader**，与原有 4 个风格化 Shader（`CelExplosion` / `InkSlash` / `CyberPolar` / `URP_Decal_GroundImpact`）及 4 个核心 Shader（`Uber_FlowDissolve` / `Ribbon_Trail` / `Mesh_FresnelShield` / `Distortion_HeatHaze`）共同构成 **12 个 SRP Batcher 兼容、明暗双通的零序列帧 URP 17 Shader 体系**：

| v4 新增专职 Shader | Inspector 菜单路径 | 核心渲染数学与双光照特性 |
| :--- | :--- | :--- |
| [`VFX_Stylized_InkDiffusion.shader`](packages/com.local.vfx-core/Shaders/Stylized/VFX_Stylized_InkDiffusion.shader) | `VFXCore/Stylized Ink Diffusion` | **国风水墨爆炸专职**：流场宣纸渗化 UV 扭曲 + 湿边聚墨（Wet-Edge Darkening）+ 焦/浓/重/淡/清五色墨阶 + 宣纸纤维肌理 + 柔和暗室冷白雾白轮廓（无生硬铁丝边）+ 克制朱砂/淡金核内蕴；贴地默认关软粒子防深度吃边 |
| [`VFX_Stylized_CyberEMP.shader`](packages/com.local.vfx-core/Shaders/Stylized/VFX_Stylized_CyberEMP.shader) | `VFXCore/Stylized Cyber EMP` | **硬核赛博 EMP 专职**：透明空间折射（`_USE_SCREEN_REFRACT` 采样场景缓冲，告别实心塑料球）+ 3 通道边缘 RGB 色散 + `16fps` 方波抽帧水平故障切片 + 高压电弧与六边形力场波峰 + 深海电蓝暗衬护航白昼锐利度 |
| [`VFX_Stylized_VolumetricCombustion.shader`](packages/com.local.vfx-core/Shaders/Stylized/VFX_Stylized_VolumetricCombustion.shader) | `VFXCore/Stylized Volumetric Combustion` | **暗黑写实黑体燃烧专职**：外层立体受光翻滚炭黑浓烟（支持 `_USE_BILLBOARD_SPHERE_NORMAL` Quad 自动映射 3D 伪球法线 + 暗室影棚兜底光）包裹内腔白热→熔岩橙→血红黑体辐射冷却火核，无卡通描边 |
| [`VFX_Stylized_DarkRockLit.shader`](packages/com.local.vfx-core/Shaders/Stylized/VFX_Stylized_DarkRockLit.shader) | `VFXCore/Stylized Dark Rock Lit` | **暗黑哑光玄武岩碎石专职**：粗糙哑光玄武岩受光 + 屏幕空间微面浮雕与底缝余烬快速冷却；采用 `Queue=Transparent-40`（`2960`）+ `ZWrite On` 晚于 `2950` 地面裂地贴花绘制，100% 规避落地玄武岩顶面地裂贴花投影穿帮 |

---

### 3. v4「6 方向爆炸视觉品鉴盘」直接验货导览（14 枚 20fps GIF + 2 张高清总览图）

#### 6 方向独立二轮 Visual-Veto 终审签放成绩（全员 0 否决，均分 **`8.7/10`**，EditMode **`25/25`** 全绿）

| 槽位 | 风格 × 表达方向 (`expressionMode`) | 对应 Prefab（`Batch5_V4TastingMenu/`） | 专职 Shader 底座与核心视觉 | 二轮终审得分 | 裁决 |
| :-: | :--- | :--- | :--- | :-: | :-: |
| **1A** | `Anime Cel` · `volumetric_cel` | `V4_01_AnimeCel_Volumetric` | `CelExplosion` — 3 阶硬切体积火云簇 + 粗黑描边 + 大弧形硬切破洞（无全屏壁纸） | **`8.9`** | **PASS** |
| **1B** | `Anime Cel` · `kinetic_comic` | `V4_02_AnimeCel_KineticComic` | `CelExplosion`（压扁硬切漫画烟片）+ `Uber Flow` — 黑套框星芒尖刺、电金黄闪电与平面漫画冲击环 | **`8.5`** | **PASS** |
| **2A** | `Ink Wash` · `wet_diffusion` | `V4_03_InkWash_WetDiffusion` | `InkDiffusion` — 宣纸湿边聚墨扩散 + 五色墨阶 + 贴地水墨晕圈 + 暗室柔和冷白雾与克制朱砂 | **`8.8`** | **PASS** |
| **2B** | `Ink Wash` · `calligraphy_splash` | `V4_04_InkWash_CalligraphySplash` | `InkDiffusion` — 豪迈狂草枯笔飞白大撇 + 重力飞墨滴 + 疏密留白张力 | **`8.5`** | **PASS** |
| **3** | `Cyber EMP` · `emp_shockwave` | `V4_05_Cyber_EMPShockwave` | `CyberEMP` — 双层透明空间折射球波 + 六边形科技阵 + 青/品红短切故障条 + `0.95s` 干脆数字断电（零重力） | **`8.6`** | **PASS** |
| **4** | `Dark Fantasy` · `blackbody_combustion` | `V4_06_DarkFantasy_Combustion` | `VolumetricCombustion` + `DarkRockLit` + `URP_Decal_GroundImpact` + `HeatHaze` — 外黑滚烟裹内炽热黑体火核 + 哑光玄武岩崩落（0 贴花穿帮）+ 熔岩裂地缓冷 | **`8.9`** | **PASS** |
| **总评** | **4 风格 × 6 方向整盘** | **12/12 Manifest 0 错误 / `0.00%` 粉红** | **EditMode 自动化测试 `25/25` 全绿** | **均分 `8.7/10`** | **全票签放** |

#### 高清总览验收图（`vfx-lab-u6/Reports/v4_tasting_menu/`）

- **`v4_6dir_tasting_daylight.png`**（`2510×3278`）：白昼真实光照下 6 方向 × 8 关键帧（48 帧）高清同盘验收总览图；
- **`v4_6dir_tasting_dark.png`**（`2510×3278`）：暗室展示棚下 6 方向 × 8 关键帧（48 帧）高清同盘验收总览图。

#### 全部 14 枚 20fps 高清动态 GIF（`vfx-lab-u6/Reports/showcase_gifs_v4/` + `gif_manifest_v4.json`）

全部 14 枚 GIF 采用统一锁定相机、精确同步 `1.60s`（32 帧 @ `20fps`）时间轴与 `tools/gifgen` **256 色 Oklab 感知调色板**（`stage=primary`）编码，零坏帧、零文字截断：

| 文件名 | 类型 / 规格 | 对应方向与说明 |
| :--- | :---: | :--- |
| **`TASTING_v4_6directions_daylight_3x2.gif`** | **★ 旗舰 3×2（1164×831 @ 20fps）** | **白昼真实光照下「6 方向爆炸视觉品鉴盘」同帧同步对比**（上排 `1A / 1B / 2A`，下排 `2B / 3 / 4`） |
| **`TASTING_v4_6directions_dark_3x2.gif`** | **★ 旗舰 3×2（1164×831 @ 20fps）** | **暗室展示棚下「6 方向爆炸视觉品鉴盘」同帧同步对比**，完整呈现折射球波、暗室冷白墨雾与黑体余烬层次 |
| `v4_01_anime_volumetric_daylight.gif` / `v4_01_anime_volumetric_dark.gif` | 单套 512×512 @ 20fps | **1A** `V4_01_AnimeCel_Volumetric` — 日漫 3D 体积卡通火云簇（白昼 / 暗室） |
| `v4_02_anime_kinetic_daylight.gif` / `v4_02_anime_kinetic_dark.gif` | 单套 512×512 @ 20fps | **1B** `V4_02_AnimeCel_KineticComic` — 日漫动感平面星芒闪电与硬切烟片（白昼 / 暗室） |
| `v4_03_ink_diffusion_daylight.gif` / `v4_03_ink_diffusion_dark.gif` | 单套 512×512 @ 20fps | **2A** `V4_03_InkWash_WetDiffusion` — 国风宣纸湿边聚墨与五色墨阶晕染（白昼 / 暗室） |
| `v4_04_ink_calligraphy_daylight.gif` / `v4_04_ink_calligraphy_dark.gif` | 单套 512×512 @ 20fps | **2B** `V4_04_InkWash_CalligraphySplash` — 国风狂草枯笔飞白大撇与飞墨滴（白昼 / 暗室） |
| `v4_05_cyber_emp_daylight.gif` / `v4_05_cyber_emp_dark.gif` | 单套 512×512 @ 20fps | **3** `V4_05_Cyber_EMPShockwave` — 硬核赛博 EMP 空间折射球波与 RGB 故障切片（白昼 / 暗室） |
| `v4_06_dark_fantasy_daylight.gif` / `v4_06_dark_fantasy_dark.gif` | 单套 512×512 @ 20fps | **4** `V4_06_DarkFantasy_Combustion` — 暗黑外黑浓烟裹内黑体火核与玄武岩裂地（白昼 / 暗室） |

---

## 六、v3 内容设计层（历史里程碑）：两层跨引擎风格化架构

> **v4~v8.2 演进说明**：本节完整保留 v3 确立的 **Layer 1 语义意图 → Style Design Director → Layer 2 `.vfxbundle` → Unity 6 纯声明式编译** 跨引擎工程基础设施；其中 v3 曾使用的 `Mesh Jaccard = 0.000` 门禁及水墨弯片/赛博水晶塔/暗黑皇冠碗已于 **v4.0 正式废除**，由上文第五节的 **Style Contract Cards + 4 套专职 URP 17 Shader** 与第一~四节的 **v5~v8.2 商业生产级体积/流体管线** 接管演进。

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

## 七、v2 现代多风格 & 跨引擎 OpenVFX 工作流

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

## 八、4 页 × 16 套交互式画廊快速体验（`VFXShowcaseGallery.unity`）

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

## 九、v1 经典 8 套 20fps 高清动态 GIF 导览（13 枚）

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

## 十、跨项目稳定工作流结构与一键命令

本仓库仅对纯源码、Shader、工具脚本、审图 Skill 与工程规范进行版本管理，跨项目可直接复用：

### 目录与模块总览

| 路径 | 定位与核心资产 |
| :--- | :--- |
| `packages/com.local.vfx-core/` | **Unity 6 本地 UPM 核心包**：**14 个 URP 17 Shader**（v5~v8.2 **2 套生产级 Shader** [`Shaders/Production/README.md`](packages/com.local.vfx-core/Shaders/Production/README.md)：100% 原创耦合双场真 3D 体积光线步进 [`VFX_Production_VolumetricBlast3D.shader`](packages/com.local.vfx-core/Shaders/Production/VFX_Production_VolumetricBlast3D.shader)（`64³` 噪声、零 IGN 半调 84 步自适应壳层 + 2 步二分精化、正交 3D Domain Warping，100% 兼容 v7）+ 6-Way 光流 [`VFX_Production_6WayMotionVector.shader`](packages/com.local.vfx-core/Shaders/Production/VFX_Production_6WayMotionVector.shader) + v2~v6.1 **8 套风格化专职 Shader** [`Shaders/Stylized/README.md`](packages/com.local.vfx-core/Shaders/Stylized/README.md) 含熏黑冷熄地裂与世界空间迎爆定向热边玄武岩 + v1/v5.5 **4 套核心 Shader**，含防锯齿与中空环形冲击波增强版 `VFX_Distortion_HeatHaze.shader`）+ `VFXCommon.hlsl` + 8 标准 UNorm8 3D Mesh 生成器 + `VfxParamTool` + **OpenVFX 纯声明式编译器与双向桥接**（`Editor/OpenVfx/`）+ **双场真 3D 体积爆炎/导演级后处理/光照/顿帧/贴花驱动**（[`VfxVolumetricBlastDriver.cs`](packages/com.local.vfx-core/Runtime/Impact/VfxVolumetricBlastDriver.cs)、`VfxPostProcessImpulse.cs`、`VfxImpactFrameDriver.cs`、`VfxGroundDecalDriver.cs`、`Runtime/Gallery/`）（详见 [`packages/com.local.vfx-core/README.md`](packages/com.local.vfx-core/README.md)） |
| `tools/vfx_bake/` | **v5 ~ v6.1 Steam Blender 5.3 无头流体与碎岩烘培工具链**：`probe_blender.py`（RTX 3060 Ti CUDA 8.86× 加速与光流基准探针）、`bake_explosion_6way.py`（Mantaflow `res=96` + Noise `×2` 64 帧 8×8 2K 6-Way/黑体/光流四件套烘培，支持 `--preset {hero_fireball,billow_smoke,flowing_plume,wispy_roll}`、`--seed` 与 `lateFrameFlowCheck`）、`bake_fractured_rocks.py`（5 种水密碎裂玄武岩 + 48 射线 BVH 凹缝 AO 顶点色） |
| `.agents/skills/vfx-production-critic/` | **v8.2 反虚高「商业标杆 VFX 审图 Skill」**：[`SKILL.md`](.agents/skills/vfx-production-critic/SKILL.md)（字节级 SHA-256 一致文档镜像 [`docs/VFX_PRODUCTION_CRITIC_SKILL.md`](docs/VFX_PRODUCTION_CRITIC_SKILL.md)，SHA-256：`f729f76f...594414a9`），锚定 `v4=5.9 / Pyro Technix 1.21=6.0 / v7=6.2 教训 / v5.5=7.0 / v6.1=3.5`，固化前段 `0.05~0.60s` + 中后段 `0.65~1.80s` 双 12 帧连续条硬锁、同框对比、商业 6 特征硬扣、Combat Courtyard 双光照验收、**铁律 5「人类第一眼直觉四红线」（5A 体量主次 `<=5.5` / 5B 一体火转烟零二次冒烟 `<=5.5` / 5C 稳重心真沸腾 `<=5.5 / <=6.5` / 5D 宏观火光非线性收缩、烟云真外扩与干脆时长、地表 `1:1.0~1.3` 咬合及 768px 清晰度）**与强制 3 大主美挑刺 |
| `docs/VFX_PRODUCTION_PIPELINE_V5.md` | **v5 商业生产级 VFX 管线架构规范**（Blender 离线流体烘培、Unity 6 6-Way + 光流与后处理打击感、跨风格零重算复用蓝图与性能预算） |
| `tools/vfxpkg/` | **OpenVFX 风格设计导演、校验与异形网格工具集**：`style_director.py`（Layer 1 → 风格重设计导演）、`test_style_director.py`（8 包回归单测）、`examples/`（Layer 1 意图样例）、`mesh_sculptor.py`（14 种异形 `.obj`/`.glb` 确定性生成）、`bundle_validator.py`（`.vfxbundle` 静态深检）、`self_test.py`（端到端自检）（详见 [`tools/vfxpkg/README.md`](tools/vfxpkg/README.md)） |
| `tools/texgen/` | **确定性程序化贴图与 6 元素 LUT 生成器**：纯 Python（`numpy` + `Pillow`），同 `--seed` 字节级复现，输出 512×512 严格周期无缝噪声、四边归零粒子遮罩与 256×4 六元素 LUT（详见 [`tools/texgen/README.md`](tools/texgen/README.md)） |
| `tools/gifgen/` | **暗底/明底抗色带 256 色 Oklab GIF 与多宫格合成器**：零外部二进制依赖，解决暗底泛绿/色带/闪烁与体积膨胀，支持 `single`、`grid`（2×2 / 3×2 / 4×2 / 3×1）与 `contact-sheet`（详见 [`tools/gifgen/README.md`](tools/gifgen/README.md)） |
| `docs/VFX_STYLE_DESIGN_GRAMMAR.md` | **OpenVFX v4.0 风格化内容设计语法总规范**（废除伪指标，确立四大风格 × 6 表达方向《Style Contract Cards》唯一真源与专职 Shader 绑定，配套 [`docs/schemas/vfx_intent.v1.schema.json`](docs/schemas/vfx_intent.v1.schema.json)） |
| `docs/VFX_PROMPT_CONTRACT_V4.md` | **OpenVFX v4.0 工程与 QA 提示词同步协议**（三端同步铁律、专职 Shader 白名单/黑名单、缺失能力强制阻塞协议与 **Visual Veto First** 视觉一票否决审图门禁） |
| `docs/OPENVFX_SPEC_V1.md` | **OpenVFX 开放跨引擎实时特效规范 v1.0**（配套 Layer 2 Schema [`docs/schemas/vfx_spec.v1.schema.json`](docs/schemas/vfx_spec.v1.schema.json)） |
| `docs/VFX_PIPELINE_U6.md` | **Unity 6 无序列帧 VFX 管线总规范**（URP 17 渲染基线、Custom Vertex Streams 协议、命名与目录约束、QA 门禁） |
| `docs/RECIPES_BATCH1.md` | **Batch 1 四套特效蓝图**（Fireball / IceSpikeBurst / ArcSlash / EnergyShield） |
| `docs/RECIPES_BATCH2.md` | **Batch 2 四套特效蓝图**（LightningStrike / MagicCircleAura / MeteorImpact / PoisonVortex） |
| `F:\workwork\tools\Comfy-Desktop` | **跨项目公用 ComfyUI 路径**（用于按需 AI 生成单张核心无缝贴图；启用与接入说明见该目录下 `README_SHARED_TOOL.md`） |

### 常用一键命令

#### 0. v5 ~ v6.1 Blender 5.3 无头烘培 64 帧 2K 持续流动 6-Way 流体四件套与 5 种碎裂玄武岩

```bash
# 1. 环境与 RTX 3060 Ti CUDA / 光流冒烟探针
python tools/vfx_bake/probe_blender.py --out _asset_inbox/v5_blender_probe --res 48 --frames 8 --target-frame 6

# 2. v6 持续流动羽化主烟柱四件套（f24=63.5%/f44=60.0% 羽化，lateMeanFlowPx=5.93px，有效厚度 -91.2%）
python tools/vfx_bake/bake_explosion_6way.py --preset flowing_plume --seed 202605 --res 96 --frames 64 --cell-size 256 --out _asset_inbox/v5_blender_bakes/v6_flowing_smoke/plume

# 3. v6 贴地冲击烟浪 & 余韵轻烟丝四件套（f24=57.4%/f44=54.4% 羽化，f30->f55 位移 24.88px）
python tools/vfx_bake/bake_explosion_6way.py --preset wispy_roll --seed 202609 --res 96 --frames 64 --cell-size 256 --out _asset_inbox/v5_blender_bakes/v6_flowing_smoke/wispy

# 4. v5/v5.5 兼容预设：主火球（hero_fireball）与独立 Seed 浓烟（billow_smoke）
python tools/vfx_bake/bake_explosion_6way.py --preset hero_fireball --out _asset_inbox/v5_blender_bakes/dark_fantasy_explosion --res 96 --frames 64 --cell-size 256 --samples-6way 24 --samples-emit 16
python tools/vfx_bake/bake_explosion_6way.py --preset billow_smoke --seed 202612 --out _asset_inbox/v5_blender_bakes/dark_fantasy_smoke_alt --res 96 --frames 64 --cell-size 256 --samples-6way 24 --samples-emit 16

# 5. 5 种水密碎裂玄武岩 + 48 射线 BVH 凹缝 AO 顶点色导出
python tools/vfx_bake/bake_fractured_rocks.py --out _asset_inbox/v5_blender_bakes/dark_fantasy_explosion
```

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

## 十一、本地工作区约定（资产与代码严格分离）

以下本地目录已配置在 `.gitignore` 中，不提交至 git 仓库，确保仓内 **零 EULA 素材、零二进制贴图大包、零平台临时文件**：

| 目录 | 用途 | 版本控制 |
| :--- | :--- | :--- |
| `vfx-lab-u6/` | Unity 6 主开发与验证沙盒工程（含 `VFXCombatCourtyard` 实战庭院、4 页画廊场景、Prefabs 与 `Reports/v8_combat_blast_benchmark/`、`Reports/showcase_gifs_v8/`、`Reports/v7_volumetric_benchmark/`、`Reports/showcase_gifs_v7/`、`Reports/showcase_gifs_v6/`、`Reports/v6_flowing_benchmark/`、`Reports/showcase_gifs_v5/`、`Reports/v5_production_benchmark/`、`Reports/showcase_gifs_v4/`、`Reports/v4_tasting_menu/`、`Reports/showcase_gifs_v3/`、`Reports/v3_true_styles/`、`Reports/showcase_gifs_v2/`、`Reports/showcase_gifs/` 预览成品） | 忽略 |
| `_asset_inbox/` | 原始素材收件箱（`v5_blender_bakes/v6_flowing_smoke/` 与 `dark_fantasy_*` 2K 6-Way/光流四件套及玄武岩 `.obj`、程序化贴图输出、14 种异形 `.obj`/`.glb` 网格、风格英雄主视觉贴图、CC0 素材包） | 忽略 |
| `.ffpane/tasks/`、`.ffpane/threads/`、`.workbench/` 等 | 本地协作与运行临时目录 | 忽略 |
