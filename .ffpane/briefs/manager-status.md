# 管理者近况（2026-11-27 暂停）

**状态：用户关机休息，本批次收尾。下次开机从本文件 + 总计划恢复。**

## 目标与路线（已定，不再讨论）
素材改装路线：找现成素材 → 拆零件 → 改参数/换贴图 → 拼装。A 法先行，B 法同步长库。
总计划：`.ffpane/briefs/plan-asset-route-dev-plan.md`（v2，7~11 周）。

## 本批次派出的窗口与结果

| 窗口 | 角色 | 状态 |
|---|---|---|
| `win-b8048209-f94` | 监管（codex gpt-6.1-terra low） | 曾报 blocked（P1.5 等权限批准），已通知收工 |
| `win-99586e86-f19` | P0 地基（opus-5.5 high, edit-exec） | **收尾中**，持有 unity 锁；已通知优先做 git 存档提交 |
| `win-14523d08-f00` | P1.5 ComfyUI（sonnet-5.5 high） | 停在"允许读 E:\Comfy-Desktop"弹窗，无产出，本次关闭 |

## 下次开机的第一件事

1. **先看 git log**：确认 P0 是否落了存档 commit（信息含"素材改装路线登记 + 参数工具首版 + 存档点"）。若没有，先做存档——`.ffpane/briefs` 与 `vfx-lab-assets` 都在忽略列表里，没有 commit 就没有回滚点。
2. **核对 P0 产出**（任务书验收项）：
   - `docs/rules/ASSET_ROUTE.md` 是否新建、ADR-010 是否加了横幅
   - `docs/rules/README.md`、`vfx-lab-assets/README.md` 口径是否统一
   - `vfx-lab-assets/Assets/Editor/VfxParamTool/` 是否存在、往返 diff 是否为空
   - `Packages/manifest.json` 是否加了 VFX Graph 14.0.12
   - `Reports/SUMMARY.md`、`Reports/LICENSES.md` 是否逐包有行
3. **P1.5 重开**：ComfyUI 已装（`E:\Comfy-Desktop`），**models 全空**，GPU RTX 3060 Ti 8G。重开时先让用户批准读 E 盘，或直接给 yolo（需 Tony 同意）。

## 等 Tony 的四件事（未变）
1. 下载 4 个免费包（清单：`.ffpane/briefs/task-download-assets-for-codex.md`，交给 Codex 用浏览器下）
2. 第 11 轮裁决（自有序列帧 × 四风格）
3. 仓库清理 T1~T7（`.ffpane/briefs/plan-repo-cleanup-decision.md`）
4. 产品定位：只自家游戏用（用途 A）还是对外卖工具/资产 —— 决定 EULA 素材能否留在成品

## 下一步（素材到位后）
P1 基底库 v0 → P2 A 法跑真题（火球 / 冰刺；雷电禁改作标尺）→ P3 首批铺开。
