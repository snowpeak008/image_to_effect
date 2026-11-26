# 开发记忆与恢复指南

> ## 路线宪法（每次会话恢复先读，2026-09-05 起）
> **读 `docs/rules/ADR-010_CONTENT_PARADIGM.md`。** 一句话：这是**通用美术特效生产线**，目标是覆盖尽可能多的 2D/3D 特效类型、只依赖 Unity；内容轴（原型×元素）与风格轴（首批卡通/像素）独立；特效产物 = 自包含预制体，**资产外（后处理/相机/UI/全局光）一律不碰**只开接口；**绝对禁止序列帧**；旧内容资产全部清理。**任何以单一具体特效为目标的任务卡即为偏离**——派卡前写覆盖面声明，例子只许进样片清单。T1 火球是这次纠偏的触发点，不是目标；治理/交付外壳（契约、门禁、三入口、AI 回路、测试基线 1106）不在推翻范围。
> **工作闸读 `docs/rules/WORKING_GATE_DESIGN_FIRST.md`。** 未过开工四件套禁写 shader / 组装器 / 预制体；未独立眼睛对着认可稿看像素、未经用户终审，禁写「质感过」。
>
> **在途状态快照（2026-09-16，火撤回换结构，装回聚尖软舌）**：
> 雷电已过，禁止再改。用户否决 Y 巷道 / 滑动 4 团 / 大烟垫：要在原版上优化，不许换设计。已装回聚尖软舌 + 原烟叶。**不是质感过。** 须停一次 Play 再看。下一刀只许微调这一版。
> **契约**：火 `sha256:4e141506…`；冰 `sha256:ca471e51…`；雷 `sha256:6c946990…`（用户已签）。
>
>> **历史快照（2026-09-07 深夜，契约销号+双轮独立评审完成，待用户终审——此后停法重来，本条不再是接手指令）**：
>> **接手第一件事**：若用户已终审火球——通过则按"后续队列"铺开（冰刺爆发/雷电爆炸），不通过则按批评面开 C2 修复轮（visual-qa 流程已跑熟，直接沿用）。未终审则请用户看：worktree `D:\wt\i2s-solo` 打开 Unity `Assets/VFX/Gallery/VFXGallery_3D.unity` Play（画廊第三页 projectile_linear×fire）或直接看 `docs/design/paradigm/solo-review/round54_side.png`（+f70/f80 三帧序列）。
>> **本轮完成（round46~54，HEAD `ec7a17b1` 共 38 笔，工作区干净）**：契约 `fireball_projectile_contract.json`（hash `1d538b85` 未变）10 条销号完毕。流程实跑：主 agent 按契约实现 → 派 visual-qa 独立评审 C0（`4be04fe0`，VISUAL_FAIL：尾段偏橙/丝带孤岛/火星 3~5 颗/头尾梯度反转，4 fail 2 uncertain）→ C1 修复轮逐条落 → 二派独立评审 C1（`041aa0f4`，**全 8 条视觉 pass、0 回退，路由 VISUAL_UNCERTAIN 仅剩 fb.head.whitehot 8bit 无法验证）→ 主 agent 加 HDR ROI 诊断（ARGBHalf 原始线性帧，head/mid ratio 3.87≥2.5）解扣最后一条。**关键修法（防遗忘）**：①尾段深红=cel 后按尾距乘 (0.58,0.42,0.7)（round51 实测 129/25/0 正中认可稿档）；②丝带孤岛 root cause=lane 数随尾距连续增长导致车道边界扫过丝带——改双嵌套 s-不变格（粗格全程+细格尾段渐入 2.2x）+脊线撕裂地板 0.18+脊线连续性下限，孤岛率 10.4%→0.0%（洪泛连通检查）；③头锐尾散=edgeBand 随尾距 +0.16 羽化；④混合=premultiplied `Blend One OneMinusSrcAlpha` 单 pass 滑变（头中段加法/尾段 alpha，tail_color=hybrid 用户决策落地）；⑤烟幕=双 veil quad+FBM 3 octave 团块化（coverage 用对比噪声/颜色用原始噪声——混用会把团块顶亮拉出色板）。**遗留登记**：契约 captureProfile 仍 PENDING_FIRST_FORMAL_BUILD（1024x768 vs 实际 1280x960、sceneHash/prefabManifestHash 未绑定）——正式 gate 前必须绑定否则 EVIDENCE_INVALID；C1 评审的认可稿差距清单（烟幕色相偏棕灰/尾段构图密度/头光同心阶梯环/中段黄档偏冷/火星分布集中）留给用户终审参考，均非契约 fail 项。**顺带修**：round34 遗留 GlowStack 改动未重登记 AllowList 哈希（WL-1 潜伏红）。基线：EditMode 592/592（门禁 20 格含）/.NET 1106。评审纪律沿用：子 agent 自评不作验收证据；两轮评审均 advisory mode（S0a 未校准），正式 L4 只能用户授予。
>
>> **历史快照（2026-09-07 晚，会话切换交接——契约流程已立，火焰投射物对稿在途）**：
> **接手第一件事**：读 `docs/design/concepts/fireball_projectile_contract.json`（设计契约，contractHash `1d538b85`，design-director 校验器已过）+ `fireball_projectile_APPROVED.png`（用户认可稿=唯一视觉对照）+ 本快照，然后按契约逐条实现销号。
> **流程现状（多轮用户裁定后的定版，不可回退）**：①设计稿先行（概念图→用户选稿→认可稿=工程对照）；②**契约先行**（`docs/skills/unity-vfx-design-director` 出 10 条带权威判据的需求，视觉语义决策 NEEDS_USER_DECISION 问用户——本契约已含 3 项用户决策：尾段分段混合/烟幕按稿体量/终审只看最终 Play 效果）；③实现按契约销号；④`docs/skills/unity-vfx-visual-qa` 独立评审（子 agent 自评永不作验收证据——脏测试裁定）；⑤主 agent 亲眼看帧初审；⑥用户终审。45 轮盲试循环已废止（用户裁定"不会设计/需求拆分大问题"，skill 在库未用是主 agent 失职，已复盘登记）。
> **工程现场**：worktree `D:\wt\i2s-solo`（分支 `task/T2cv-solo-sample`，HEAD `ab6a99f1` 共 34 笔，工作区干净）。对象 = projectile_linear×fire×cartoon×3D（`Assets/VFX/Generated/3d/projectile_linear_fire_cartoon/`）。**round45 现状 vs 契约 10 条**：头部白热✓(fb.head.whitehot 待测)/加法发光已改(fb.body.emissive 待测,round44"图片感"root cause=alpha 遮挡混合已修)/四级色带部分(尾段被加法提亮偏橙,需按契约 tail_color=hybrid 决策做分段混合:头中段加法+尾段渐变回 alpha 保深红)/丝带撕裂✓待续/烟幕弱(fb.smoke.weight 需按稿加强)/火星 6~14 颗待调/各向异性✓/节拍 fb.beat.alive 待验。工具链：`tools/Invoke-Unity.ps1`(Compile/EditMode/PlayMode)+BuildOneFromBatchmode(env: VFX_SAMPLE_ARCHETYPE=projectile_linear VFX_SAMPLE_ELEMENT=fire VFX_SAMPLE_DIMENSION=3d)+截帧(env: VFX_SOLO_PREFAB=上述 prefab 路径 VFX_SOLO_ROUND=N VFX_SOLO_VIEW=side)；轮次至 round45，图在 `docs/design/paradigm/solo-review/`。基线：门禁 153/EditMode 574/.NET 1106（solo 分支上门禁 20 格计数与 A/B/C 三原型断言在库）。
> **效率纪律（用户批评 45 轮 token 浪费后定版）**：动工前过发光体检查表（混合模式/HDR 进 Bloom/量化只管结构/网格边界余量）；变体批跑替代单参迭代；一次失败必读码禁盲试第二次；大方向节点早叫用户看。**运维**：子 agent 派发经常触平台限制/断网中断——中断即重派（任务书自足），主 agent 可亲手开发（照实登记）；禁嵌套 Task；PowerShell 5.1 禁 &&；`STYLE_CATALOG_v1.md` 反复换行漂移发现即 checkout 还原勿提交；solo-review 目录 Get-ChildItem 偶发空用 cmd /c dir。
> **后续队列**：契约销号完 → visual-qa 独立评审 → 用户终审火球 → 通过后同法铺开（冰刺爆发/雷电爆炸=用户参考图真题库；冰护盾已裁伪命题作废但其技术面保留）→ T3 技术族逐族落地（GPU .vfx 引包裁定等输入清单在 T2C_REPORT §9 与状态板）。主仓 master `38980fe1` 与 origin 同步。
>> **在途状态快照（2026-09-06 深夜，单样片攻坚：壳体透光冰已达成，氛围层在途）**：
> **策略转向（用户指令）**："不要做一堆特效了，先做一个，我直接检查质量"——主路径改为单样片攻坚 shield×ice×cartoon×3D（worktree `D:\wt\i2s-solo` 分支 `task/T2cv-solo-sample`），全量 18 格返工降级后台后随平台限制中断废弃（`D:\wt\i2s-t2cv` 分支留档未合并）。
> **平台限制事故与接手**：三个子 agent（单样片 `153eeb0e`/全量二派 `bc79a332` `f4addacc`）同时触 Grok Bot 用量限制；用户指示继续 → **主 agent 亲手开发**（照实登记）：修 `VFX_ShellRipple.shader` 加物体空间 FBM 霜化内部填充（interiorFill 提亮/霜色锁冰蓝域/填充遮内部碎片），round10→12 三轮亲眼看图迭代，**round12 达成"透光冰"读感**；18 样片全量重建修复门禁 17 失败（教训：改共享 shader 后必须 BuildAll），153/153 绿，至 `f9505a07`。
> **氛围层已交付（`20aa7dc5`，round13~24 共 9 笔至 `90ee4b1f`）**：三通用角色层（AmbientDebris/GroundMist/GroundGlow）+ veil 退量化纪律 + 碎屑半球轴向修正 + 接地辉光定稿（高斯尾层暗芯池，两条死路留档：RingPolar 靶心贴纸/热芯加白）+ 呼吸节拍 0.35 + hitAt 涟漪证据帧。门禁 153/153、EditMode 574/574、.NET 1106/0，18 样片同构受益。**主 agent 终审看图（round21 vs 参考 6.png）：静帧质感达标可送用户**——透光冰/亮度分级/硬柔并存/克制碎屑/接地渐变全成立；剩余差距如实登记（碎屑平面亮片/无光针/雾幕缺体积/运动语义，属 T3 GPU+mesh 粒子）。**用户终审（2026-09-07）：比之前好，但仍未达商业化水平，处于"新手自嗨"档**——方向认可、质量线未过。主 agent 差距归因（看图对比参考 5~7.png）：①**轮廓设计感缺失是主因**——光滑半球穹顶本质是"程序员的几何"，参考图的冰是锋利晶簇构成的有设计的剪影（crystal_cluster 生成器在库未用于此原型）；②细节密度差一个量级（参考数百个细元素：光针/冰针/细碎屑，我们 ~6 个元素）；③材质虽透光但缺内部折射层次。下一张卡=**设计轮（非调参轮）**：晶簇几何重构剪影+radial_spike_array+密度提升，仍限通用面。设计轮一派 `63222ce3` 断网停滞后由 `779268ba` 收编 WIP 完成（round25~32 共 9 笔至 `2f4487b7`）：CrystalCluster 环形地插晶冠（拱卫姿态）+NeedleFringe 56 真几何针+碎屑 48 粒+晶面 cel 三档校准+叠层色带宝石纵深+C_over 修复走资产结构（合并层+AlphaTest 深度写）。门禁 153/EditMode 574/.NET 1106 全绿。**主 agent 终审看图（round32 front/top/bloom-off）：三项设计目标（轮廓/密度/内部层次）全部成立，从"程序员的几何"进到"有设计意识的特效"；剩余差距如实登记（折射质感/破土碎块/生长动画/2D 打磨）。用户终审（2026-09-07）：round32 仍判"自嗨产品"，并对系统设计能力表示极大怀疑**。主 agent 复盘：三轮 FAIL（18 格→round21→round32）暴露的是方法问题非参数问题——"构建→看图→修缺陷"循环本质是 QA 不是设计；逐项补齐主 agent 指出的差距（透光/密度/轮廓）是无穷追赶，商业质感来自整体设计语言。**用户拍板（2026-09-07）：设计稿先行**——每个特效先出概念图给用户过目，认可后才做工程。新流程：①主 agent 出概念稿（多方案，标注可实现性=每个视觉成分对应哪个技术族）→②用户选稿/批改→③认可稿作为工程目标（截帧对比的对照物从参考图换成认可稿）→④逐轮截帧对齐认可稿→⑤用户终审。概念稿存 docs/design/concepts/（设计文档非资产，不违素材纪律）。旧的"构建→修缺陷"循环废止。**用户再裁（2026-09-07）：冰护盾题目本身是伪命题作废**——"没人这么做冰护盾"；shield×ice 是范式矩阵推演出的合成题目，不是商业世界真实存在的特效需求。教训登记：单样片攻坚的题目必须选商业真实需求（用户给的参考图三组=火焰投射物/冰刺爆发/雷电爆炸即真题库），不能拿矩阵交叉格当题目。**新题已定（2026-09-07）：火焰投射物**——三张概念稿（彗星焰带/动漫涡旋/熔岩核心）用户选定 **A 彗星焰带**，入库 `docs/design/concepts/fireball_projectile_APPROVED.png` + 拆解文档 `FIREBALL_PROJECTILE_DESIGN.md`（六成分→技术族映射：白热头/焰带硬边剪影(新工作)/烟幕 veil/火星/四级台阶/各向异性；先做 travel 态；验收=截帧与认可稿并排肉眼对齐，主 agent 初审+用户终审）。冰护盾线通用技术面保留复用。**对稿工程卡一派 `e9636709` 触限前实际交付 round33**（第四组装路 projectile_linear+VFX_StreakTear shader+门禁 20 格+画廊第三页+侧视截帧套件）；**主 agent 接手 round34~39**（照实登记）：收编触限遗留 WIP（GlowStack 高斯尾归零+quad 边缘 fade 消黑底矩形穿帮）→修 BuildOne 原型环境变量误建 shield 的坑（VFX_SAMPLE_ARCHETYPE）→sparks 三轴速度曲线同模式修 Unity 硬错→StreakTear 迭代（致密体核/内部焰舌纹理/尾部收束消悬崖/丝带流动波/尾段丝状切分）+veil 提亮+网格加长。**round39 vs 认可稿现状**：焰体加长有流动姿态、四级色带成立、撕裂成立；残余=尾部深红段块状（丝带感欠）、头部白核偏散；round40~44 主 agent 续磨：lane 细分加倍换法生效（尾段细丝带成形）→能量地板两轮被 cel 量化吞掉（root cause=量化在亮度域地板在能量域）→修法带材质 4 档+HdrClamp 1.1（round43 四档色带成立）→尾梢 reach 1.35+中段束腰（round44 彗星轮廓接近认可稿构图）。round45 修"图片感"root cause（用户批评）：焰体 alpha 混合→加法混合（火=发光体）+cel 后重注入档内渐变+HDR 推量；残余=尾段被加法提亮偏橙。至 `ab6a99f1` 共 33 笔。**用户根本性裁定（2026-09-07）：45 轮证明"不会设计、需求拆分有大问题"，并点名既有 skill 未被使用。主 agent 承认失职：`docs/skills/unity-vfx-design-director`（需求→版本化设计契约，禁模糊判据，视觉语义决策必须 NEEDS_USER_DECISION）与 `unity-vfx-visual-qa`（独立按契约销号评审）在库且对症，但 ADR-010 推翻旧范式时被误当旧管线附属品搁置——它们承载的方法论（需求拆分/独立评审）与范式无关。流程再修正：内容卡一律 ①design-director 出契约（视觉语义决策点问用户）→②按契约逐条实现销号→③visual-qa 独立评审→④用户终审。45 轮盲试循环废止**。
> **运维备忘**：solo-review 目录 PowerShell Get-ChildItem 偶发空返回，用 `cmd /c dir`。
>> **在途状态快照（2026-09-06 晚，用户九格判定 FAIL，T2cv 视觉返工在途）**：
> **用户裁定：九格 FAIL**（原话"就不是一个合格的特效……做出来的都是垃圾"）。主 agent 亲眼对比 contact-sheet 与参考图后确认裁定成立。已定位三个技术族级视觉缺陷：①GlowStack/VeilSoft 雾幕层渲染成不透明大色块糊屏（疑卡通量化把衰减压成实心台阶）②SdfCrackBranch 雷电裂纹全黑（HDR 发光路未生效）③整体发灰、四级亮度台阶在像素上没拉开。结构层（穹顶/涟漪/逐跳/消散/接口）用户未否定。
> **验收流程缺陷复盘（已立规矩）**：T2c 全链（测试→数值自评→双组审计→合并）没有任何一环真正看过渲染像素——数值代理全绿但肉眼不合格。**新硬规矩（内容卡调度纪律，2026-09-06 用户批评后定版）**：①合并前主 agent 必须亲眼读渲染帧并与参考图并排对比，不过关即打回，不送用户验收；②**监控内容卡不得只看提交数/脏文件数等过程信号——每次轮询须抽读子 agent 落盘的中间截帧**，视觉跑偏当轮打断纠偏，不等交付；③内容卡任务书必须内置"改→截帧→读图自评→再改"循环（代码卡的"测试绿=完成"判据对美术内容无效，像素才是 ground truth）。根因复盘：主 agent 此前只有代码卡调度经验（测试为真值、审计为闸），把美术卡按代码卡剧本调度是本次事故的直接原因。**脏测试裁定（用户 2026-09-06 晚追认）**：T2c 的视觉质量验收面整体作废——六准则自检+metrics.json 数值代理（作者自己定义自己计算自己宣判）、contact-sheet 作为"通过证据"的引用（无独立眼睛看过）、双组审计的质量一致性结论（只核了脏数据的内部自洽）均为脏测试；**结构性门禁（自包含/组件闭集/禁序列帧/确定性/接口接线）与 EditMode/.NET 回归基线仍有效**。推论：任何子 agent 的读图自评永远只用于其自身迭代加速，不得作为验收证据；视觉验收证据仅认两双独立眼睛=主 agent 亲眼看帧（第一关）+ 用户复判（终审）。
> **T2cv 已派**（一派 `6bae5810` 于 19:35 用户断网时在勘察阶段中断，零提交零 WIP；**重派 `bc79a332`**（Fable 5），任务书加两条：中间截帧逐轮编号入库供主 agent 抽读、自评仅用于迭代不作验收证据；worktree `D:\wt\i2s-t2cv` 基于 `8f46de41`）。**用户改变验收策略（2026-09-06 晚）："先做一个，我直接检查"——新开单样片攻坚卡 `153eeb0e`（Fable 5，worktree `D:\wt\i2s-solo` 分支 `task/T2cv-solo-sample` 基于 `610fdf9e`）：把 shield×ice×cartoon×3D 单个样片打磨到与参考图 5.png 并排不丢人，修复仍限技术族/构造器/preset 通用面（单样片=验证面收窄非目标收窄，ADR-010 合规）；逐轮截帧入库 `solo-review/`（必含俯视角）。单样片卡为用户验收主路径；全量返工卡 `bc79a332` 继续后台跑，其产出待单样片过关后再统一处置（技术族修复可互相吸收，合并冲突主 agent 裁）**：V1 雾幕修复/V2 裂纹发光/V3 亮度分级+质感/V4 重建 18 样片+新 contact-sheet 入库 `t2cv-review/`/V5 报告含逐轮看图迭代记录。任务书强制"改→截帧→子 agent 自己读图自评→再改"循环，修复限定技术族/构造器通用面（禁逐格特判）。完成后主 agent 亲眼看图验收，过关才送用户复判。
> **另**：画廊页序缺陷已修复推送 `8f46de41`（用户 Play 一片空的根因=默认页是空的 none 结构页；判定页已设为 pages[0]）。
>> **在途状态快照（2026-09-06 傍晚，T2c 全关闭，待用户九格判定）**：
> **T2c 已合并推送 `fba3f762`**：18 范式样片（3 原型×3 元素×cartoon×2 维度，`VfxSampleAssembler` 通用输入面）+ 画廊判定页 + contact-sheet（`docs/design/paradigm/t2c-review/`）+ **旧范式资产清零**（Templates/旧 Generated 254 目录/Recipes/Preview/BuildManifests 293/旧代码与测试；保留 VfxCompiler 回滚、W24 recorder、S5 gate、S6 worker；v1 管线空目录 E308 fail-closed）+ AI.Providers 快照 re-export 2.0.0（v1 形状投影，AI 回路改造缺口已登记）+ AllowList/156 谓词登记表（78/75/3）/C_over 校准。双组审计 PASS-with-remarks 零阻塞，3 条建议已微调（`dcfa968e`）。worktree i2s-t2c 已退役。
> **新基线：EditMode 572（572 过/0 失败/0 跳过）；.NET 1106 Release 0 失败**。跑全量前仍先建 JobExecutorLockHost；已知 flake 不变。
> **下一步 = 用户九格判定（ADR-010 §8）**：Unity 打开 `Assets/VFX/Gallery/VFXGallery_3D.unity` / `VFXGallery_2D.unity` 点 Play（行=shield/chain_link/dissolve_out，列=ice/lightning/poison；方向键翻页/空格重播/数字键单格/B 键 Bloom 开关）；不进 Unity 可先看 `docs/design/paradigm/t2c-review/contact-sheet_{3d,2d}_verdict.png`。**判定提醒（语义审计）**：2D 静帧各向异性弱（1.02）属已登记弱项，2D 维度请以 Play 运动中的节拍表现为准，勿以静帧单独否决。**通过 → T3 技术族逐族落地**（输入清单在 T2C_REPORT §9：GPU .vfx 引包属依赖裁定、109 谓词、材质 8 变体 P1P2、followTarget、2D 各向异性打磨、F 类 UI 变体；**另加语义审计建议级遗留**：R1 构造器内 5 处按元素 id 的 switch 表应迁入元素预设/目录数据——13 元素铺开的前置项；R4 RF-1 给 LiquidBlobRefract 补路线级专断言；R5 生成器 AllowList codeSha256 从文件级细化到逐生成器；43 条"已实现(样片面)"谓词在编译器 v2 产物面落地时升级为产物断言；PlayMode 截帧套件在 T3 首轮连跑一次确认 D 删除无隐性破坏）→ T4 三轴铺开 → AI 回路改造。不通过 → 按批评面定向返工（构造器与技术族是通用面，返工局部化）。
> **运维**：`STYLE_CATALOG_v1.md` 反复出现换行漂移（编辑器 autocrlf 类），发现即 `git checkout --` 还原，勿提交。
>> **在途状态快照（2026-09-06 凌晨，T2b 全关闭）**：
> **T2b 已合并 `41d38e2d`（待推送）**：规格线 7 文档（ACCEPTED）+ 代码线 8 笔至 `01cc5874`（20 shader/20 网格生成器/VfxLightBeat/控制器 v2/CPU 14 模板/Element+StylePreset/边界 v2+112 绑定键/门禁 158 测试/2D+3D 画廊进仓 Bloom 可开关）。双组审计机械 PASS 零越界 + 语义 PASS-with-remarks（3 条建议已微调复绿：M-13 补偿/绑定键单一实源/PX-6b）。**合并态基线：.NET 1106/0；EditMode 846（792 过/0 失败/54 跳过）——新基线**。用户拍板已固化：#8 `element.strength`/#11 Gallery 进仓（场景工具不受产物审计约束不进依赖白名单）/#16 PX-6 条件谓词。
> **已办**：master 已推送；i2s-t2b 已退役；主仓 19 条漂移已清（用户关 Unity 后）。**T2c 进行中**（一派 `2ccc1582` 完成 A/B/C 三单元后无声中断（12:18 停）：A=`a07ec32c` 构造器+3D 九格 B=`cdd13eb4` 2D 九格 C=`242223dc` 截帧对比+质量两轮收敛，门禁 153 绿；二派 `bbe07f41`（Fable 5）已交付 D/E/F（16:55 结束）：D=`674ea539` 旧范式全清（Templates 全树/旧 Generated 254 目录/Recipes/Preview 30 场景/BuildManifests 293/旧 Editor 13 目录+Runtime 30+文件/测试 EditMode 77+PlayMode 38 文件；保留 VfxCompiler 回滚/W24 recorder/S5 gate/S6 worker；AI.Providers 快照 re-export 2.0.0 六行 v1 形状投影+pin 同步，缺口登记留 AI 回路改造卡）E=`09d98c17` AllowList 落盘+WL 测试/156 谓词登记表(43 实现/109 T3/4 豁免)/C_over 校准维持系数/VFX_LiquidBlobRefract F=`f8b06986` T2C_REPORT（六准则自检+九格判定指引）。**交付态：EditMode 572/0（旧测删除 -441+E 新增 9）；.NET 1106/0**。**双组审计已派**（机械 `d0095a98` 复跑+删除面扫描；语义 `1009d9e4` 防偏离+删除纪律+AI 替代诚实性），PASS 后合并推送退役，然后**用户九格判定**）。原 T2c 要点——样片 {shield, chain_link, dissolve_out} × {ice, lightning, poison} × cartoon 2D/3D 各 9 格 + 旧资产全清同批闭合 + T2b 遗留输入（GPU .vfx 引包裁定/8 变体 P1P2/AssetAllowList 落盘+WL 双向测试/156 谓词编号登记表/followTarget/台账 #12~15 校准）。T2c 派卡前写覆盖面声明（ADR-010 §10-2）。
> **运维教训（登记）**：子 agent 在「嵌套 Task 派发」处会无声停滞——任务书必须写明禁嵌套、命令 ≤3 分钟；三派 `33632b0f` 按此约束一次性跑通全部单元。
>> **在途状态快照（2026-09-05 深夜续，网络断开后恢复）**：
> **T2b 双线**：①**规格线 DONE**——`d32c84a6` 交付 7 文档，用户合入 `1168e2c6`，主 agent 初审 ACCEPTED；用户拍板 **#8→`element.strength` / #11→Gallery 进仓 / #16→PX-6 条件谓词**（#12~15 记台账）。②**代码线中断待续**——`276e9e1e`（Fable 5）单元1 `a9eb0d4a` 后写 Shader 中途停；WIP `TechniqueFamilies/Shaders/` ~16 文件留在 `D:\wt\i2s-t2b`；**代码线三派 `33632b0f` 已交付全部单元**（2026-09-06 凌晨 02:54 结束；二派 `80d8c9bb` 停滞于嵌套 Task 派发判中断，三派任务书加"禁嵌套/命令≤3min"后一次跑通）：7 笔至 `f603851f`——单元2a shader 收编16文件+GlowStack+RefractDual/2b P0 变体/3=20 生成器+VfxLightBeat+控制器v2(测102)/4=CPU 14 模板+Element/StylePreset+样例(测38)/5=边界v2+PX-6 条件谓词+画廊两场景进仓(测18)/收尾报告。**实测 .NET 1106/0、EditMode 846(792过/0失败/54跳过=基线688+新增158)**。已知限制如实登记：GPU .vfx 14 个未产出(无 visualeffectgraph 包,CPU 14 承载参数面,T2c 引包裁定)/材质 8 变体 P1P2 未立/AssetAllowList 未落盘/156 谓词未逐条映射/followTarget 未实现。**双组只读审计已派**（机械 `1be8ee71` 复跑+越界扫描；语义 `2f3c9520` 红线+规格对照），PASS 后合并推送、退役 worktree、解锁 T2c）。主仓 19 条 project/ 漂移仍等关 Unity 后清。
>
> **历史快照（2026-09-05 深夜，会话切换交接）**：
> **T2a 已关闭**：`docs/design/paradigm/` 6 文件已合入推送（`2aa360ea`）——58 原型（A13/B10/C9/D8/E9/F9 + G 编排规则，穷举法=空间6×时间5×附着5=150格剔除）/ 13 元素+无元素 5 物理子画像 / 风格首批 2（卡通/像素）/ Recipe v2 schema 草案（机器自检过）/ 21 层角色词表（三处一致已核）。**用户已审毕**：58 分类与数量通过；全部未决问题已裁定并固化在 **`docs/rules/ADR-010_CONTENT_PARADIGM.md` §4bis 八条**（折射=可选层+检测 Opaque Texture 自动降级法线扰动｜UGUI Overlay 降级伪粒子｜编排内联（链接留字段不实现）｜像素 3D 体素感｜低档卡通材质暗边｜**辉光边界+光晕全参数化**（参数面在 `docs/design/references/REFERENCE_ANALYSIS.md` §3bis：glowSize/Falloff/Softness/Intensity/ColorInner+Outer/PulseMode/Shape/Layers 1~3，三入口可调，元素给默认值，耦合补偿 T2b 设计）｜参考图=质感标尺非复刻目标｜新增变体 `radial_spike_array`）。
> **参考图已入库**：`docs/design/references/1.png`~`10.png`（火焰投射物×4/冰刺爆发×3/雷电爆炸×3）+ `REFERENCE_ANALYSIS.md`（逐组技术读解+跨组质量准则 6 条+光晕参数面）。用途仅为样片截帧并排对比的质感标尺（截帧能力已有：`Runtime/Diagnostics/W24ContinuousCaptureRecorder`）。
> **T2b 已实际派出，且发现为双线**（2026-09-05 深夜续接会话）：①**规格线（旧会话遗留）**：上一会话在写完交接快照后实际派出过 docs-only 规格子 agent `d32c84a6`（快照漏登记），仍在运行——只在主仓 `docs/design/paradigm/` 新增 5 技术族 URP 实现规格文档（`TECH_FAMILY_SPEC_MATERIAL.md` 已落成 74KB，粒子族进行中；任务书禁 git 写操作，产出主 agent 验收后提交），**主仓 `?? docs/design/paradigm/TECH_FAMILY_SPEC_*` 等未跟踪文件是它的 WIP，勿删勿提交**；②**代码线（本会话派出）**：开发子 agent `276e9e1e`，模型 Fable 5——可用清单无 Opus 5 High 照实登记；worktree `D:\wt\i2s-t2b` 分支 `task/T2b-technique-families` 基于 `3156863b`，feed 已复制，派发前小任务试探通过。两线互补（规格文档 vs 资产/代码/画廊），**验收时必须做一致性对照**（变体清单/参数面/谓词），冲突以代码线实测为准、规格文档派微调对齐；任一中断且无产出按下述要点重派：技术族实现规格 + 编译器边界修订 + 2D/3D 画廊。任务书要点：①输入 = `T2A_REPORT.md` §5 全部（Shader Graph 子图库清单/VFX Graph 场模板/程序化网格生成器 18 个/局部光节拍器参数面/ElementPreset+StylePreset 资产格式/变体库清单）+ ADR-010 §4bis 八条 + `REFERENCE_ANALYSIS.md` 技术特征（各向异性拉伸/HDR 四级亮度分层/低亮雾幕/硬柔反差/radial_spike_array/递归分叉/薄环）+ 光晕层全参数面 §3bis；②画廊 = 2D/3D 两个独立场景、九宫格翻页、Play 即检、**Bloom 可开关**；③编译器边界：识别组件扩至 VisualEffect/MeshRenderer/SpriteRenderer/Light/Light2D/Rigidbody/Cloth/LineRenderer，shader/vfx 资产准入白名单=子图库+模板库，成本模型六档（原型目录 §2.4 基准预算）；④运行时控制器 v2（任意阶段集合/sustain 循环/特有事件分派/参数绑定表，`GeneratedVfxController` 仅作雏形参考不复用）；⑤门禁按技术族构造性谓词继承 ADR-009 方法论。**T2b 是代码卡，用 worktree**（建议 `D:\wt\i2s-t2b`，复制 `.codex_tmp/w24-phase1-approved-feed`）。
> **T2c 待 T2b**：样片 {shield, chain_link, dissolve_out} × {ice, lightning, poison} × cartoon，2D/3D 各 9 格共 18 预制体 + **旧资产全清同批闭合**（sprite 模板/recipe/Generated/预览场景/构建清单/仅服务旧资产的 Editor 与测试；先立新骨架再删，EditMode/.NET 任何时刻不得处于无替代的红；AI.Providers 快照等 re-export）。用户九格判定通过 → T3 技术族逐族落地 → T4 三轴铺开 → AI 回路改造。
> **治理提醒**：子 agent 派发曾因平台用量限制（Grok Bot limit）中断两次（T1b 期间），后已恢复；派发前可先小任务试探。用户三条元裁定不可violate：只依赖 Unity；绝对禁止序列帧；特效=自包含预制体资产外不碰。防偏离三机制（ADR-010 §10）：例子不进正文/覆盖面声明/宪法指针。
> **主仓工作区现有 19 条漂移**：用户 Unity 编辑器开着产生的 `project/` 重导入漂移（.mat/预览场景/构建清单）——**等用户关闭 Unity 后**按还原纪律 `git checkout -- project; git clean -fd project` 清理，别在编辑器开着时清（会被再次覆写）。
> **基线**：.NET 全量 1106 条 Release 0 失败；EditMode 全量 688（634过/54跳过）。跑全量前先建 `src\VFXComposer.Jobs.Tests\JobExecutorLockHost`。已知 flake 单跑必绿：Broker PostAdmissionChildExit/Mcp ValidatingAManifestOpensNoNetwork/AiLocalE2E 负载 1 条。用户对 T1 的复验结论：结构层达标、美术层不满足商业方向 → 触发范式重估。

