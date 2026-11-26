# 02 只依赖 Unity：技术族如何达到商用质感

上位：[`README.md`](README.md) · [`01_INDUSTRY_PIPELINE.md`](01_INDUSTRY_PIPELINE.md)  
对照实现规格：`docs/design/paradigm/TECH_FAMILY_SPEC_*.md`（本文讲原则与官方能力，不复制规格清单）

---

## 0. 覆盖面声明

本文覆盖 **5 个 Unity 原生技术族** 在全部原型 × 元素 × 风格 × 2D/3D 上的用法原则、混合 / HDR / 可选折射边界、以及六档降级逻辑。不覆盖任何单一特效的节点图。**禁止序列帧**在本文落实为：不使用 Texture Sheet Animation 的逐帧播放、不使用 Shader Graph Flipbook 节点作为形态来源、不烘焙图集当主体。

---

## 1. 主结论的技术翻译

「商用质感」在引擎里不是一个后处理开关，而是五件同时成立的事：

1. **形态随时间被算出来**（噪声、SDF、阈值、流动、顶点位移、程序化网格）。
2. **颜色在线性 HDR 里按台阶走**，热核可以 > 1，而不是 0–1 色相条。
3. **混合模式按层职责选**（加法做光、Alpha 做体积、Multiply 做吸光、硬裁做晶体/裂口）。
4. **粒子只承担「随机与密度」**，不承担「整张会动的主体贴图」。
5. **光跟着预制体走**（局部光 + 自造辉光），整屏 Bloom 只作为用户侧锦上添花。

Unity 官方已经分别提供了这些能力；缺的是把它们按层职责编进一个自包含预制体。

---

## 2. 五族闭集 ↔ 官方能力

### 2.1 程序化材质（Shader Graph）——替代序列帧的核心

官方 Procedural 节点：Simple Noise（Value）、Gradient Noise（Perlin）、Voronoi（Worley）、以及 Ellipse / Polygon / Rectangle 等形状。Feature Examples 写明：程序化噪声与形状**不占贴图内存、无限表面积、与分辨率解耦**；SDF 比「实心形状」更有用，因为可以并、差、描边、软硬边。UGUI 样例进一步把 SDF 接到抗锯齿，得到分辨率无关的硬边 / 软边。

可迁移用法（全部原型通用）：

| 程序化操作 | 商用观感对应 | 注意 |
|---|---|---|
| 各向异性缩放 UV 后再采噪声 | 去掉「团块感」：沿运动轴低频、垂直轴高频 | 各向同性噪声是廉价特效的第一特征 |
| 噪声 + 阈值 / Step / Smoothstep | 硬边晶体、软烟、溶解前沿 | 溶解教程（公开文章）用的就是这条；我方用它做**所有**消散 / 生长，不用图集 |
| 双阈值（内硬外软） | 硬主体 + 柔边缘，一层材质里完成部分硬柔反差 | 不够时再叠加独立辉光层 |
| 多层噪声不同速度比 | 长时循环看不出底图（Destiny「错开混合」的 Unity 版） | 档位削减层数，不改形态语义 |
| 沿 `uv1`（弧长 / 高度 / 角度）推进阈值 | 生长、蔓延、收束 | 网格族必须写出 `uv1`，否则材质族断粮 |
| 色板 LUT（外部出图仅限此）+ HDR 乘法 | 四级亮度：hot / primary / secondary / residue | LUT 不承担主体形状 |
| `StyleStage` 末端量化 / 描边 | 风格与内容解耦 | 像素风不降 RT 分辨率 |

**明确不用的官方能力**：Feature Examples 的 Flipbook 节点（含帧间混合）。引擎有，产线无。

顶点位移：官方把位移放在顶点阶段；我方约定运行时形变走位移、不重建网格（与网格族分工：需要拓扑 / 物理 / 真遮挡才生成网格）。

### 2.2 GPU 粒子（VFX Graph）——高密度与规则驱动

官方定位：在 GPU 上模拟，粒子数量级可达百万；用图而不是固定模块；URP / HDRP 可用，Built-in 不可用；需要 Compute Shader 与 SSBO。默认事件 `OnPlay` / `OnStop`，可自定义事件并从 C# 发送 Event Attribute Payload。GPU Events（实验特性）允许粒子死亡 / 按时间 / 按距离触发子粒子，子系统继承源属性。Turbulence 块用 Value / Perlin / Cellular curl 噪声改速度，参数含频率、八度、粗糙度、空隙度——这是「自然运动」的官方入口，用来替换离线矢量场烘焙的日常情况。

选它的层：稠密 `emission`、需要湍流 / 吸引排斥 / 深度碰撞的体、事件分裂（火花从主体脱落）。

不要选它的层：必须与 2D Sprite 逐层交错排序的层（一个 Visual Effect 是排序整体）；大量小实例的低端场景（社区与官方讨论：多实例时 Built-in Particle System 开销更小；GPU 已满时 VFX Graph 没有「免费性能」）。

