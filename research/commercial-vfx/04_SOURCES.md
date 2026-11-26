# 04 公开来源与抽取记录

检索日期：2026-09-15  
方法：公开 Web 检索 + 原文摘要。不粘贴著作 / 教程长文。  
独立出处计数：**12**（按出版方 / 演讲主体去重，同一场演讲的 Vault / YouTube / 报道只计 1）。页级 URL 见 §3，共 31 条。

---

## 1. 计数规则

- **独立出处** = 不同机构或不同公开演讲 / 访谈 / 教程主体，不是同一手册的不同章节。
- Unity 手册多页 + Graphics 仓库着色器 + VFX Toolbox README 合并计为 **1**（「Unity 官方文档与附属仓库」）。Feature Examples 的 Flipbook 专节只作为该出处的一条 URL。
- Unity Demo 团队 / Unite *The Heretic* 与手册分开计（制作案例 ≠ API 说明书）。
- GDC 2017 VFX Bootcamp 的 Vault、YouTube、Game Developer 报道合并计为 **1**。
- 社区帖、独立教程、不同 GDC/SIGGRAPH 演讲、不同厂商课程各计独立出处。

**12 个独立出处**：Unity 官方文档；Unity Demo / Unite *The Heretic*；Unity Discussions；80.lv Destiny 特效访谈；SIGGRAPH Destiny 粒子架构；GDC 2017 Destiny TFX；GDC 2017 VFX Bootcamp（Riot + Blizzard）；SideFX Houdini→Niagara；Mike Lyndon Illume；SideFX Houdini→Unity VFX Graph；Daniel Ilett 溶解；Bugnet URP Bloom。

§2 是这 12 条；§3 是页级书目（封面链 + 同场报道链都列出，便于核对）。

---

## 2. 独立出处一览（12）

| # | 出处 | 类型 | 抽取的可迁移原则 |
|---|---|---|---|
| 1 | Unity 官方手册 / 包文档 / Graphics 仓库（VFX Graph、粒子选型、URP 混合、Shader Graph 程序化与 Feature Examples、Scene Color、Opaque Texture、2D Light、Bloom Volume、HDR、`Bloom.shader`、VFX Toolbox Houdini README） | 引擎说明书 | 五族能力边界；混合公式；HDR / Bloom 属 Volume；折射依赖用户勾选 Opaque Texture；2D 灯按 Sorting Layer；VFX Graph 要 Compute；引擎有 Flipbook **但不采用**；官方曾提供 DCC 导出 **但不接入** |
| 2 | Unite Copenhagen / unity.com *The Heretic*（含 GitHub 角色说明） | 官方制作案例 | GPU 粒子可实时塑形；多图分工 + 大量暴露参数；原则可迁，HDRP 预设不可当 URP 产线 |
| 3 | Unity Discussions：VFX Graph vs Particle System | 社区实测 | 多实例与 GPU 已满时 CPU 粒子可更好；低端要降级，不是「全家上 GPU」 |
| 4 | 80.lv：《Destiny 2: VFX Production Tips》（Mike Stavrides） | 商业访谈 | 沟通优先；分层欺眼；**基本不用 flipbook**；mesh shader 做长时体积；混合模式组合；动态灯接地；震屏 / 后处理是包装 |
| 5 | 80.lv / SIGGRAPH：Destiny Particle Architecture（Brandon Whitley） | 图形演讲 | 节点图 + 表达式；亚秒迭代；CPU/GPU 执行；运动基元驱动粒子 |
| 6 | GDC 2017：Destiny TFX Shader System | 图形演讲 | 同一节点图用变体层长出多外观；着色器组件可复用——对应主图闭集 + 风格子图 |
| 7 | GDC 2017：Visual Effects Bootcamp: Artistic Principles of VFX（Jason Keyser, Hadidjah Chamberlain；Vault + YouTube + Game Developer 报道） | 艺术演讲 | 明度、形状、对比、色彩、时间、威胁、层次；先色块后工具；跨类型有效 |
| 8 | SideFX：Realtime FX with Niagara | 厂商课程 | 行业现状：Houdini 点缓存 / 体积进 Niagara；我方只取「仿真结果应用力场」，不取插件链 |
| 9 | Mike Lyndon：Realtime VFX for Games（Houdini Illume） | 行业讲座 | 实时预算砍几何；筛值得看的碎块；速度场 / 流图；循环序列是行业手段——我方用噪声循环替换 |
| 10 | SideFX：Magic Projectile FX for Unity | 厂商课程 | 行业把 Houdini 网格 / 场接到 VFX Graph；我方用程序化网格 + 图内力场替换 DCC 依赖 |
| 11 | Daniel Ilett：Dissolve in Shader Graph and URP | 独立教程（摘要） | 噪声 + 世界坐标阈值 + Step 即可做消散，无需图集 |
| 12 | Bugnet：URP 自发光粒子与 Bloom | 实践短文 | Bloom 吃的是 HDR > 1 与 Threshold；佐证「关 Bloom 仍要自亮」 |

---

