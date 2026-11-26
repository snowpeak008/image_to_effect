# 开发计划：素材改装路线（A 先行 + 零件/配方同步登记）

> 版本 v2（2026-11-26）：并入"上游 AI 素材链路"的判断与 P1.5 spike。

## 一、背景与已定事项

- 路线已定（Tony 2026-11-08 拍板，2026-11-26 复述确认）：**找现成素材 → 拆零件 → 改参数/换贴图 → 拼成新特效**，不再从零生成。
- 依据：`.ffpane/briefs/supervisor-brief.md`、`task-asset-compat-and-param-tool.md`、`result-vfx-asset-sources.md`（30 个来源、许可核对）、`vfx-lab-assets/Reports/dissect/LEARNINGS.md`。
- A/B 两法均可行（Tony 2026-11-26 判断）。**A 先行，但把"登记"写进 A 的完成定义**，否则 B 重建等于从零。
  - A = 从最接近的现成特效起步改（第 10 轮已通过一次，`_test_fireball_problocks`）。
  - B = 零件库 + 配方自己拼（`LEARNINGS.md` 描述的形态）。
- 工程：Unity 2022.3.62f3c1 / URP 14.0.12。主沙盒 `vfx-lab-assets/`（素材路线），旧沙盒 `vfx-lab/` 只读。

## 二、内容生产四段的分工（新，v2）

| 段 | 现状 | 策略 |
|---|---|---|
| ① 概念稿 / 认可稿 | 人工出图，用户选稿 | **借 AI**：ComfyUI + FLUX/SDXL + IP-Adapter 参考一致性，批量出候选。产出必须标注"每个视觉成分对应哪个技术族"（可实施性） |
| ② 素材（贴图 / 序列帧 / 网格） | 程序化生成（`own_fire_frames.py`）；第三方包贴图 | **混合**：程序化定结构与时序，AI 做质感与风格化。禁止纯 AI 直出 flipbook（时序/alpha 不可控） |
| ③ 组装成可跑 Unity 特效 | 已有 20 shader / 20 网格生成器 / 14 模板 / 控制器 v2 / 编译器边界 v2 | **自建，但已建大半**。这是护城河，不从 0 搭 |
| ④ 验收 / 评审 | 契约 + design-director + visual-qa + 用户终审 + HDR ROI 诊断 | 继续用。可加自动像素比对作辅助，**不作验收证据** |

**全行业没有"输入描述 → 输出可跑预制体"的成熟方案**，③ 必须自建；①② 收益来自借力。

### ComfyUI 三个硬约束（决定它只能做一半）
1. **alpha**：火/烟必须带透明通道，生成模型出 RGB，抠像边缘发灰，须专门后处理。
2. **时序一致**：flipbook 需 16/64 帧严格对齐可循环；视频模型帧间跳，故只能"程序化定形 + AI 上质感"。
3. **不可编辑**：AI 产出是像素不是参数，与"参数化生成"的产品方向冲突。

### 法务边界
- 拿 EULA 资产（hun0fx / Vefects 等贴图）作 img2img 输入，衍生图能否商用**不可靠**。
- AI 素材链路的输入只许用 **CC0 或自制程序化帧**。

## 三、现状缺口

| # | 缺什么 | 证据 |
|---|---|---|
| 1 | 路线没进宪法：ADR-010 仍写"绝对禁止序列帧"；`vfx-lab-assets/README.md` 仍是旧文本 | 两文件现状 |
| 2 | 参数 JSON 导出/回写工具未建 | `Assets/Editor/VfxParamTool/` 不存在 |
| 3 | 汇总报告与许可记录未建 | `Reports/SUMMARY.md`、`Reports/LICENSES.md` 缺失 |
| 4 | VFX Graph 14.0.12 未装、样例未导 | `Packages/manifest.json` |
| 5 | 4 个免费包未下载 | `_asset_inbox/brackeys/` 为空 |
| 6 | 第 11 轮（自有序列帧 × 四风格）待裁决 | `_test_fireball_blocks/README.md` |
| 7 | 仓库清理 T1~T7 待拍板、未执行 | `plan-repo-cleanup-decision.md` |
| 8 | **无任何 AI/ComfyUI 内容生产设计**；`research/commercial-vfx/` 仍是"禁序列帧"旧口径 | 全仓 grep 零命中 |
| 9 | `.gitignore` 对 `/vfx-lab-assets/` 的忽略规则未提交，成果无存档点 | `git status` |

## 四、阶段与验收

### P0 地基（不依赖 Tony，2~3 天）

**P0.1 路线登记**
- 改 `docs/rules/ADR-010_CONTENT_PARADIGM.md`：顶部加横幅"已被素材改装路线取代（2026-11-26）"，**不删原文**（三轴目录仍是内容索引）。
- 新建 `docs/rules/ASSET_ROUTE.md`：A 先行 / B 同步登记 / EULA 分层 / AI 素材链路的输入限制。
- 改写 `vfx-lab-assets/README.md`：删"禁止序列帧""暂不实现特效"。
- 修正 `research/commercial-vfx/01_INDUSTRY_PIPELINE.md` 的口径注记（"禁序列帧"降级为旧路线结论）。
- 验收：四份文件口径一致，不再出现"绝对禁止序列帧"作为现行规则。

