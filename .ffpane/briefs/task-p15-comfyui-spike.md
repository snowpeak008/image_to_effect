# 执行任务 P1.5：ComfyUI 素材链路 spike（3 天，可失败）

上级计划：`.ffpane/briefs/plan-asset-route-dev-plan.md`（v2）§P1.5。本卡只回答一个问题，不做别的。

## 唯一问题

**能否用 ComfyUI 产出一张可用的火焰 flipbook**——带 alpha、16 帧连贯、能循环、风格一致、进 Unity 能看到效果？

能 → 结论写"可行 + 限制条件"，后续接进素材生产。
不能 → 结论写"不可行 + 卡在哪"，ComfyUI 退回只做概念稿。**失败也是合格交付**，不要为了交差造假样本。

## 环境（已实测）

| 项 | 值 |
|---|---|
| ComfyUI | ComfyUI Desktop，安装在 `E:\Comfy-Desktop` |
| 共享目录 | `E:\Comfy-Desktop\ComfyUI-Shared`（`models/`、`input/`、`output/`） |
| **模型现状** | **`models/` 下全部子目录都是空的，一个模型都没有** |
| GPU | NVIDIA RTX 3060 Ti，**8 GB 显存** |
| Python | 3.12.4 / 3.14.4 均可用 |

## 允许下载的模型（总额 ≤ 6 GB）

因为显存只有 8 GB，**不要碰 FLUX / SDXL base**（跑不动或极慢）。按这个范围：

- SD 1.5 底模（fp16，约 2 GB），选官方或 Stability 发布、许可清晰的
- ControlNet 一个（canny 或 depth，约 1.4 GB）——用于锁住焰形轮廓
- 如需 VAE，用底模自带的，不额外下

**超过 6 GB 或需要账号/付费的模型一律不下载**，写进 blocked 让上级定。
下载前先查磁盘剩余空间，低于 20 GB 就报 blocked。

## 做法（定形靠程序化，质感靠 AI）

1. **输入不要从零生成**。用仓里已有的程序化帧做源：`vfx-lab-assets/Tools/framegen/own_fire_frames.py`（四种风格 flat / painterly / sharp / pixel）。它的输出是结构正确的焰形，只是质感"代码味"。
2. 用 ComfyUI 做 **img2img 风格化**（+ ControlNet 锁轮廓），目标是把程序化帧重绘成手绘感，**不改变时序结构**。
   - 关键：同一组参数、同一 seed 策略跑完 16 帧，保证风格一致。
3. **alpha 必须自己解决**：生成模型出 RGB。做法任选其一并记录：
   - 用原程序化帧的 alpha 作为遮罩回贴；
   - 或生成后在 Python 里按亮度/色差抠像，再做边缘去灰（premultiply 处理）。
4. 输出：16 帧 RGBA PNG，`vfx-lab-assets/AI-Frames/out/fire_<style>/frame_00..15.png` + 一张排成 4×4 的预览图。
5. 进 Unity 验证：在 `vfx-lab-assets/` 里建一个最小播放物（一个 quad + flipbook 材质 + 循环播放脚本），截 3 帧（t0/t8/t15）证明能播。**用 Unity 前先 `ffpane_lock` 拿锁 `unity`**，用完释放；锁被占就结束本轮等提醒。

## 只改这些

- `vfx-lab-assets/AI-Frames/`（新建）
- `vfx-lab-assets/Reports/ai-frames/`（新建）
- `E:\Comfy-Desktop\ComfyUI-Shared\input\`、`output\`（只放自己的输入输出）

**禁止**：
- 改 `vfx-lab-assets/` 其他任何目录（另一张卡 P0 正在改 `Assets/Editor/VfxParamTool/`、`Packages/manifest.json`、`README.md`、`Reports/SUMMARY.md`、`Reports/LICENSES.md`）
- 改 `vfx-lab/`、`docs/`、`.gitignore`
- git 还原 / stash / reset / clean / commit / push
- 用 EULA 资产（hun0fx / Vefects 的贴图）作为 img2img 输入——输入只许 CC0 或自制程序化帧
- 执行任何来源不明的脚本

## 交付

1. `vfx-lab-assets/Reports/ai-frames/SPIKE.md`，必须含：
   - 结论：可行 / 不可行 / 有条件可行
   - 实际用了什么模型（名称、大小、许可）
   - 工作流（节点结构或 API 调用的 JSON 路径）
   - **alpha 怎么解决的**、边缘质量如何（给放大截图）
   - 16 帧一致性如何（有没有闪烁、跳变，给对比图）
   - 耗时：单帧 / 16 帧
   - 如果接进正式产线，还差什么
2. 素材：`AI-Frames/out/fire_<style>/` 16 帧 + 预览图
3. Unity 播放验证的 3 张截图
4. 汇报 `ffpane_report` done（或 blocked），附 SPIKE.md 路径

## 时间盒

**3 天为限**。到第 2 天结束时如果还跑不出第一张像样的帧，停下来写"卡在哪"的结论，不要硬撑到超期。

## 判据（上级会看）

- 不看"像不像火"（那是内容验收，不在这张卡）
- 只看：有没有 alpha、边缘干不干净、16 帧连不连贯、Unity 里能不能播、耗时多少