The Heretic / Unite Copenhagen 证明：复杂外观可以完全由 GPU 粒子 + 暴露参数实时塑形（Morgan 拆成多张图、UV 空间烘焙位置法线、集中编辑器改共享参数）。可迁移的是「参数化 + 多系统分工 + 实时预览」，不是 HDRP 数字人管线本身。

### 2.3 CPU 粒子（Built-in Particle System）——排序、回读、低端

官方对照表：

| | Particle System | VFX Graph |
|---|---|---|
| 数量级 | 数千 | 数百万 |
| 物理 | 可与 Unity 物理交互、碰撞可回读 | 与图内定义物交互（如深度缓冲） |
| 脚本 | 逐粒子读写 | 暴露属性 + 事件 |
| 管线 | Built-in / URP / HDRP | URP / HDRP |
| 编写 | Inspector 模块 | 图 |

本路线把它当成**能力集不同的族**，不是过时替代品：

- 2D：`ParticleSystemRenderer.sortingLayerID / sortingOrder` 可插入排序层。
- 低端 / GPU 已满：社区实测集成显卡上 Shuriken 往往更稳。
- 需要 `OnParticleCollision` 或与刚体碎块互动的轻量屑。
- Overlay 画布：真粒子不可靠时，降级为材质内 SDF 伪粒子（ADR-010 §4bis），仍不是序列帧。

粒子**形状**仍由材质族 SDF 产生，不走 Texture Sheet 动画。模块只负责寿命、速度、力、噪声、子发射。

### 2.4 网格几何——体积、拓扑、物理

行业（Destiny）用 mesh shader 做长时体积；Houdini 产线用预破碎 + 筛块。Unity 对等物全部在引擎内：

- 基础几何与脚本生成网格（球 / quad / 环 / 锥 / 螺旋 / 簇 / 折线）。
- `TrailRenderer` / `LineRenderer`：运行时拓扑，适合轨迹与链。
- 预破碎网格 + Rigidbody：物理破坏原型。
- Cloth：布料原型，按档位关。
- 卡通 3D 描边壳（Cull Front）；低档改为材质暗边。

生成时机原则：编译期资产化，保证确定性与预算可查；运行时只位移、不重建。网格必须带 `uv1` 结构参数与顶点色语义，供材质族流动 / 阈值使用——这是「元素一次预设、全部原型获得」在几何上的接口。

官方管线对照：VFX Graph 可输出网格粒子、软粒子、深度碰撞；这些补的是「粒子当网格用」，不能替代「特效自己就是一坨有遮挡的几何」。

### 2.5 局部光——发光语义的一等成员

3D：预制体子节点 Point / Spot，范围随 `scale`，强度走 HDR，模式 `steady / breathe / flicker / pulse / strobe`。  
2D：URP Light2D（Point / Spot / Freeform / Sprite）。官方要求目标 Sorting Layer 配准；层集合不一致会拆批、提高 Light RT 成本。**不要用 Global 2D Light**——那是场景全局光，属资产外。

VFX Graph 在 URP 2D 下官方对照写明：不支持 2D Lights。因此 2D 投影里「照亮周围精灵」的职责应落在 Light2D 子节点 + 受光材质，而不是指望 GPU 粒子当灯。

光与自造辉光必须同源节拍，避免「灯闪晕不闪」。低档策略是把光烘进材质发光，**删的是灯组件，不是发光职责**。

---

## 3. 混合模式与 HDR：商用「能量感」的算术

URP 官方混合（Source = 本层，Destination = 背后）：

| 模式 | 公式要点 | 层职责 |
|---|---|---|
| **Additive** | `(SrcRGB * SrcA) + Dst` | 辉光、闪、热核、电弧。最快之一。Alpha 是强度，不是「透明度」 |
| **Alpha** | 标准 lerp | 烟、雾幕、有遮挡语义的体积。最贵，尤其多层重叠 |
| **Premultiply** | 预乘后与 Alpha 类似 | 硬边 + 软边同居、减少白边 |
| **Multiply** | `Src * Dst` | 吸光、暗核、墨渍。不是发光 |

性能官方顺序约：Additive ≈ 最快，Alpha 最慢；但**过度绘制往往比混合模式更致命**。这直接支持「低亮大雾幕用大面 + 极低 alpha + 少层」，而不是堆十张半透明团。

HDR：URP 资产打开 HDR；材质 Emission / 加法颜色强度可 > 1。官方 Lit 说明：要比白色更亮，在 HDR 取色器里加 Intensity。Volume Bloom 的 Threshold 在伽马空间比较亮度，默认约 0.9——**这是用户场景的事**。预制体只保证：关 Bloom 时，台阶与自造辉光仍然可读。