**P0.2 参数工具 `Assets/Editor/VfxParamTool/`**
- 导出：prefab → JSON（Hierarchy 路径、ParticleSystem 各模块、材质 shader 属性 GUID+路径、VFX Graph exposed）。
- 回写：只写 `原名_mod.prefab` 副本，绝不覆盖原 prefab。
- batchmode 入口；往返自测。
- 验收：①导出→不改→回写→再导出 diff 为空（不可往返字段列原因）；②改 4 项参数截图可见变化。

**P0.3 基线与存档**
- 填 `Reports/SUMMARY.md`、`Reports/LICENSES.md`（hun0fx / Vefects）。
- 补 `com.unity.visualeffectgraph` 14.0.12 + VFX Graph Additions 样例。
- **提交一次存档**：`.ffpane/briefs/` 的关键文档、`.gitignore`、`docs/` 未跟踪文件、路线登记。素材本体不进仓。
- 验收：有 commit 可作为回滚点。

### P1 基底库 v0（需 Tony 下载 + 裁决，1~2 周）

- Tony 侧：下载 Unity Particle Pack、SOLODREAM Free Fireball、Hovl Magic Effects FREE、Brackeys VFX Bundle。
- 执行侧：逐包隔离导入，兼容性矩阵（导入/编译错、粉材质数、HDR/Bloom、截图）。Particle Pack 会覆盖 ProjectSettings：**先备份、后 diff 恢复**。
- 逐包拆解 → 配方入库（延续 `Reports/dissect/`）。
- 第 11 轮裁决落地。
- 验收：零件库 v0 = 贴图/网格/shader 清单 + 每件配方 JSON + 兼容性矩阵。

### P1.5 AI 素材链路 spike（3 天，可与 P0/P1 并行）

- 唯一问题：**能否用 ComfyUI 产出一张可用的火焰 flipbook**（带 alpha、可循环、风格一致、进 Unity 能看到效果）。
- 输入只许 CC0 / 自制程序化帧。
- 通过 → 正式接进 ②；不通过 → ComfyUI 只用于 ① 概念稿，代价 3 天。
- 验收：一段能在 Unity 里播放的 flipbook 素材 + 一页结论（可行/不可行/限制）。

### P2 A 法跑真题（2~3 周）

- 题目：**火球 travel**（被否两次）、**冰刺爆发**（被否一次）。**雷电已终审通过，禁改，只作正向标尺。**
- 每件流程：选最接近基底 → 换贴图/调参数（走 VfxParamTool）→ 截图与认可稿并排 → visual-qa 独立评审 → Tony 终审。
- **完成定义包含配方登记**；未登记不算完成。
- 验收：至少 1 件 Tony 终审通过；零件库 v1 成形。

### P3 首批铺开（4~6 周）

- 高频原型 × 元素 20~30 件，同 P2 流程。
- 美术层所有权：按产品定位换自制 / 委托 / CC0。
- 验收：首批内容库 + 许可清单符合发布形态。

**合计：7~11 周到首批可交付内容；P1.5 通过可压缩 ② 段约 30~50% 的迭代时间。**

## 五、分工与纪律

- 执行窗口 `edit-exec`，只改 `vfx-lab-assets/`、`docs/rules/`、`docs/plans/`、`research/`；不动 `vfx-lab/`。
- 用 Unity（含 batchmode）前 `ffpane_lock` 拿锁 `unity`，用完释放。
- 不做 git 还原 / stash / reset / clean；不删范围外文件。**例外：P0.3 的存档提交经 Tony 同意后可做。**
- 素材不进公开仓库；`/vfx-lab-assets/` 忽略规则随 P0.3 提交。
- 视觉验收只认两双独立眼睛；执行窗口自评不作证据。

## 六、需 Tony 做的事

1. 下载 4 个免费包。
2. 第 11 轮裁决：自有序列帧 + 四风格，通过 / 不通过。
3. 仓库清理 T1~T7 拍板。
4. 产品定位一句话：只给自家游戏（用途 A），还是对外卖工具/资产 —— 决定 EULA 资产能否留在成品里。
5. P1.5 是否开（3 天 spike）。

## 七、风险

1. **EULA**：Asset Store 素材不可再分发；对外产品必须换自制/CC0。
2. **零件语义私有**：hun0fx `Custom1.x`=溶解阈值、`Custom1.z`=亮度加成；Vefects LUT + Custom1/2。换包必须重解，配方必须随零件入库。
3. **A 只验证像不像，不验证能否交付**。
4. **AI 素材的三约束**（alpha / 时序 / 不可编辑）不解决就不要大规模投入。
5. **Unity 单实例**：并发必须排队锁。
6. **执行窗口曾停摆 16 天**：每阶段设明确交付物与验收，避免再次无声停摆。