## 3. 页级书目（摘要 + 链接）

### A. Unity 引擎能力

1. **Visual Effect Graph（手册）**  
   https://docs.unity3d.com/Manual/VFXGraph.html  
   GPU 大规模粒子；需要高度可定制行为时优于 Built-in Particle System。

2. **Choosing your particle system solution**  
   https://docs.unity3d.com/Manual/ChoosingYourParticleSystem.html  
   两套方案可并存（平台支持 Compute 时）。CPU：数千、可读写、可跟物理。GPU：数百万、图编写、缓冲访问因管线而异。

3. **VFX Graph Events**  
   https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.0/manual/Events.html  
   `OnPlay` / `OnStop`、自定义事件、C# payload、GPU Events 子发射（实验开关）。

4. **VFX Graph Turbulence**  
   https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.4/manual/Block-Turbulence.html  
   Curl 噪声力场；八度 / 频率 / 粗糙度——日常「自然运动」不必外烘焙场。

5. **VFX Graph 系统需求**  
   https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.0/manual/System-Requirements.html  
   Compute + SSBO；URP / HDRP 版本矩阵；移动端与 GLES 限制。

6. **管线功能对照（含 VFX Graph 行）**  
   https://docs.unity3d.com/6000.2/Documentation/Manual/render-pipelines-feature-comparison.html  
   URP：软粒子、Shader Graph、相机缓冲、实例化；**2D 下无 2D Lights / 2D 精灵发射器**；GLES 不支持。HDRP 另有扭曲、体积雾输出等——不作为本 URP 产线依赖。

7. **URP Blending Modes**  
   https://docs.unity3d.com/Manual/urp/blending-modes.html  
   Additive / Alpha / Premultiply / Multiply 公式与大致成本。Additive：`(SrcRGB * SrcA) + Dst`。

8. **Shader Graph Procedural nodes**  
   https://docs.unity3d.com/Packages/com.unity.shadergraph@17.0/manual/Procedural-Nodes.html  
   Simple / Gradient / Voronoi 噪声与基础形状。

9. **Simple Noise / Voronoi 节点**  
   https://docs.unity3d.com/Packages/com.unity.shadergraph@17.4/manual/Simple-Noise-Node.html  
   https://docs.unity3d.com/Packages/com.unity.shadergraph@17.6/manual/Voronoi-Node.html  
   输出 0–1；Deterministic hash 跨平台一致——服务可复现种子。

10. **Feature Examples：程序化噪声 / SDF / Flipbook**  
    https://docs.unity3d.com/Packages/com.unity.shadergraph@17.6/manual/Shader-Graph-Sample-Feature-Examples.html  
    程序化：无贴图内存、无限面积、与分辨率无关。SDF 可组合。Flipbook 是图集逐帧——**记录为存在但禁用的能力**。

11. **Scene Color node**  
    https://docs.unity3d.com/Packages/com.unity.shadergraph@17.6/manual/Scene-Color-Node.html  
    URP 采样不透明纹理；只进片元；不支持则返回黑。

12. **URP Asset：Opaque Texture / Depth Texture**  
    https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@16.0/manual/universalrp-asset.html  
    透明之前的场景快照；官方举例含折射与热浪。用户勾选即可，无需自写 Feature。

13. **URP Light 2D**  
    https://docs.unity3d.com/6000.7/Documentation/Manual/urp/2DLightProperties.html  
    类型、Target Sorting Layers、不要用 Global 当特效灯。优化见 Light Batching Debugger 文档。

14. **Add post-processing / Bloom Volume**  
    https://docs.unity3d.com/Manual/urp/add-post-processing.html  
    https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@16.0/manual/post-processing-bloom.html  
    Bloom 是 Volume Override，作用于摄像机画面。Threshold 决定提取亮度。属资产外。

15. **Enable HDR in URP**  
    https://docs.unity3d.com/Manual/urp/post-processing/enable-hdr-output-urp.html  
    HDR 是管线 / Player 开关；特效只负责写出 > 1 的颜色。

### B. Unity 制作案例

16. **The Heretic**  
    https://unity.com/the-heretic  
    库存 Unity 2019.3 + HDRP + VFX Graph。Unite：Adrian Lazar / Andy Touch 讲 Morgan 的实时 VFX 工作流。

17. **TheHeretic-VFXCharacter（GitHub README）**  
    https://github.com/Unity-Technologies/TheHeretic-VFXCharacter  
    约 17 张图、UV 空间网格数据、约 300 暴露参数、集中编辑器。抽取：复杂外观靠参数化 GPU 模拟，不靠序列帧角色。

### C. 商业项目与 GDC / SIGGRAPH

18. **Destiny 2: VFX Production Tips**  
    https://80.lv/articles/destiny-2-vfx-production-tips  
    沟通、欺眼、不用 flipbook、mesh + 混合、灯、后处理与震屏的组合。后两项不进我方预制体。

19. **SIGGRAPH: The Destiny Particle Architecture**  
    https://80.lv/articles/siggraph-the-destiny-particle-architecture  
    节点图粒子、表达式、双后端、运动基元。

