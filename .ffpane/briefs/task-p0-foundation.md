# 执行任务 P0：地基（路线登记 + 参数工具 + 存档）

上级计划：`.ffpane/briefs/plan-asset-route-dev-plan.md`（v2）。本卡只做 P0，P1/P2 不做。

## 背景一句话
路线已从"程序化从零生成"改为"现成素材改装"，但仓库宪法仍写着"绝对禁止序列帧"，且改造链的关键工具（参数 JSON 导出/回写）尚未存在。本卡把地基补上并留下存档点。

## 环境
- Unity：`E:\workwork\steamgamework\unit\2022.3.62f3c1\Editor\Unity.exe`（2022.3.62f3c1 / URP 14.0.12）
- 主沙盒：`vfx-lab-assets/`（这是本卡的工作工程）
- `vfx-lab/` **只读，禁止改**

## 只改这些（其余一律不动）
1. `docs/rules/ADR-010_CONTENT_PARADIGM.md`
2. `docs/rules/ASSET_ROUTE.md`（新建）
3. `docs/rules/README.md`
4. `vfx-lab-assets/README.md`
5. `vfx-lab-assets/Assets/Editor/VfxParamTool/`（新建目录）
6. `vfx-lab-assets/Packages/manifest.json`（只加 VFX Graph）
7. `vfx-lab-assets/Reports/SUMMARY.md`、`vfx-lab-assets/Reports/LICENSES.md`（新建）
8. `research/commercial-vfx/01_INDUSTRY_PIPELINE.md`（只加口径注记）
9. `.gitignore`（仅在必要时）
10. 存档提交：**只 add 本卡产出 + 下列既有未提交内容**，不用 `git add -A`

**禁止**：git 还原 / stash / reset / clean；不改 `vfx-lab/`、不改 `project/`（已不存在）、不删范围内外任何既有文件；不碰 `vfx-lab-assets/Reports/dissect/` 与 `Reports/captures/`。

## 任务

### A. 路线登记（文档，先做）
- `ADR-010_CONTENT_PARADIGM.md`：**顶部加横幅**，写"本 ADR 的三轴目录仍作内容索引；其生产方法（程序化从零生成、禁止序列帧）已被素材改装路线取代（2026-11-26），现行规则见 `ASSET_ROUTE.md`"。**不删任何原文**（它是历史与教训记录）。
- 新建 `docs/rules/ASSET_ROUTE.md`，必须写清：
  - 路线：找现成素材 → 拆零件 → 改参数/换贴图 → 拼装。A 法（从最接近的现成特效起步改）先行；B 法（零件库 + 配方拼装）同步长库。
  - **A 的完成定义包含"登记"**：每改一件，把用到的零件来源/许可/参数语义/配方曲线登记进库，否则 B 重建等于从零。
  - 零件语义是包私有的（举例：hun0fx `Custom1.x`=溶解阈值、`Custom1.z`=亮度加成；Vefects 用 LUT + Custom1/2），换包必须重解，故配方必须随零件入库。
  - EULA 分层：Asset Store 素材可用于自家游戏，**不可再分发**；对外产品必须换自制/委托/CC0。
  - AI 素材链路输入只许 CC0 或自制程序化帧（不得用 EULA 贴图做 img2img 输入）。
  - 素材不进公开仓库（`/vfx-lab-assets/`、`/vfx-lab/`、`/_asset_inbox/` 已忽略）。
- `docs/rules/README.md`：规则清单加 `ASSET_ROUTE.md` 一条，并把 ADR-010 那条标注"生产方法已被取代，三轴目录仍有效"。
- `vfx-lab-assets/README.md`：**改写为素材路线工程说明**，删除"禁止序列帧""暂不实现特效"等旧边界，保留 Unity 版本/工程路径信息。
- `research/commercial-vfx/01_INDUSTRY_PIPELINE.md`：只加一段口径注记，说明文中"绝对禁止序列帧"是旧程序化路线的结论，素材改装路线下已不适用（该文件其他内容不改）。