自造辉光（ADR-010 §4bis / 质感标尺 §3bis）：跟随主体的加法柔光面，参数化半径、衰减、打散、内外色、层数、各向异性、深度软化、与灯同源脉冲。判据：**光晕跟着特效走 = 可自带；光晕改变整个画面 = 归用户。** 官方 Bloom 文档写明它通过 Volume 作用于摄像机整幅画面，正好落在资产外。

真 Bloom 相对自造辉光不可替代的只有两点：按实际场景亮度自动响应、对全场统一。单个特效资产两条都不必要。

---

## 4. 可选折射：官方能力，运行时降级

URP Asset 的 Opaque Texture 会在画透明之前生成 `_CameraOpaqueTexture`（类似旧 GrabPass），官方用途举例：磨砂玻璃、水折射、热浪。Shader Graph Scene Color 在 URP 采样的就是这张不透明缓冲；节点只支持片元阶段；未支持的管线返回黑。

本路线裁定：可选层 + 自动降级。检测到 Opaque Texture 则 Scene Color 真折射；否则法线扰动。**不**给用户加自定义 Renderer Feature（跨版本脆、与既有 Feature 冲突）。透明物体互不进这张缓冲——不要指望「透明特效折射另一透明特效」。Overlay 相机不支持该节点所依赖的捕获路径。

软粒子同理：官方软粒子靠深度纹理，避免与不透明几何硬切。深度纹理也是用户场景开关；没有深度时层仍须靠阈值与尺寸成立，深度软化是加分项（`glowSoftDepthFade` 同类）。

---

## 5. 2D / 3D 投影：同一套族，不同接线

| 问题 | 3D | 2D |
|---|---|---|
| 体积 | 体积噪声、球壳、真网格、菲涅尔 | 多层 quad、极坐标 SDF、排序层叠体量 |
| 光 | Point / Spot | Light2D，Target Sorting Layers 必须覆盖特效层 |
| 粒子 | 优先 VFX Graph（档位允许时） | 排序敏感 → Particle System；VFX Graph 不作 2D 灯 |
| 像素风 | 物体空间栅格，体素感 | 主场；shader 量化，不降 RT |
| 描边 | 外壳网格或材质暗边 | SDF 外扩 |
| UGUI | 一般不走 Overlay | Screen Space-Camera / World 用真粒子；Overlay 用材质伪粒子 |

维度是编译期关键字，不是两套作者。

---

## 6. 六档：官方硬件事实写成预算

官方硬约束：VFX Graph 要 Compute + SSBO；OpenGL ES 不在支持之列；URP 早期版本对 VFX 曾长期 Preview。因此：

- 手机低 / 中：默认禁用 GPU 粒子，映射到 CPU 模板或材质伪粒子。
- 手机高 / PC 低：有限 GPU，容量与噪声八度截断。
- PC 中 / 高：湍流八度、网格顶点数、辉光层数放开。

降级必须保持层的**构造性职责**（仍有核、仍有接地光语义），只减采样与实例。这对应 Houdini 讲座里的「预算内筛细节」，用 Unity 档位表达。

---

## 7. 生命周期与对外接口（Unity 侧）

VFX Graph：自定义 Event + payload；组件可 Play / Pause / 按步 Simulate。  
Particle System：同样有播放 API 与逐粒子读写。  
预制体统一暴露：标准节拍事件、色板、强度、缩放、播放速度、原型特有量。用户在此之上接音效、震屏、Volume。

不要 `PlayOnAwake` 绑死场景；控制器 `SendEvent` 驱动，保证「丢进场景」与「代码点播」同一条路。

---

## 8. 行业缓存格式 → Unity 替换表

| 行业输入 | 我方替换 | 不替换成 |
|---|---|---|
| 烟雾 flipbook | 噪声体积 / 平面流动 + 软边 | 图集播放 |
| 爆炸序列帧 | 阈值推进 + 环网格 + 短寿命 GPU/CPU 爆发 | 12 帧贴图 |
| Houdini 点缓存 | VFX Graph 力场 + 编译期网格 | 运行时读 JSON 缓存（不引入格式依赖） |
| VAT | 顶点位移子图 | 外部 VAT 贴图管线 |
| 6-way 烟光照 | 局部光 + 材质明暗 | Houdini 6-way 导出 |
| Niagara 发射器层 | 层角色 × 五族 | 迁移 Unreal 资产 |
| 全屏 Bloom | 自造辉光（必需）+ 用户 Bloom（可选） | 预制体挂 Volume |

---

## 9. 本节收束

Unity 并不缺商用特效的零件：程序化节点、两种粒子系统、网格与拖尾、2D/3D 灯、四种透明混合、HDR、可选 Scene Color。缺的是**禁止用序列帧走捷径**之后，仍按层把零件组装成自包含预制体。下一篇给出判定「组装是否够商用」的标尺。
