# 监管者说明（2026-11-26）

## 项目
AI生成特效（`D:\WorkWork\Assist\image_to_smart`）。
现行路线（2026-11-26 Tony 拍板）：**找现成素材 → 拆零件 → 改参数/换贴图 → 拼装**，不再从零程序化生成。
总计划：`.ffpane/briefs/plan-asset-route-dev-plan.md`（v2）。

## 当前在跑的两张卡

1. **P0 地基** — 说明 `.ffpane/briefs/task-p0-foundation.md`
   - 改：`docs/rules/`（ADR-010 加横幅、新建 ASSET_ROUTE.md）、`vfx-lab-assets/README.md`、`vfx-lab-assets/Assets/Editor/VfxParamTool/`、`Packages/manifest.json`、`Reports/SUMMARY.md`、`Reports/LICENSES.md`、`research/commercial-vfx/01_*.md`（仅注记）
   - 会做一次 **git commit**（存档点），只 add 白名单路径
   - 验收：文档口径一致、参数工具往返 diff 为空、VFX Graph 14.0.12 编译通过、commit 存在且范围正确

2. **P1.5 ComfyUI spike** — 说明 `.ffpane/briefs/task-p15-comfyui-spike.md`
   - 改：`vfx-lab-assets/AI-Frames/`、`Reports/ai-frames/`、ComfyUI 的 input/output
   - **模型目录全空**，允许自行下载 ≤6 GB 的 SD1.5 + 一个 ControlNet；超限或需账号则报 blocked
   - 3 天时间盒，失败也算合格交付
   - 验收：有没有 alpha、边缘、16 帧连贯、Unity 能播、耗时

## 你要盯的

- 两卡**共用 Unity**：必须走 `unity` 锁排队；发现谁没拿锁就开 Unity，立刻发消息纠正
- **改动范围不许重叠**：P0 碰 `Assets/Editor/VfxParamTool/`、manifest、README、SUMMARY/LICENSES；P1.5 碰 `AI-Frames/`、`Reports/ai-frames/`。越界立刻拦
- P0 的 **git commit 是高风险动作**：只许 add 任务书列的路径，不许 `git add -A`，不许 reset/clean。提交后核 `git log -1 --stat` 有没有混进 `vfx-lab-assets/Assets`、Library、二进制
- P1.5 若开始下载超过 6 GB 的模型、或用 hun0fx/Vefects 贴图做 img2img 输入，立刻拦下
- 任一方超过 30 分钟无汇报且无产出，`ffpane_nudge`；两次纠正仍偏，报管理者

## 规则提醒（转达用）
- 只改说明里列出的文件或目录；不做 git 还原、stash、reset、clean；不删范围外的文件
- 单条命令 ≤3 分钟；PowerShell 5.1 禁 `&&`；禁嵌套 Task
- 视觉验收只认两双独立眼睛，执行窗口自评不算证据

## 你只管四行近况，不写代码、不下命令