### B. 参数工具（代码，本卡核心）
新建 `vfx-lab-assets/Assets/Editor/VfxParamTool/`：
- **导出**（prefab → JSON）：
  - 层级路径定位每个对象
  - 每个 `ParticleSystem` 的各模块（main/emission/shape/velocity/colorOverLifetime/sizeOverLifetime/renderer 等，用 `SerializedObject` 遍历，曲线与渐变更要可读：关键帧时间+值、渐变颜色+时间）
  - Renderer 材质与其 Shader 属性（颜色/浮点/贴图，贴图用 GUID + 资源路径）
  - `VisualEffect` 组件的 exposed 属性（图内部结构不做）
- **回写**：读 JSON 写回 **`原名_mod.prefab` 副本**，**绝不覆盖原 prefab**；材质同样写副本。
- `-executeMethod` batchmode 入口，导出与回写各一个。
- 无法往返的字段必须列在 JSON 的 `unsupported` 里并说明原因。

**自测（必须真跑，贴结果）**
1. 往返：选至少 2 个 prefab（一个 hun0fx、一个 Vefects），导出 → 不改 → 回写 → 再导出，两份 JSON diff 为空（`unsupported` 字段除外，需逐条解释）。
2. 改值：改 起始颜色 / 发射速率 / 起始大小 / 贴图 四项，回写后用 `VfxPrefabCapture` 截前后对比图，肉眼可见变化。
3. 截图存 `vfx-lab-assets/Reports/paramtool/`。

### C. 基线与存档
- 补 `com.unity.visualeffectgraph` **14.0.12** 到 `Packages/manifest.json`，导入 VFX Graph Additions 样例（从 PackageCache `Samples~` 复制到 `Assets/Samples/...`），编译通过。
- `Reports/SUMMARY.md`：逐包一行（hun0fx、Vefects）——能否直接用、问题、修复方式、截图路径、参数工具用法与已知限制。
- `Reports/LICENSES.md`：每包来源 URL、许可、下载日期（已有信息可从 `result-vfx-asset-sources.md` 与包内 README 取）。
- **存档提交**：一次 commit，只包含：
  - 本卡 A/B/C 产出
  - 既有的 `.gitignore`、`docs/rules/README.md`、`docs/plans/DEV_MEMORY.md` 改动
  - `docs/design/concepts/` 下未跟踪的契约与设计文档（24 个，含 fireball/ice/lightning 契约与 APPROVED 图）
  - `docs/rules/WORKING_GATE_DESIGN_FIRST.md`、`.ffpane/briefs/` 关键文档
  - `research/` 下的 md（不含大日志）
  - **不要** add `vfx-lab-assets/` 的 Assets 与 Library（已被忽略），不要 add 任何二进制大文件
  - commit message 用中文，说明"素材改装路线登记 + 参数工具首版 + 存档点"，末尾按项目要求加 Co-Authored-By
- 提交后 `git status` 必须干净（或只剩明确说明的可忽略项），把 `git log -1 --stat` 贴进汇报。

## 纪律
- 用 Unity（含 batchmode）前 `ffpane_lock` 拿锁 `unity`，用完释放；排队时结束本轮等提醒。
- 命令单条 ≤3 分钟；PowerShell 5.1 禁 `&&`；禁嵌套 Task。
- 不做视觉质量判断（本卡不含内容验收）。
- 完成后 `ffpane_report` done，附 commit hash 与 SUMMARY 路径。**不要 closeAfter**（上级还要复核）。

## 验收（上级会逐条核对）
1. 四份文档口径一致，`grep` 全仓不再把"绝对禁止序列帧"当现行规则
2. `VfxParamTool` 往返 diff 为空 + 改值截图
3. manifest 有 VFX Graph 14.0.12 且编译通过
4. SUMMARY / LICENSES 存在且逐包有行
5. commit 存在、范围正确、`git log -1 --stat` 贴在汇报里