20. **TFX: Destiny Shader System (GDC 2017)**  
    https://advances.realtimerendering.com/destiny/gdc_2017/index.html  
    组件化着色器、元数据、变体层。对应「主图闭集 + 风格 / 元素变体」。

21. **GDC Vault: Artistic Principles of VFX**  
    https://www.gdcvault.com/play/1023943/Visual-Effects-Bootcamp-Artistic-Principles  
    Riot + Blizzard；原则与类型无关。

22. **Game Developer 报道**  
    https://www.gamedeveloper.com/art/video-applying-artistic-principles-to-vfx-design-for-games  
    2019-02-22 二次报道，指向 GDC YouTube。

23. **演讲影像**  
    https://www.youtube.com/watch?v=-L2JvngkkWw  
    用于核对「先节拍与色块」的问答，不转写全文。

### D. Houdini / Niagara 行业现状（只抽原则）

24. **Realtime FX with Niagara（SideFX）**  
    https://www.sidefx.com/tutorials/realtime-fx-with-niagara-ue4/  
    点缓存 / 体积 / 冲击数据进 Niagara。记录为行业现状。

25. **Realtime VFX for Games — Mike Lyndon**  
    https://www.youtube.com/watch?v=WbypqgFpD64  
    电影→游戏差异；破碎预算；速度场；循环火序列。循环火在行业常是 flipbook——我方改为程序化循环。

26. **Magic Projectile FX for Unity（SideFX）**  
    https://www.sidefx.com/tutorials/magic-projectile-fx-for-unity/  
    Houdini 出网格 / RBD / 矢量场，Unity VFX Graph 做玩法侧。证明「引擎内粒子图接得住场」；我方场在图内生成。

27. **Unity VFX Toolbox Houdini README**  
    https://github.com/Unity-Technologies/VFXToolbox/blob/master/DCC-Tools~/Houdini/README.txt  
    官方曾提供点缓存 / flipbook / VAT / 6-way 导出。记录「Unity 也能接 DCC」，同时确认本路线**不接**。

### E. 独立实践（摘要级）

28. **Daniel Ilett — Dissolve Effect in Shader Graph and URP**  
    https://danielilett.com/2020-04-15-tut5-4-urp-dissolve/  
    Simple / Gradient / Voronoi + Remap + 世界高度阈值 + Step → Alpha。证明消散是程序化一等公民。

29. **Bugnet — Bloom not affecting emissive particles**  
    https://bugnet.io/blog/how-to-fix-bloom-not-affecting-emissive-particles  
    颜色 Intensity > 1、管线 HDR、Bloom Threshold 低于自发光。用来解释「用户侧 Bloom 怎么接」，不是让预制体依赖它。

30. **URP Bloom.shader（Graphics 仓库）**  
    https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Shaders/PostProcessing/Bloom.shader  
    预过滤按亮度减 Threshold；证明 Bloom 吃的是整屏 HDR 缓冲。

31. **Unity Discussions — Is VFX graph always better?**  
    https://discussions.unity.com/t/is-vfx-graph-always-better-than-the-particle-system/816576  
    官方人员亦指出：大量小实例时 Built-in 开销更低；可用一张主 VFX 编排多点触发。

---

## 4. 未采用或降权的材料

- 各类「做某一个法术」的逐步跟练（含 Niagara 暗能球等）：只借用「核 / 晕 / 烟 / 电」层职责词，不引用步骤，不进入样例以外的正文。
- studylib 上的 League VFX 指南转载：版权与版本不清，**不引用正文**；艺术原则以 GDC 演讲与 Game Developer 报道为准。
- HDRP 独有（体积雾输出、半分辨率 VFX、官方 Distortion）：记录为上限，不写入 URP 产线依赖。

---

## 5. 主结论与来源的对应

| 结论句 | 主要支撑 |
|---|---|
| 不用 flipbook 也能做 3A 级实时特效 | Destiny 访谈 #18；本路线用 Shader Graph 程序化 #8–10 替换其「混合错开贴图」 |
| 复杂感来自分层与混合，不是一张序列 | #18、#21、URP 混合 #7 |
| GPU 粒子是密度与规则，不是全家桶 | #2、#3、#16、#31 |
| 辉光可自带，Bloom 归用户 | ADR-010 + #14、#15、#30 |
| 折射可选、用户只勾一个复选框 | #11、#12 |
| 低端必须 CPU 降级 | #2、#5、#6、#31 |
| 先节拍与沟通，后工具 | #4、#7、#9 |

---

## 6. 检索缺口（已知限制）

- 多数 GDC Vault 全文需订阅，艺术原则细节来自公开 YouTube / 报道摘要，不是逐页讲义。
- 没有检索到「只用 URP、全程序化、零 flipbook」的完整商业项目开源案例；*The Heretic* 最接近但走 HDRP 且含扫描数字人。
- 中文商业项目制作复盘公开材料少，本包以英文公开演讲与官方文档为主。
- 未引用任何付费课程的受版权保护长文。
