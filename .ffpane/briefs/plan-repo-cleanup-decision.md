# 计划：仓库清理方案拍板

完整方案：`.ffpane/briefs/result-repo-cleanup-inventory.md`（规划窗口盘点，监管者已核对）。

## 背景
- 仓库里大部分东西属于旧路线：VFX Composer 的 .NET 栈、Recipe 编译器、程序化 shader、几轮 FAIL 样片和证据帧。新路线（素材二次开发）基本用不上。
- git 历史里**没有第三方素材**，EULA 方面是干净的，不需要改写历史。

## 方案做什么
1. **先保存**：把还没提交的有价值内容提交进 git，包括 `DEV_MEMORY.md` 等 3 处改动、docs 下 24 个未跟踪文件、`research/`。这一步必须先做，否则这些东西删了就找不回来。
2. **打归档 tag** `archive/old-route-20261110`：旧的一切都封存在里面，以后要哪个文件，用 `git show` 就能取回。
3. **删垃圾**，约 4.1 GB。这部分 git 里找不回，但也都没有价值：
   - `.codex_tmp` 1.4 GB；
   - bin/obj；
   - `vfx-lab/Library` 2.1 GB，Unity 下次打开时会重新生成；
   - `test-results/` 和两个日志。
4. **归档**，约 13650 个入库文件，从主目录移除，tag 里都还在：
   - `artifacts/`、`ArtSource/`、`batches/`、`eng/`、`tools/vfx/`、`CHANGELOG.md`；
   - 旧阶段文档和证据。
   新增 `ARCHIVE.md` 写明怎么取回，并改写 `README.md`，讲新路线。
5. **留下**：
   - `DEV_MEMORY.md`、设计标尺、认可稿和契约；
   - design-director 和 visual-qa 两个 skill；
   - rules 60/70；
   - `research/commercial-vfx`。

## 按建议处理的待定项
| # | 项 | 建议 |
|---|---|---|
| T1 | 旧 .NET 栈（apps、src、services、tests、sln） | **整体归档**。新路线用不上；以后真要用大模型路由或 MCP 外壳，再从 tag 里取 |
| T2 | `project/` 的 882 个删除 | **提交删除，不恢复**。内容是 6/6 FAIL 的样片、画廊、22 个程序化 shader；火球的实现本来就不在里面 |
| T3 | 归档 tag 推送到 GitHub | **推**。不推的话只有本机一份。推送是对外操作，需要你同意 |
| T4 | `vfx-lab/` 整体删除 | **等 vfx-lab-assets 验收后再删**，这次只删它的 Library |
| T5 | ADR-010 | 留着，加一条"已被取代"的横幅 |
| T6 | `docs/vfx-design`、`DECISIONS.md` 留；`skills/vfx-artist`、`CODING_STANDARDS`、`calibration` | 后三个由检查窗口看一眼再定 |
| T7 | `Invoke-Unity.ps1` 等 3 个脚本 | 执行窗口用不上就归档 |

## 影响
- 主目录的入库文件从约 14500 个降到约 150 个，工作区省约 4.4 GB。
- `.git` 仍然是 397 MB，这是保留历史的代价，不建议为了缩小它去改写历史。
- 执行时要和素材执行窗口错开：不碰 `vfx-lab-assets/`；`.gitignore` 的收尾等素材执行窗口做完再动；删 Library 前要拿 `unity` 锁。

## 我的建议
选 1，全部按建议执行，包括推送 tag。