> **历史快照（2026-09-05 白天，T1 拟真火球全关闭）**：
> **T1 已合并推送**：合并 `84e9a34d`（快进前合并提交含双组审计 PASS 结论），master 与 origin 同步、工作区干净、`D:\wt\` 已清空（i2s-t1 退役，分支删除）。**合并态基线：.NET 全量 1106 条 Release 0 失败**；EditMode 全量 688（634 过/0 失败/54 跳过，worktree 尖端实测）。ADR-009 已转 **ACCEPTED**。九宫格遗留漂移（46 条产物+NineGridReview+report.json）已按还原纪律清理。
> **交付摘要**：2D 火系 4 模板多层拟真重制（FireCore 三层焰/Embers 重力余烬/FireImpact 三层爆发/LaunchFlash 双层闪光，assetGuid 不变、templateVersion 2.0.0）；豁免表退役 2D 4 行（余 3D 5 行，到期卡 T1b-3D）；样本 `batches/recipes/realistic_fireball_2d.json` + `batches/realistic-fireball.manifest.json` 真机构建 succeeded（strict 审计零条目）；顺带修复 `VfxCompiler` 回滚非字节精确缺陷。参数集保留既有面（偏离原任务书的"仅 scale"，主 agent 裁定，审计判偏离方向正确）。
> **下一步 = 用户视觉复验**：主仓跑 `apps\VFXComposer.Cli\bin\Release\net8.0\vfxc.exe batch run batches\realistic-fireball.manifest.json`（先建 Release），Unity 2022.3.62f3c1 打开 `project/`，看 `Assets/VFX/Generated/realistic_fireball_2d/VFX_realistic_fireball_2d.prefab`（发射+命中爆炸）与重建后的 `fireball_2d`（全 6 模板）。构建产物验收后按还原纪律清理。**复验通过 → T2 设计流程 PRD**（vfx-designer skill / IR 重估）→ T3+/T1b-3D 模板扩充与 3D 重制（排期建议见 ADR-009 §4 勘注）。
> **审计遗留非阻塞项**（记台账不阻塞）：①`fireball_2d` 重建产物有重名子对象 LaunchSparks（R8007 警告，LegacyAudit 档）；②`estimatedPeakParticles` 估算口径 2D 模板间不完全统一（FireImpact 44 为样本口径）；③豁免表为模板级粒度（可选升级为谓词集粒度）；④simple 档 maxLocalMaterials 放宽为 6 属全局政策（层次化模板依据），非层次化模板同享上限。
> **子 agent 运维（2026-09-05）**：平台曾出现 Grok Bot 用量限制（7 天重置）导致两次 T1b 派发失败——本轮由主 agent 直接开发（用户指示）；晚间派发审计子 agent 时已恢复可用。派发前先小规模试探可用性。

> **历史快照（2026-09-05 白天，T1b 交付完成待验收）**：
> **治理模式**：主 agent 只派发/验收/合并/登记；本轮例外——T1b 两次重派子 agent 均触平台用量限制（Grok Bot usage limit，7 天重置），经用户"继续开发"指示由主 agent 直接完成开发（照实登记）。
> **§8 T1 状态**（worktree `D:\wt\i2s-t1`，分支 `task/T1-fireball-remake`，基于 `d54c95ed`）：
> - **T1a 已交付**（3 笔至 `b8689554`）：ADR-009 PROPOSED + `TemplateVisualQualityTests.cs` EditMode 强制 + 9 项豁免表。
> - **T1b 已交付**（7 笔至 `0c21a077`，明细见主计划 §8 T1 卡）：4 模板多层重制（首个中断子 agent 的 WIP 资产被接手收编）、豁免表退役 2D 4 行、快照 re-export（**参数集保留既有面未收缩为 scale**——收缩连锁面过大，主 agent 裁定偏离任务书并登记）、样本 `realistic_fireball_2d` 真机构建 succeeded（strict 零审计条目）、EditMode 连锁（金样/成本 83→129/simple 档预算放宽 maxDepth 3 与 maxLocalMaterials 6/S12 封存 pin 同步）、**顺带修复 `VfxCompiler` 回滚非字节精确缺陷**（文件级备份/还原替代 CopyAsset/SaveAsPrefabAsset）。
> - **验证终态**：EditMode 全量 688（634 过/0 失败/54 跳过）；.NET 全量 **1106 条 Release 0 失败**（基线保持）；worktree 工作区干净（除已提交内容）。
> - **接下来**：主 agent 初审 ✓（本轮开发者即主 agent，初审并入审计）→ **双组审计**（机械=EditMode/.NET/构建复跑+allow-list 越界清单（本轮越界：`VfxCompiler.cs` 生产修复、`VfxProjectRules.json` 预算、`ProductionRulesTests`/`S12A`/`S12B`/`CompilerIntegrationTests` pin、`docs/release/STATIC_PERFORMANCE_PREFLIGHT.md`、金样快照——均已在提交信息说明理由）；语义=ADR-009 谓词与资产 YAML 对照+拟真构成审阅）→ 微调 → ADR-009 转 ACCEPTED → 合并推送 → 退役 worktree → **用户视觉复验**（主仓 `vfxc batch run batches\realistic-fireball.manifest.json` 构建样本 + 打开 Unity 看 `realistic_fireball_2d`）。
> - **T1b-3D 排期建议**（ADR-009 §4 要求）：3D 侧 5 豁免模板与 2D 同病（FireCore 静态 MeshRenderer、四粒子模板 ColorModule 关/单层），重制工作量与 2D 相当（prefab YAML 手写多层），建议 T1 合并 + 用户视觉复验通过后作为独立 T1b-3D 卡派发，复用本轮 2D 模板的层次结构模式与谓词自查清单。
> **主仓待清理（不变）**：`project/` 下 46 条九宫格产物漂移 + `NineGridReview/` 场景 + report.json——T1 合并后清（注意别误删 T1 模板源改动）。
> **已知 flake**（单跑必绿）：Broker `PostAdmissionChildExit…`、Mcp `ValidatingAManifestOpensNoNetwork`、AiLocalE2E 负载 1 条；EditMode 的 `dependencyHash` 漂移按 O4 §3.7-1 还原。
> **T1 后路径（用户裁定）**：T1 复验通过 → T2 设计流程 PRD（vfx-designer skill / IR 重估）→ T3+ 模板库扩充按用户美术方向。

> **历史快照（2026-09-03 晚 21:00，会话切换交接）**：
> **治理模式**：主 agent 只派发/验收/合并/登记，不亲自开发；子 agent 用户偏好 Opus 5 High，当前环境可用清单仅 `claude-fable-5-high`（用户已确认可用 Fable 继续）；子 agent 会中断（resume 不可用），任务书必须自足、逐单元提交，中断即重派。
> **§8 T1 拟真火球在途**（worktree `D:\wt\i2s-t1`，分支 `task/T1-fireball-remake`，基于 `d54c95ed`）：
> - **T1a 已交付**（3 笔提交至 `b8689554`）：ADR-009 模板视觉质量标准（PROPOSED，按 kind 谓词闭集 EB/IM/SW/MT/SP，登记 rules README）+ EditMode 强制测试 `TemplateVisualQualityTests.cs`（构造性遍历 + `ExemptTemplates` 豁免表恰等断言）。**实测矩阵**：2D 达标仅 Shockwave/FireTrail；豁免 9 项 = 2D 4 项（FireCore/Embers/FireImpact/LaunchFlash，到期 T1b）+ 3D 5 项（到期 T1b-3D，另排期）。EditMode 全量 688：633 过/1 失败（HandleProbe 环境前置，建 .NET Release 即绿）/54 跳过。
> - **T1b 进行中**（子 agent 2bf6aeec 约 20:15 派发，任务书要点：重制 2D 4 模板达标并逐个删豁免表行、参数集只留 scale、assetGuid 不变 templateVersion bump、哈希 pin 重封（TemplateDependencyHashProvider 连锁）、.NET 快照 re-export + AI.Tests pin 更新、样本 `batches/recipes/realistic_fireball_2d.json`（FireCore travel + FireImpact impact 组合，strict ≤2 模块）+ manifest、EditMode 全量绿、真机构建 succeeded 后**产物还原**（恢复默认还原纪律）、.NET 全量基线 **1106**）。截至 21:00 尚无 T1b 提交（在勘察/写资产中）；**若接手时子 agent 已中断且无提交，原任务书重派**（任务书全文见本次会话或按上述要点重写）。
> - T1 交付后流程：主 agent 初审 → 双组审计（机械=EditMode/.NET/构建复跑+allow-list；语义=ADR-009 谓词与资产 YAML 对照+拟真构成审阅）→ 微调 → ADR-009 转 ACCEPTED → 合并推送 → 退役 worktree → **用户视觉复验**（主仓构建样本 + 打开 Unity 看 `realistic_fireball_2d`）。
> **主仓待清理（用户九宫格验收资产，验收已出结论可清理）**：`project/` 下 46 条九宫格产物漂移 + `project/Assets/VFX/Preview/NineGridReview/`（验收场景）+ `batches/nine-grid.manifest.json.report.json`——T1 合并后按还原纪律清（`git checkout -- project; git clean -fd project`，注意别误删 T1 合并进来的模板源改动）。
> **用户最新裁定（2026-09-03）**：九宫格视觉不合格（静态图位移）→ 立 §8 track；下一交付 = 单个拟真火球（发射+命中爆炸），绝不允许静态图；不接外部特效工具；T1 复验通过后 → T2 设计流程 PRD（vfx-designer skill / IR 重估）→ T3+ 模板库扩充按用户美术方向。
> **已知 flake**（单跑必绿）：Broker `PostAdmissionChildExit…`（进程时序）、Mcp `ValidatingAManifestOpensNoNetwork`、AiLocalE2E 负载 1 条；EditMode 的 `dependencyHash` 漂移与测试生成物按 O4 §3.7-1 还原。


> **终态（2026-09-03 清晨，§7 生成体验大改版全部关闭）**：
> master 与 origin/master 同步、工作区干净、`D:\wt\` 已清空。**基线：全量 1106 条 Release 0 失败**（跑全量前先 `dotnet build src\VFXComposer.Jobs.Tests\JobExecutorLockHost\VFXComposer.Jobs.Tests.JobExecutorLockHost.csproj -c Release`）。§7 十卡 + 双里程碑审计 + F8c 全部合入推送；收尾完成（指针型 skill `docs/skills/vfx-artist/SKILL.md` 已建）。三个已知负载 flake 见运维段（单跑必绿）。
> **九宫格已生成（2026-09-03 清晨，待用户视觉验收）**：9 recipe（6 骨架导出 + 3 参数变体压界）经 `vfxc batch run batches\nine-grid.manifest.json` 真机 Unity batchmode 串行构建 **9/9 succeeded**（单条 ~10 s，热 Library；同时构成 F8c 后首次真机 E2E 实战覆盖）。recipe 与清单已提交 `0d8c44ab` 并推送；**`project/` 下 46 条产物漂移刻意留在工作区未提交**（授权例外，供用户打开 Unity 验收），验收后按还原纪律 `git checkout -- project; git clean -fd project` 清理；`batches/nine-grid.manifest.json.report.json` 为运行产物未入库。验收方式：Unity 2022.3.62f3c1 打开 `project/`，`Assets/VFX/Generated/` 下 9 个 `VFX_*.prefab` 拖场景或 prefab 模式播放；重点对比三组骨架 vs 变体。
> **待办（用户裁定）**：①用户对九宫格做视觉验收；②验收后再议**模板库扩充 track**（当前 6 模板/11 参数/2D 火系弹道是覆盖面瓶颈，扩充需用户美术方向输入）。
> 若要继续开发：从主计划 §7"暂缓/债务"与本文件历史快照起读。子 agent 模型：用户偏好 Opus 5 High，可用清单没有时用 Fable 5 High 照实登记。
>
> **历史快照（2026-09-03 清晨 4 点，F8c 关闭）**：
> **F8c 已关闭合入**：合并 `09a22c6a`，合并态 Release 0/0、全量 **1106/1106**（新增 BuildHost.Tests 22、Desktop.Tests 187、Cli.Tests 142）。**当前基线：1106 条 Release 0 失败。** Desktop 构建闭环打通：确认 → 点"构建" → BuildHost 宿主自验入队执行 → MarkBuilt/MarkBuildFailed 回写 → 刷新可见。worktree `D:\wt\i2s-f8c` 已退役。
> **§7 生成体验大改版：十卡全部关闭**（F8-0/R5/R6/F8a1/F8a2/F8b1/F8b2/F8b3/F8b3b/F8b4/F8c + 双里程碑审计）。仅剩**收尾**（指针型 vfx-artist skill、DEV_MEMORY 终态）。
> **下一步（用户裁定路径）**：①收尾 → ②**九宫格**：批量生成 9 个特效供用户人工验收（首选应用内构建逐个跑，或 `vfxc batch run` 批量——九宫格同时是 F8c 真机 Unity E2E 的实战覆盖；生成可用 Desktop 简单模式示例卡 + AI 生成混合取材，Unity Editor 路径 `E:\workwork\steamgamework\unit\2022.3.62f3c1\Editor` 见 F6 证据）→ ③用户验收后再议模板库扩充 track。
>
> **历史快照（2026-09-03 凌晨 2 点）**：
> **专业模式里程碑审计已关闭**：双组均 PASS-with-remarks 零阻塞；2 条建议落实合并 `68d0d237`，合并态 Release 0/0、全量 **1072/1072**（AI.Tests 294、Desktop.Tests 177）。**当前基线：1072 条 Release 0 失败**（此前"1075"为簿记错误，审计勘误为 1068，微调 +4 后 1072）。worktree `D:\wt\i2s-f8mp` 已退役。
> **§7 仅剩两项：F8c（Desktop 构建闭环，按 ADR-008）→ 收尾（指针型 vfx-artist skill、DEV_MEMORY 终态）**。F8c 归属项（里程碑审计台账）：①`apps/VFXComposer.BuildHost` 独立宿主子进程 + draft-backed 断链接通；②真实 store 走编排器测试；③`BuildCommandLine` 与 CLI 命令面对照断言；④诚实提示改指应用内构建。F8c 后执行用户裁定的**九宫格**：批量生成 9 个特效供人工验收（可走应用内构建或 `vfxc batch run`），再议模板库扩充 track。
>
> **历史快照（2026-09-03 凌晨）**：
> **F8b4 已关闭合入**：合并 `06f46cd4`，合并态 Release 0/0、全量 **1075/1075**（AI.Tests 294、Desktop.Tests 173）。**当前基线：1075 条 Release 0 失败。** §7 十卡仅剩 F8c（构建闭环）与收尾。worktree `D:\wt\i2s-f8b4` 已退役。
> **新登记 flake**：并行全量下 `Broker.Tests` 的 `UserModeBrokerWorkerSessionTests.PostAdmissionChildExitAutomaticallyRevokesAndCleansSession` 偶发 1~2 条失败（进程时序类，单跑必绿，master 既有非 F8b4 引入）；与 Mcp `ValidatingAManifestOpensNoNetwork`、AiLocalE2E 负载 flake 同列。遇到即单跑确认。
> **用户裁定的收尾路径（2026-09-02 晚）**：①关闭本轮（F8b4 ✓ → 专业模式里程碑审计 → F8c → 收尾）→ ②**批量生成 9 个特效（九宫格）供用户人工验收质量** → ③验收后再议"模板库扩充 track"（当前仅 6 模板/11 参数/2D 火系弹道，覆盖面窄是已登记债务，扩充需用户美术方向输入）。
> **下一步：专业模式里程碑审计**（F8b1+F8b2+F8b3+F8b3b+F8b4 合一次独立审计，拆机械/语义两组；机械组顺带复核三个已登记 flake）。之后 F8c 按 ADR-008（`apps/VFXComposer.BuildHost` 独立宿主子进程、draft-backed 断链接通、Desktop 应用内构建），F8c 后九宫格批量生成可走应用内构建或既有 `vfxc batch run`。
>
> **历史快照（2026-09-02 深夜）**：
> **F8b3b 已关闭合入**：合并 `d974118c`，合并态 Release 0/0、全量 **993/993**（Desktop.Tests 137）。**当前基线：993 条 Release 0 失败。** worktree `D:\wt\i2s-f8b3b` 已退役。专业模式 UI 现有：参数面板（F8b3）+ 版本链视图与回退（F8b3b）；简单模式全量在位。
> **下一步：派发 F8b4 精修回路**（依赖 F8b1 ✓、F8b2 ✓、F8b3 ✓；卡见主计划 §7）。F8b4 范围：每轮 1+N 精修（三件套上下文 + 艺术家知识片段 `refine-artist-knowledge`——源文档 `docs/ai-workflow/refine-artist-knowledge.md` + 入库 fragment JSON，REQ-004 §10 章程）、覆盖守卫（§9.3，别名词表点名判定、guardRestorations 落盘与呈现）、模式切换 UI + ui-preferences `/2` 升版（§5.3，REQ-004-08~11）、任务时间线条目（REQ-004-20 与 -33 时间线半边）；顺带 F8b3b 余项 N7（AI 生成/示例卡路径校验框统一走 L1.5）。F8b4 是唯一动生成链路的卡，交付后做专业模式里程碑审计（F8b1+F8b2+F8b3+F8b3b+F8b4 合一次）。
> **模型槽位勘误**：子 agent 模型槽位名已由 `claude-fable-5-1-thinking-high` 变为 **`claude-fable-5-high`**（本日晚间起）；派发时用新槽位，旧名会被拒绝。
> **用户模型偏好（2026-09-03 凌晨）**：子 agent 优先使用 **Opus 5 High**；当前环境可用清单仅有 `claude-fable-5-high`（无 Opus 槽位）。纪律：每次派发前检查可用模型清单，Opus 5 High 可用即切换；不可用时用 Fable 5 High 并在状态板照实登记所用模型。
>
> **历史快照（2026-09-02 晚）**：
> **F8b3 已关闭合入**：合并 `f5e776ef`，合并态 Release 0/0、全量 **979/979**（AI.Tests 255、Desktop.Tests 123）。**当前基线：979 条 Release 0 失败。** 简单模式+参数面板闭环（AI 出一版→手调→确认）已有测试。REQ-004 §11.6 已登记 VFXE 码与 F8b3 裁决。worktree `D:\wt\i2s-f8b3` 已退役。
> **下一步：派发 F8b3b 版本链视图与回退**（依赖 F8b3 ✓；卡见主计划 §7）。F8b3b 顺带：B#6 手改被拒时 `RecipeValidationSummary` 改中性键；`RecipeParameterEditResult.Issues` XML doc 补"L1 非 Error 发现"。之后 F8b4（精修回路 + 覆盖守卫 + 模式切换 + ui-preferences `/2` + 时间线）→ 专业模式里程碑审计（F8b1~F8b4 + F8b3b）→ F8c → 收尾。
> 运维追加：全量并行跑时若 AI.Tests 耗时远超 40 s，AiLocalE2E 可能出现 1 条负载 flake（本日合并态首跑出现、复跑绿、未定位用例）；遇到即单跑该工程确认再复跑全量。
>
> **历史快照（2026-09-02 傍晚）**：
> **F8b2 已关闭合入**：合并 `36c2b4f1`，合并态 Release 0/0、全量 **921/921**（AI.Tests 210、Desktop.Tests 110）。**当前基线：921 条 Release 0 失败。** REQ-004 已同步 F8b2 裁决（§7.3 Superseded 澄清、§7.4 第 5/6 条、§7.5 级 2 收紧、RG-6/O-5 关闭）。worktree `D:\wt\i2s-f8b2` 已退役。
> **下一步：派发 F8b3 参数面板**（依赖 F8a1 ✓、F8b2 ✓）。F8b3 须顺带：Desktop `CreateViewModel` 从 `IRecipeDraftStore.Save` 切到 `IRecipeDraftLineageStore.SaveVersion/AppendVersion` 并呈现类型化 trim/淘汰/supersede 结果（REQ-004 §7.5 第 6 条）；`PresentValidationFailure` 不再吞 `RecipeDraftStoreException`；简单模式审计建议②（存储失败测试改断言状态键+参数）。之后 F8b4 → 专业模式里程碑审计 → F8c → 收尾。
> **本会话运维经验（重要）**：①子 agent 会话可能在长命令/长会话中无声终止（转录停在 tool_use），**`resume` 在 Fable 端点不可用**（`Sand traffic is not supported`）——一律重派全新子 agent 并附完整任务书；因此任务书必须自足，开发子 agent 必须逐单元提交。②平台用量策略偶发误拦截只读审计（读普通 C# 文件时），应对：把审计拆成机械/语义两组小会话并行，单条 shell 命令 ≤3 分钟、长输出落 `%TEMP%` 日志。③主 agent 把 master 合入任务分支后**必须复跑构建**——git 无冲突不等于语义无冲突（F8b2 测试助手引用了 F8b1 已删常量）。④跑 `--no-build` 测试前确认 dll 时间戳晚于 HEAD，否则会被陈旧产物误导。
>
> **历史快照（2026-09-02 下午，崩溃恢复会话续）**：
> **治理定版（用户，2026-09-02）**：主 agent 只派发/调度/验收合并/维护状态板，**不亲自开发**；开发、测试、审计全部由子 agent 承担，子 agent 模型一律 **Fable 5 High**（`claude-fable-5-1-thinking-high`）。
> **F8b1 已关闭合入**：独立审计 PASS-with-remarks 零阻塞 → 微调子 agent 落实 3 条建议（`fdd550cc`）→ 合并 `d7f17d22`，合并态 Release 0/0、全量 **876/876**（AI.Tests 165）。REQ-004 三处旧名已勘误。worktree `D:\wt\i2s-f8b1` 待退役（本次会话末退役）。**当前基线：876 条 Release 0 失败。**
> **F8b2 开发中**：开发子 agent 在 `D:\wt\i2s-f8b2`（基于 `8428199d`，即 F8b1 合入之前的 master）。合并时注意：F8b1 已把 `src/VFXComposer.AI.Tests/Recipes/RecipeDraftStoreTests.cs` 等 5 个测试文件里的 `RecipePromptTemplate.Version` 机械改为 `RecipePromptAssembler.Version`；F8b2 被要求不改这些引用，但若其大幅改写 `RecipeDraftStoreTests.cs` 仍可能冲突，冲突解法一律"保留 F8b2 内容 + 把 `RecipePromptTemplate` 替换为 `RecipePromptAssembler`"。F8b2 派发时的九条定版见主计划 §7 F8b2 卡。交付后：主 agent 初审 → 合并 → 派 F8b3。
> 剩余序列：F8b2 → F8b3（参数面板）→ F8b4（精修回路）→ 专业模式里程碑审计 → F8c（按 ADR-008）→ 收尾。
>
> **历史快照（2026-09-02 上午，崩溃恢复会话）**：Cursor 在 F8b1/F8b2 并行开发期间崩溃并重装，对话记录全丢；本快照由重读仓库与 worktree 还原。
> **master `8428199d`（01:21）= origin/master，工作树干净**；最后一笔为简单模式里程碑审计登记（PASS-with-remarks，858/858）。§7 已闭：F8-0、R5、R6、F8a1、F8a2、简单模式审计。
> **F8b1（PromptAssembler 重构）——开发完成、未初审、未合并**：worktree `D:\wt\i2s-f8b1`，分支 `task/F8b1-prompt-assembler`，基于 `8428199d`，2 笔提交（`bf7b388a` 重构 02:07、`0ff5d401` 测试 02:10），工作树干净。改动 12 文件 +715/−218：新增 `RecipePromptAssembler`/`RecipePromptFragment`/`RecipePromptSection`，删除 `RecipePromptTemplate`；`AiContractVersions.RecipeSystemPrompt`→`RecipePromptAssembler = "vfxcomposer.ai.recipe-prompt-assembler/1"`，复合版本串 = 组装器修订 + 8 片段 `id/version`（写入 `PromptTemplateVersion`，store 未升版）；按片段边界拆分 16 KiB/条、`MaximumMessages`/256 KiB 请求界 fail-closed 为 `PayloadTooLarge`；`RecipeGenerationService` 与 5 个既有测试文件仅机械改引用；新增 `RecipePromptAssemblerTests` 16 条（哈希 pin 重构前消息序列、拆分正负向、版本串守卫）。**本会话复验：Release 构建 0/0，AI.Tests 163/163（147+16），全量 874/874（858+16）**。下一步：主 agent 初审（allow-list 应仅 `src/VFXComposer.AI.Contracts/**`、`src/VFXComposer.AI.Providers/Recipes/**`、`src/VFXComposer.AI.Tests/**`）→ 合并推送 → 状态板登记 → 退役 worktree。
> **F8b2（草稿 store 版本链）——仅建好 worktree，零提交、零 WIP**：`D:\wt\i2s-f8b2`，分支 `task/F8b2-draft-store-lineage`，01:22 与 F8b1 同时建立，feed 已复制，HEAD 仍在 `8428199d`。需重派或主 agent 自做（任务卡见主计划 §7；注意 RG-6 跨入口冲突行为定义必须可测试；lineage/origin 四值/parentDraftId/两级 cap/`UnsupportedVersion`/`Superseded`，store 升版仿 F3c 旧版 fail-closed）。
> 剩余序列不变：F8b1 合入 → F8b2 → F8b3（参数面板）→ F8b4（精修回路）→ 专业模式里程碑审计 → F8c（按 ADR-008）→ 收尾。

> **历史快照（2026-09-01 续接会话，§7 生成体验大改版进行中）**：
> **R6 与 F8a2 均已关闭合入推送**。R6：ADR-008（`60c39c02`）。F8a2：分支 `task/F8a2-simple-mode` 3 笔提交合并进 master，合并态复验 Release 0/0、全量 **858/858**（AI.Tests 147、Desktop.Tests 110）；交付细节见主计划 §7 F8a2 卡。worktree `D:\wt\i2s-f8a2` 已退役。
> **测试基线勘误（重要）**：此前登记的"Jobs.Tests 并行偶发 1 条 flake（`JobExecutorLockCrossProcessTests`，单跑必绿）"定性有误——真实原因是锁宿主工程 `src/VFXComposer.Jobs.Tests/JobExecutorLockHost/`（`ReferenceOutputAssembly=false` 引用）**不随 `dotnet build VFXComposer.sln -c Release` 构建**，宿主 dll 缺失即该测试必失败、存在即必绿。跑全量前先 `dotnet build src\VFXComposer.Jobs.Tests\JobExecutorLockHost\VFXComposer.Jobs.Tests.JobExecutorLockHost.csproj -c Release`。当前基线：全量 **858 条 Release 0 失败**。
> **下一步是简单模式里程碑审计（F8-0+F8a1+F8a2 合一次）**：若子 agent 派发可用则派只读独立审计（Opus 5 High）；不可用则主 agent 自行复核（allow-list、构建/测试复跑、任务卡验收标准逐条对照）后在状态板登记。之后按序 F8b1（PromptAssembler 重构）/F8b2（store 版本链，RG-6 冲突行为定义必须可测试）并行候选 → F8b3 → F8b4 → 专业模式审计 → F8c（按 ADR-008）→ 收尾（指针型 vfx-artist skill、DEV_MEMORY 终态）。
> F8a2 已知限制（报告归档）：①origin=preset 语义未落 store 字段（F8b2 升版时补，当前以 `promptTemplateVersion="preset/1"` 与 `correlationId="preset-<presetId>"` 可识别）；②构建诚实提示指向 manifest 批量路径，该路径不回写草稿状态（ADR-008 §1 事实 6 已记录，F8c 闭环后改指应用内构建）；③简单/专业模式切换 UI 与 ui-preferences `/2` 升版不在本卡（属 F8b4 卡）。

> **历史快照（2026-09-01，用户暂停外出）**：
> **R6 已关闭并推送**：`docs/rules/ADR-008_DESKTOP_BUILD_CLOSED_LOOP.md`（PROPOSED）由主 agent 直写，提交 `60c39c02` 含主计划状态板更新与 rules README 登记。定版要点：路线 B 独立构建宿主子进程（`apps/VFXComposer.BuildHost`，F8c 实现）、F3b 零 executor 裁决不重开、IL 扫描不豁免 Batch.Core（Desktop 侧仅新增单豁免类型 `BuildHostLauncher`）、锁探测留在宿主。**新确认断层**：draft-backed `BatchRecipeBuildPayload` 生产代码零调用点（唯一生产调用方 `BatchSubmissionService` 恒传 `draftId: null`），现状 manifest 构建路径不回写草稿状态——`ConfirmedAwaitingBuild` 是死状态，详见 ADR §1 事实 6 / §2.5。
> **F8a2 勘察完毕、未写代码**：worktree `D:\wt\i2s-f8a2`（分支 `task/F8a2-simple-mode`，基于 `226a2be5`）干净零提交。已勘察事实：①`CreateViewModel` 键+参数状态模式（`SetRecipeStatus(key, args)`），`ConfirmRecipeDraft` 走 `RecipeDrafts.Confirm(draftId, sha)`；②预置骨架落草稿走 `new RecipeDraftRecord(draftId, PendingConfirmation, ..., RecipeCanonicalJson.ComputeSha256(json), ...)` 公共构造（`draftId` 须过 `AiContractGuard.Identifier`：小写字母开头、[a-z0-9_-]、≤64；非 Failed 记录哈希必填），origin=preset 字段待 F8b2 store 升版，先落普通草稿并在报告注明；③快照 API 齐备：`RecipeTemplateCatalogSnapshot.Default` 的 `TemplateCatalogVersion`/`ContractRevision`/`BuildableArchetypes`/`BuildableDimensions`/`Templates`（能力提示行全部动态派生自此，REQ-004-04 禁硬编码）；④建议句/预警文案键：`RecipeSuggestionKeys` 闭集 17 键（值=键名，如 `RecipeSuggestionChooseCatalogTemplate`），Desktop catalog 须补双语文案；⑤catalog 纪律（会被既有测试强制）：`UiStringKeys` 常量值=自身名、双语键集全等、占位符集全等、中文必含汉字（`UiStringCatalogParityTests`）、**每个键必须被视图/VM 引用否则 fail**（`UiStringKeyWiringTests` 孤儿键测试）、XAML 禁硬编码文案（allowed literals 仅 ChatLlm/ImageGeneration）；⑥骨架合规参照 prompt 侧 `RecipePromptTemplate.ReferenceRecipeJson`（spark_projectile_2d 形状：三 stage 根齐全按序、≤2 模块、无 attachTo）,strict 预算常量 `RecipeCatalogPrevalidator.MaximumModules=2`；⑦骨架构建期测试要求过 L1+L1.5+F8-0 红线——`RecipeL1Validator` 是 AI.Providers internal（InternalsVisibleTo 仅 AI.Tests），骨架合规测试放 AI.Tests 或经公共 `RecipeCatalogPrevalidator.Prevalidate`/`RecipeGenerationService` 路径,Desktop.Tests 无 internals 可见性；⑧`AiDesktopRuntime.Unavailable` 的 `Save` 抛 `StorageFailed`——点卡在不可用运行时下走既有 `CreateRecipeStatusDraftStorageFailedWithCode` 分支即可；⑨`CreateView.axaml` 走 `Localization[Key]` 索引器绑定,`LocalizedViewBindingTests.IndexerBoundViews` 含 CreateView。
> 实现顺序建议：预置骨架资产（嵌入资源或常量，含每卡语言中立描述键）→ 卡片 VM+点卡落草稿 → 能力提示行 → 建议句可点击项 → 诚实提示两条（可复制命令+关编辑器）→ catalog 双语键 → Desktop.Tests+AI.Tests 骨架合规测试。诚实提示的可复制命令按现状指 manifest 工作流（`vfxc batch run`），其"不回写草稿状态"限制已在 ADR-008 记录,F8c 关闭后改指应用内构建。
> 测试基线：全量 **838 条 Release 0 失败**（Debug 下 Broker/LocalE2E 38 失败属既有设计）；Jobs.Tests 并行偶发 1 条 flake（`JobExecutorLockCrossProcessTests`，单跑必绿，已登记）。
> 剩余序列：F8a2 → 简单模式里程碑审计（F8-0+F8a1+F8a2）→ F8b1/F8b2（注意 RG-6）→ F8b3 → F8b4 → 专业模式里程碑审计 → F8c（按 ADR-008）→ 收尾。
> 本会话子 agent 派发工具不可用，主 agent 直接开发（worktree/提交/测试纪律照旧）。

> **历史快照（2026-08-31 深夜）**：
> 已关闭并推送：**F8-0**（prompt 合规样例+红线，合并 `2b60d885`，814/814）、**R5**（REQ-004 ACCEPTED + REQ-001 v0.5，`d7fb9bd3`；O-3 中文别名批准、O-4 origin 四值批准）、**F8a1**（L1.5 预校验层 VFXP 码表/建议键映射/上下界查询，合并 `226a2be5`，全量 **838/838**，AI.Tests 138）。
> **R6（ADR-008 Desktop 构建闭环设计）在途中断**：子 agent 转录停在 23:26 勘察阶段，ADR-008 未落盘，主仓干净——需**重派或主 agent 自写**（任务书要点见主计划 §7 R6 卡：三路线 A 进程内宿主/B 独立宿主子进程/C 维持现状,五个必裁问题含 IL 扫描策略）。
> **F8a2（Desktop 简单模式）worktree 已建好未开工**：`D:\wt\i2s-f8a2`,分支 `task/F8a2-simple-mode`,基于 `226a2be5`,feed 已复制。任务卡见主计划 §7（示例卡 4~6 张绑预置骨架、能力提示行、建议句渲染=RecipeSuggestionKeys→双语 catalog、确认后构建的诚实提示）。已勘察事实：`CreateViewModel` 已是键+参数模式,`RecipeDraftRecord.Create` 需要 `RecipeGenerationResult`——预置骨架直接落草稿可走 `new RecipeDraftRecord(...)` 构造(PendingConfirmation + `RecipeCanonicalJson.ComputeSha256` 算哈希,origin=preset 语义待 F8b2 store 升版,当前 store 无 origin 字段——F8a2 可先落普通草稿,报告里注明)。
> **本会话工具异常**：子 agent 派发工具(Task)中途不可用——若恢复则照旧派发;若仍不可用,由主 agent 直接开发(仍遵守 worktree/提交/测试纪律)。
> 剩余序列：F8a2 → 简单模式里程碑审计(F8-0+F8a1+F8a2) → F8b1(组装器重构)/F8b2(store 版本链,注意 RG-6 跨进程锁冲突行为定义) → F8b3(参数面板) → F8b4(精修回路) → 专业模式里程碑审计 → R6→F8c(构建闭环) → 收尾(指针型 vfx-artist skill、DEV_MEMORY 终态)。
> 测试基线:全量 **838 条 Release 0 失败**;Jobs.Tests 并行全量偶发 1 条 flake(`JobExecutorLockCrossProcessTests`,单跑必绿,既有缺陷已登记)。

> **更新（2026-08-31 晚）：追加需求「Desktop 中英双语系统」已完成关闭。** F7a（基建：184 键 catalog 的前 114 键、LocalizationService、`%LocalAppData%/VFXComposer/ui-preferences.json` 持久化、Settings 语言节）+ F7b（剩余六页全量迁移，catalog 达 184 键 × 双语，六页切换即刷）均合入 master 并推送；独立审计 PASS-with-remarks 零阻塞，7 条译文建议中 6 条已由主 agent 落实（Desktop.Tests 99/99 复验）。全量基线现为 **807 条 Release 0 失败**（台账勘误：F7a 前基线确为 747）。已知限制：Settings 页 `ProfileStatus`/`SecretPresence`/`Chat、ImageBindingStatus` Unavailable 回退值为渲染快照，切语言后下次状态更新才刷新。设计与验收记录见主计划 §6。
>
> **终态（2026-08-31）：优化计划全部关闭，无在途任务、无待办。** master `613dab47` 与 `origin/master` 同步、工作区干净；主计划 18 项 + 延后清算四项 D1–D4 全部合并推送（D1–D4 合并提交 `613dab47`，独立审计 PASS）。`D:\wt\` 已清空（`i2s-f6` 于本日退役），已合并任务分支 `task/F6-e2e-acceptance`/`task/O2-acceptance-script`/`task/O3-baseline` 删除；`codex/m1-protocol-unity`、`codex/m2-production-read` 各 1 笔未合并提交按既定裁决**归档保留**。下方历史条目中的"待办/待批准合并"均已完成，仅作过程记录。若要继续开发，从主计划"后续债务"与 `PROJECT_UNDERSTANDING.md` 起读即可。
>
> 暂停时间：2026-08-29 18:20 前后。恢复开发时按 §3 步骤执行即可无缝续接。
> **更新（2026-08-30，续接会话）**：F6 已合并 master `f38a9563` 并推送 GitHub，优化主计划 18 项全闭环。随后用户「都做了」裁定，**延后清算四项在分支 `task/deferred-cleanup` 全部交付并逐项验证**：D1 RestoreProvenance 原子回滚 `5565149d`（EditMode 28/28）｜D2 Jobs 页批次折叠 `23de31dd`（Desktop 39/39）｜D3 执行器锁跨进程真杀 `365857b5`（Jobs 57/57）｜D4 dependencyHash 移出入库清单 `9c5e5ace`（EditMode 全量 686/686，229 清单迁移）；台账 `docs/stage-notes/F6_DISCRETIONARY_DISPOSITION.md`。分支尖端复验：**EditMode 686/0/54、.NET Release 全 11 工程 0 失败（合计 747）**。**待办：用户批准后合并 `task/deferred-cleanup`→master 并推送**（分支未推、未合、未审计后改动）。
> **更新（2026-08-30，崩溃恢复会话）**：Cursor 曾在 F6 开发中途崩溃。核查结论：git 完好、master 干净且与 origin 同步。环境验证通过——Release 0/0、.NET 全量 **733/733**（与基线逐位吻合，SDK 8.0.420）。分支盘点：所有 `codex/u*`/`codex/a*`/`usermode-integration` 相对 master 0 未合并（早经 P0-1 并入）；`codex/m1`/`codex/m2` 各 1 未合并（归档保留）。**关键恢复**：F2 已合入解锁 F6，且 F6 子 agent 崩溃前的未提交 WIP 从 worktree `D:\wt\i2s-f6` 找回，补配套断言后转绿并提交至分支 `task/F6-e2e-acceptance`：**F6 已收尾（审计 PASS，待用户批准合并）**：分支 `task/F6-e2e-acceptance` 7 笔提交（`a23c6b6c`→`1579fe43`）。必做①-⑥ 全落地；流程一真机 Unity E2E 通过（Editor `E:\workwork\steamgamework\unit\2022.3.62f3c1\Editor`，对主仓 `project/` 构建 spark_projectile_2d，三件套零越界，还原纪律清理）；流程二 E2E（真实 CliRunner + MCP 冒烟 + `eng/run-f6-e2e-acceptance.ps1`）；裁量项全处置（仅 F3-3 跨进程锁真杀测试记因不做）。独立审计 PASS 零阻塞：Release 0/0、全量 **745/745**、allow-list 全合规、`project/**` 禁区零命中。证据 `docs/stage-notes/F6_E2E_EVIDENCE.md`、`F6_DISCRETIONARY_DISPOSITION.md`。**待办仅一步**：用户说「推送」后，主 agent 合并 `task/F6-e2e-acceptance`→master 并推 GitHub，即收尾整个优化计划。用户定：暂不推送、最终视觉由用户在 `spike/image_to_smart`（不含构建包，纯视觉工程）统一签署。F6 分支未推、未合、未审计后改动。
> **更新（2026-08-29 20:00）**：O3、F1、F3、F3b 均已合入 master（最新 `e36d5a8d`，全量 538/538）。REQ-003-12 裁决为条件豁免（F2 维持 batchmode 即有效）。当前在途：O4（Unity 测试 triage）、F4（CLI 批量入口）。下一步：O4 归零后拍板 F2 生产闸（§2 决策 2）并派发 F2；F4 交付后审计合并，再定版 F5 MCP 底座（§2 决策 3，倾向手写 stdio JSON-RPC）。另见主计划"运维事件"：worktree 退役操作仅由主 agent 在确认无在途任务时执行。
> 文件夹导航：`OPTIMIZATION_MASTER_PLAN.md`（总计划+任务卡+状态板）｜`CODING_STANDARDS.md`（验收标准）｜`PROJECT_UNDERSTANDING.md`（项目理解）｜`SESSION_LOG_2026-08-29.md`（本次对话记录）｜`WORKTREE_RETIREMENT.md`（worktree 退役清单）｜`BASELINE_REPORT.md`（O3 交付后出现）。

## 1. 暂停时刻的精确状态

**master = `fa069166`，已推送 GitHub（snowpeak008/image_to_effect），工作区除下述待提交项外干净。**

已关闭：P0-1、P0-2（含 2b）、O1、O2、R1（v0.3 微调在途）、R2、R3、R4（v1.1 微调在途）。

### 在途任务（暂停时仍在后台运行的子 agent）

| 任务 | 内容 | 完成后处置 |
|---|---|---|
| ~~ADR-007 v1.1 微调~~ | 已完成并转 ACCEPTED，已合入 | 完成 |
| ~~REQ-001 v0.3~~ | 已完成，已合入 | 完成 |
| O3 基线 — **已交付待验收**（分支 `task/O3-baseline`，提交 `a6ee7253` 锁修复 + `f73ccea0` 基线报告，未合并） | 锁文件修复（3 文件、无版本变化）、锁定 restore 18/18 通过、构建 0/0、.NET 测试 450/450（独立复核与 P0-1 一致）、Unity EditMode 596 通过/8 失败/53 跳过 | 用户回来后：验收合并 → 停用轻闸 `-SkipLockedRestore`。**新发现：Unity 包 8 个确定性既有测试失败**（契约 pin 漂移 ×2、错误码清单不同步、preview 场景缺 driver ×2、W24FS107≠109、句柄暴露、状态注册断言；两种图形模式一致，与 O3 改动无关）——**F2 以 Unity 编译链路为验收面前必须先 triage 归零或明确豁免**，建议作为新任务 O4 派发 |
| F1 开发 — **已中断暂停**（分支 `task/F1-recipe-generation`，WIP 提交 `558cfcb1`，11 文件 +2589 行，未合并） | 已完成并提交：契约层 DTO（含草稿状态机与 `IRecipeGenerationChannel`）、`IAiDesktopRuntime` 扩展、模板目录快照（嵌入资源）、规范化哈希、输出解析器、L1 校验器、prompt 模板。半成品：`RecipeGenerationService`（重试编排，设计定稿未写文件）。未开始：`RecipeDraftStore`、运行时接线、Desktop Create 页、全部测试 | 恢复时 resume 原 F1 agent（id 见 SESSION_LOG）或重派：从 `RecipeGenerationService.cs` 续写 → `RecipeDraftStore` → 接线 → Desktop 页 → 测试；**先跑 `dotnet build VFXComposer.sln -c Release`**（WIP 新文件未经编译验证）；注意 Desktop.Tests 的 `FakeDesktopRuntime` 等实现需补 `IAiDesktopRuntime` 新增的两个成员 |

### 工作区待提交文件

无——小任务批（ADR-007 v1.1 / REQ-001 v0.3 / rules README / CODING_STANDARDS §3.2 更新）已全部合入推送；剩余在途仅 O3 与 F1 两个 worktree 任务，交付物在各自分支上，等用户回来后验收合并。

## 2. 待主 agent / 用户拍板的决策（按优先级）

1. **F3 执行器宿主形态**（派发 F3 前定版）：倾向方案——执行层做成库 + 跨进程单写者 durable lock（复用 `ProviderConfigurationRevisionLock` 模式），Desktop/CLI/MCP 三入口各自在进程内宿主执行器，锁保证全局单并发；避免常驻服务，符合 fail-closed 与"无新网络面"。备选：独立宿主进程（利于 `--detach`，但引入进程管理复杂度）。
2. **F2 生产闸**（派发 F2 前定版）：走既有 `BuildProduction`（含 `W24S5ProductionGateRequest` contract-first 准入）还是新增等价受限入口。
3. **F5 MCP 实现底座**：官方 MCP C# SDK 不在批准 feed → 要么走 feed 准入流程，要么手写 stdio JSON-RPC（REQ-002 §7 工具面是闭集，手写量可控，倾向手写）。
4. **batchmode 冷启动延迟**（用户拍板）：分钟级冷启动若不可接受，需另立 ADR 引入常驻可写 Unity 会话；当前按短生命进程走。
5. **旧分支处置**：`codex/m1-protocol-unity`（worktree 有未提交 Unity Worker 生产连接器 WIP）、`codex/m2-production-read`（约 1900 行生产模式 Broker 监督代码）——倾向归档保留不收编；14 个已并入 worktree/分支等 O2/O3/F1 的 worktree 用完后按 `WORKTREE_RETIREMENT.md` 统一退役。

## 3. 恢复开发步骤

1. 查看在途四个子 agent 的完成通知/交付报告（若会话已断，直接看各 worktree 分支的提交与工作区 diff：`git -C D:\wt\i2s-o3 log --oneline master..HEAD`，`git -C D:\wt\i2s-f1 log --oneline master..HEAD`，主工作区 `git status`）。
2. 验收并提交小任务批：ADR-007 v1.1（确认状态 ACCEPTED）+ REQ-001 v0.3 + `docs/rules/README.md`，一个 docs 提交推送。随后把 `CODING_STANDARDS.md` §3.2 的"裁决前只读"措辞更新为引用 ADR-007 定版规则（主 agent 自己改，属管理文件）。
3. 验收 O3：核对锁文件 diff 与基线数字 → 合并 `task/O3-baseline` → 验证 `dotnet restore -p:RestoreLockedMode=true` 全绿 → 推送 → 通告轻闸停用 `-SkipLockedRestore`。
4. ~~验收 F1~~：已完成——独立审计 PASS（锁定 restore 18/18、构建 0/0、全量 483/483），合并 `fd7b508f` 推送；3 条非阻塞建议登记在主计划状态板下方。
5. 按 §2 拍板决策 1，派发 F3（依赖 R3✓、P0-1✓）；F1 合并后派发 F2（依赖 F1✓、R4✓，注意 F2 任务卡里的生产闸决策与 Windows 保留名负向测试要求）。
6. 之后按主计划 DAG：F4（依赖 F1/F3/R2）→ F5 → F6。每步遵循 §5 治理模型（见 `PROJECT_UNDERSTANDING.md`）。

## 4. 派发子 agent 的模板要点（沿用本次会话有效实践）

- **模型选择（用户定版，2026-08-29）**：后续子 agent 一律用 Claude Opus 5 Thinking (High)，仅限 Claude 系；轻量文档修订由主 agent 直接做，不派子 agent。
- 任务书必含：先读主计划任务卡 + CODING_STANDARDS；精确 allow-list；worktree 指令（代码任务）+ **复制批准 feed**（`.codex_tmp/w24-phase1-approved-feed` 未跟踪，新 worktree 没有它 restore 必失败）；PowerShell 5.1 语法警告；禁止 push/合并/越界；交付报告格式（改动清单/命令与数字/已知限制）。
- 文档任务在主工作区只新增文件、禁 git 写操作，由主 agent 验收后提交。
- 交付后：主 agent 初审（小任务）或派只读独立审计（PRD/ADR/代码），建议级问题 resume 原作者一轮微调，微调后由主 agent 提交推送并更新状态板。
- 已知踩坑：并行任务的工作区 diff 会互相混入 `git status`，验收时只 add 本任务 allow-list 文件；构建副作用会改写漂移的锁文件（O3 修复合并前），非本任务文件用 `git checkout` 还原。
