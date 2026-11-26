# 仓库清理盘点方案（只读盘点结果，2026-11-10）

规划窗口出。数据来源：管理者代跑的硬数据 `.ffpane/briefs/research-repo-inventory-result.md`，加上本窗口用 Glob/Grep/Read 读的目录结构和引用关系，还有 `research/dirty-test/INVENTORY.md`、`VERDICT.md`（2026-09-15 独立脏测试，结论是旧路线产物总裁定 FAIL）。
**本方案没有删、移、改任何文件，也没做任何 git 写操作。** 标「估」的数是推算的，执行前按第 0 步的命令核实。

---

## 目标
- 主目录只留新路线（现成素材二次开发）用得上的东西，加上有价值的经验沉淀。
- 旧路线（VFX Composer：.NET 桌面端 + Broker + UnityWorker + Recipe 编译器 + 程序化特效 + 禁 flipbook）整体打 tag 封存，然后从主目录删掉，要用时随时能从 tag 取回。
- 本地垃圾（编译临时物、bin/obj、Unity Library、日志）直接删掉，可以省大约 4 GB。

## 范围
仓库根下所有顶层目录和顶层文件。

## 不在范围内
- `vfx-lab-assets/`：执行窗口正在用。
- `.gitignore`：执行窗口刚改过，本方案不动它。第 6 步只提了一个后续建议。
- 改写 git 历史：没有必要，原因见第 3 节。
- `_asset_inbox/`、`.ffpane/`：保留。

---

## 1. 总表

类别：**留** / **归档**（先打 tag，再从主目录删掉）/ **删** / **待定**（等 Tony 定）。
「git」列：T = 已入库，I = 被 ignore，U = 未跟踪，D = 删了没提交，M = 改了没提交。

| 路径 | 是什么 | 文件数 / 体积 | git | 最后提交 | 被谁引用 | 类别 | 理由 |
|---|---|---|---|---|---|---|---|
| `.codex_tmp/` | 编译和崩溃临时物：UnityCBMCrashes、VBCSCompiler、W15NextCandidate*.dll/pdb、VFXComposer.Runtime.dll | 3799 / 1424 MB | I | — | 无 | **删** | 纯临时物，已被 ignore，没有保留价值 |
| `apps/**/bin,obj`、`src/**/bin,obj`、`services/**/bin,obj`、`tests/**/bin,obj`（含 TestResults） | .NET 构建产物 | 1050+991+496+443 = 2980 / 约 500 MB（估） | I | — | 无 | **删** | 能重新生成。如果第 2 节决定旧 .NET 栈整体归档，这些会跟着目录一起消失 |
| `test-results/` | vfx-lab 编译和构建日志 7 份以上 | 8 / <1 MB | I | — | 无 | **删** | 日志 |
| `research/unity-lab-create.log`、`research/unity-lab-urp-resolve.log` | 建 vfx-lab 时的日志 | 2 / <1 MB | U | — | 无 | **删** | 日志 |
| `vfx-lab/Library/` | Unity 缓存 | 约 15000（估）/ 2156 MB | I | — | 无 | **删** | 能重新生成。前提：当时没有 Unity 进程打开 vfx-lab，删前先拿 `unity` 锁 |
| `vfx-lab/`（Library 以外） | 旧沙盒，有 Hun0FX、Vefects、NOVA 三个包和旧的 README 限制 | 约 1600（估）/ 约 166 MB | I | — | 执行任务说明（复制的源头） | **待定** | `vfx-lab-assets` 验收通过后，它就是重复的副本。里面的 Asset Store 包可以从 `%APPDATA%\Unity\Asset Store-5.x` 缓存重新导入。建议等 SUMMARY 交付后整体删掉 |
| `.git/` | 仓库本体 | 397 MB | — | — | — | **留** | 只有 2 个 tmp_obj 垃圾（141 字节）。可选做一次 `git gc`。本次清理不会让 .git 变小（见风险 R3） |
| `.ffpane/` | 工作台协作记录 | 10 | U | — | — | **留** | — |
| `.workbench/` | 工作台索引：project.json + index.sqlite | 4 | U | — | — | **留** | 建议以后加进 ignore（见第 6 步） |
| `.claude/` | 本地设置 | 1 | I | — | — | **留** | — |
| `_asset_inbox/` | 素材下载目录 | 0 | I | — | — | **留** | — |
| `research/commercial-vfx/` | 商业特效管线、Unity 技法、质量标尺、来源调研（5 份 md） | 5 | U | — | — | **留** | 新路线直接用得上。**没入库，必须先提交** |
| `research/dirty-test/` | 独立脏测试：INVENTORY / VERDICT / FAILURE_MODES / GATES_VS_PIXELS | 4 | U | — | — | **留** | 核心教训：「门禁绿不等于好看」。**没入库，必须先提交** |
| `research/unity-lab-setup.md` | 沙盒搭建记录 | 1 | U | — | — | **留** | 搭工程时有参考价值 |
| `docs/plans/DEV_MEMORY.md` | 开发记忆和交接快照 | 1 | M | d97ff804 09-08 | — | **留** | 任务说明点名要留。**改动没提交，先提交** |
| `docs/design/references/`（1~10.png + REFERENCE_ANALYSIS.md） | 商业质感标尺和六条质量准则 | 11 | T | — | VERDICT、契约 | **留** | 新路线对稿照样用这套标尺。注意 VERDICT 发现 7.png 和 9.png 的分组写反了，以后顺手改 |
| `docs/design/concepts/`（三张认可稿、备选稿、DESIGN/BEAT/CONTRACT_DECISIONS、三份 contract.json、VFX_NOT_PROPS、FIRE_HEAD_FROM_REFS 等） | 火球、冰刺、雷电的认可稿和设计契约 | 约 29 | T/M | d97ff804 | DEV_MEMORY | **留** | 认可稿是目标图；契约里有教训（如 no_opaque_flame）。`fireball_projectile_contract.json` 改动没提交。契约里的 prefab 路径指向 `project/`，已经悬空，保留时要标注 |
| `docs/skills/unity-vfx-design-director/`、`docs/skills/unity-vfx-visual-qa/` | 契约先行和独立 QA 的规程（含 schema、cheat-patterns） | 约 30 | T | — | DEV_MEMORY（cdc526b5 裁定） | **留** | 用户裁定的流程：契约先行加独立 QA。和路线无关，照样适用。`calibration/` 下的 s0a schema 属于旧机器门禁，可以跟着归档（**待定**，小） |
| `docs/skills/vfx-artist/` | 美术 skill | 1 | T | — | — | **待定** | 没细读，看它是否假定程序化路线 |
| `docs/rules/60_ENGINEERING_LESSONS.md`、`70_ITERATION_EVIDENCE_AND_LEARNING.md` | 工程教训、迭代证据纪律 | 2 | T | — | — | **留** | 经验沉淀 |
| `docs/rules/ADR-010_CONTENT_PARADIGM.md` | 旧内容范式宪法：禁序列帧，禁出图当主体 | 1 | T | — | VERDICT | **待定**（建议留，加「已被素材路线取代」横幅） | 商业标尺那部分仍然有效，但「禁 flipbook / 禁贴图主体」已被新路线推翻。直接留着会误导以后的窗口 |
| `docs/rules/` 其余（00/10/20/25/30/40/50、ADR-001~009、README） | 旧 .NET 栈和 Recipe 体系的规则和架构决策 | 约 18 | T/M（README M） | — | 旧代码、旧文档 | **归档** | 规则围绕 Broker/Worker/Recipe/Atlas 写的，新路线用不上。`rules/README.md` 改动没提交，先提交再归档 |
| `docs/DECISIONS.md` | 决策日志 | 1 | T | — | — | **待定**（建议留） | 没细读。决策日志一般要留着做历史 |
| `docs/` 顶层 5 份计划（PROJECT_PLAN、DESIGN_PLAN、EXECUTION_PLAN、DEVELOPMENT_PLAN、PROJECT_ARCHITECTURE_AND_DEVELOPMENT） | 旧路线总计划 | 5 | T | — | README | **归档** | — |
| `docs/plans/` 其余（WORKTREE_RETIREMENT、SESSION_LOG_08-29、BASELINE_REPORT、UNITY_TEST_TRIAGE、CODING_STANDARDS、PROJECT_UNDERSTANDING、OPTIMIZATION_MASTER_PLAN） | 旧阶段计划和日志 | 7 | T | — | — | **归档**（CODING_STANDARDS 待定） | — |
| `docs/stage-notes/`（S3~S15、W1~W24 报告、*_SOURCE_MANIFEST.sha256、s12a~s15 证据帧、rejected-runs/frame_*.png） | 旧阶段报告和被否决的截帧 | 估 600 以上 / 估 25 MB 以上 | T | — | 互相引用、artifacts | **归档** | 旧路线过程记录，帧都是被否决的 |
| `docs/spike-notes/`、`docs/slash/`、`docs/allwork/`、`docs/ai-workflow/`（含 evidence/cohort-*）、`docs/release/`、`docs/standards/`、`docs/schemas/`、`docs/vfx-reviews/`、`docs/vfx-status/`、`docs/vfx-migration/`、`docs/vfx-calibration/`、`docs/vfx-traces/`、`docs/vfx-contracts/`、`docs/s5-evidence/`、`docs/s7-evidence/`、`docs/s10-evidence/` | 旧路线的 spike、能力矩阵、Recipe/Patch 写作、发布、机器门禁、截帧证据 | 估 500 以上 | T | — | 旧代码和文档互相引用 | **归档** | — |
| `docs/vfx-design/`（catalogs、templates、reports） | 语义模式库、载体矩阵、错误替换目录、报告模板 | 9 | T | — | design-director skill | **待定**（建议留） | 设计语言类内容，素材路线做「换零件」时可能用得上。需要 Tony 或设计角色看一眼 |
| `docs/design/paradigm/`（T2A/T2B/T2C 报告、Recipe v2 schema、TECH_FAMILY_SPEC、GALLERY_SPEC、GATE_PREDICATE_LEDGER、t2c-review 联络图） | 旧程序化范式的实现规格和产物 | 约 20 | T | — | VERDICT | **归档** | VERDICT 判了 FAIL。联络图是 VERDICT 的证据，归档后从 tag 还能看 |
| docs 下 24 个未跟踪项 | 具体是哪些没逐个列出 | 24 | U | — | — | **先提交，再按上面各行分类** | **没入库，删了就找不回来**。执行第 0 步要先列出来 |
| `artifacts/`（vfx-calibration/s0a-*、vfx-evidence/w24-*） | W24/S0A 机器门禁证据：ledger、seal、receipt、XML、log | 11905 / 268 MB | T | 038d1b0e 08-28 | 只有旧 docs 和 tools/vfx 测试引用 | **归档** | README 写明是「machine-only evidence」，不构成视觉通过 |
| `ArtSource/VFX/Frost/` | 冰霜贴图、材质、AI 原图、atlas 布局 | 24 / 6 MB | T | 038d1b0e 08-28 | 只有 layout.json 指向已删的 `project/` 路径 | **归档** | VERDICT D 节判为「旧范式化石」，质量不达标，不值得当素材 |
| `batches/`（manifest、recipes/preset_*.json） | 旧 Recipe 批量编译输入 | 16 / <1 MB | T | 674ea539 09-06 | .NET Batch.Core | **归档** | 只有旧编译器能用 |
| `apps/`（Desktop、Cli、Mcp、BuildHost 各带 Tests） | 旧 .NET 应用 | 167 个入库源文件 | T | 674ea539 09-06 | VFXComposer.sln | **待定**（建议归档） | 见第 2 节 |
| `src/`（Protocol、AI.Contracts、AI.Providers、Client、Jobs、Batch.Core 和对应 Tests） | 旧 .NET 库 | 281 | T | 674ea539 | sln | **待定**（建议归档） | 见第 2 节 |
| `services/`（Broker、Broker.ServiceHost、UnityWorker、HandleProbe 和对应 Tests） | 旧 Broker 和 Unity Worker 服务 | 99 | T | a6ee7253 08-29 | sln | **待定**（建议归档） | UnityWorker 依赖已删的 `project/Packages/com.vfxcomposer.unity`，单独留着也跑不起来 |
| `tests/`（LocalE2E、AiLocalE2E） | 旧端到端测试 | 12 | T | f615c6e1 08-31 | sln | **待定**（建议归档） | 和上面一起 |
| `eng/`（approved-packages、phase2 gate、offline restore 等脚本） | 旧 .NET 交付和门禁脚本 | 10 | T | 9c5e5ace 08-30 | `run-phase2-gate.ps1` 等引用 `project/` | **归档** | — |
| `tools/vfx/`（s0a/s15/w24 metrics Python 和测试） | 旧机器门禁的度量脚本 | 约 24 | T | 2e057923 08-29 | artifacts、docs schema | **归档** | VERDICT 认定这些指标不能当验收依据 |
| `tools/Invoke-Unity.ps1`、`compile-check.bat`、`run-tests.bat` | Unity batchmode 包装：Compile、EditMode、PlayMode、NUnit 结果校验 | 3 | T | 2e057923 | eng 脚本 | **待定**（建议留，改成能指向 vfx-lab-assets） | 跑 vfx-lab-assets 的 batchmode 时可能有用，但目前写死了 `project/` 的逻辑，要看执行窗口用不用 |
| `tools/audit-gitignore.bat`、`tools/Test-GitIgnore.ps1` | .gitignore 审计 | 2 | T | — | .gitignore 注释 | **留**（要更新） | `Test-GitIgnore.ps1` 里有 10 处 `project/` 断言，`project/` 删了以后要改，否则会报错 |
| `tools/Regenerate-W24StatusFreeze.ps1` | 旧 W24 状态冻结 | 1 | T | — | — | **归档** | — |
| 顶层 `VFXComposer.sln`、`Directory.Build.props`、`Directory.Packages.props`、`NuGet.config`、`global.json` | .NET 解决方案和构建配置 | 5 | T | — | — | 跟随第 2 节（建议**归档**） | — |
| 顶层 `CHANGELOG.md` | 旧版本日志 | 1 | T | — | — | **归档** | — |
| 顶层 `README.md` | 描述的是 VFX Composer 旧系统 | 1 | T | — | — | **留，但要改写** | 改成新路线说明，并指向 `ARCHIVE.md` 和 `vfx-lab-assets` |
| `project/`（工作区已整树删除） | 原主 Unity 工程 | HEAD 里 882 个 | D | — | eng、tools、docs 契约、Desktop.Tests、ArtSource layout | **提交删除**（建议，待 Tony 确认） | 见第 4 节 |

---

## 2. 最大的待定项：旧 .NET 栈（apps、src、services、tests、eng、batches、sln 和 props）

- **是什么**：VFX Composer 桌面端、CLI、MCP、Broker、UnityWorker、AI Provider 路由、Recipe/Patch 编译器。设计思路是让 AI 只生成受限的 Recipe，再由编译器生成 Unity 资产，也就是旧路线的主体。
- **新路线还用不用得上**：素材路线的核心是 `vfx-lab-assets/Assets/Editor/VfxParamTool`（Unity 内导出、回写参数 JSON）。它不经过 Broker、Worker、Recipe，所以旧栈整体用不上。可能有复用价值的零件：
  - `src/VFXComposer.AI.Providers`：大模型双通道路由（ADR-006）；
  - `apps/VFXComposer.Mcp`：MCP 外壳。
  这两样如果以后需要「大模型改 JSON」的自动化入口，可以从 tag 里挑出来，不必留在主目录。
- **能不能单独运行**：UnityWorker 和 LocalE2E 依赖已经删掉的 `project/` 和 `com.vfxcomposer.unity`。`project/` 删除提交后，这一栈的端到端功能就不完整了。
- **建议**：整体归档，打 tag 后删除，在 `ARCHIVE.md` 里写清楚怎么取回。
- **另一种做法**：代码留着，只删 bin/obj。缺点是主目录继续被旧架构占着，以后的窗口容易误用。

## 3. 第三方素材和 EULA（只报告，不改历史）
- 查了 HEAD 和全部历史：`project/Assets` 下二级目录只出现过 `VFX` 和 `Settings`。
- Hun0、Vefects、Hovl、JMO、CartoonFX、Synty、POLYGON、Kenney、ParticlePack、TextMesh Pro、Plugins、Brackeys、Effekseer 这些关键词在历史中都没出现过。`nova` 的命中都是自己做的特效名。
- **结论：公开仓库在 EULA 上是干净的，不需要改写历史。**
- 第三方包只在 `vfx-lab/` 和 `vfx-lab-assets/` 里，这两个目录现在都被 ignore 了。
- 残留风险：`.gitignore` 第 72~80 行的旧注释还写着 vfx-lab 的「Assets、Packages、ProjectSettings 都可以入库」，和末尾新加的 `/vfx-lab/` 矛盾。规则本身是生效的，但注释会误导人，以后清理时删掉那段注释和第 74~77 行的旧规则。

## 4. `project/` 那 882 个删除

### 里面是什么（按 HEAD）
| 内容 | 数量 |
|---|---|
| `Assets/VFX`：Generated 里 18 个 T2c 样片 `__PM.prefab`（2D 和 3D 各 9 个，原型是 shield、chain_link、dissolve_out，元素是冰、雷、毒），配套材质和网格；画廊 `VFXGallery_2D/3D.unity` 和 GalleryPages；22 个 `VFX_*.shader`、`VfxCommon.hlsl`、`VfxStyleStage.hlsl`；元素和风格预设 | 555 |
| `Packages/com.vfxcomposer.unity`：旧栈的 Unity 端，包括编译器、Worker 接入、截帧工具 | 285 |
| ProjectSettings 全套 | 约 30 |
| `Settings/`：URP2D、Renderer2D 等 | 6 |
| manifest.json 和 packages-lock.json | 2 |
| 其他：`InitTestScene*.unity` 两个、`W15NewArchetypeAuthoring.dll` 等 | 少量 |

### 新路线还需不需要
- 样片 VERDICT 判了 6/6 FAIL，用户也裁定过「不合格」「新手自嗨」，不需要。
- 火球认可稿的工程实现（`projectile_linear_fire_cartoon__PM.prefab`）**不在 HEAD 里**，只在已经消失的 `D:\wt\i2s-solo`，恢复了也找不回来。
- `vfx-lab-assets` 有自己的 ProjectSettings 和 URP 设置，不依赖 `project/` 的。
- 22 个手写 shader 属于程序化路线。素材路线用素材包自带的 shader，加 NOVA。

### 建议：提交删除，不恢复
- 前提一：先打归档 tag，见第 5 节第 1 步。
- 前提二：Tony 确认删除是有意的。
- 以后真要哪个文件（比如某个 hlsl），用 `git show <tag>:project/...` 取单个文件，不用整体恢复。

### 什么情况下该部分恢复
如果 Tony 想留一份「旧工程能打开」的现场，可以从 tag 检出到仓库外的目录（比如 `D:\archive\image_to_smart_old`）。不要恢复回主目录。

---

## 5. 执行清单（交给执行窗口照做，按顺序）

### 第 0 步：核实（只读）
1. 列出未跟踪文件，要逐个看见：
   ```
   git status --porcelain=v1 -uall | grep '^??'
   ```
   重点是 docs 下那 24 个，和 research 下的 13 个。
2. 核对 docs 各子目录的体积：
   ```
   git ls-files docs | awk -F/ '{print $2}' | sort | uniq -c
   du -sh docs/*/
   ```
3. 核对 bin/obj 的体积：
   ```
   du -sh apps/*/bin apps/*/obj src/*/bin src/*/obj services/*/bin services/*/obj tests/*/bin tests/*/obj 2>/dev/null
   ```
4. 核对 vfx-lab/Library 的文件数：
   ```
   find vfx-lab/Library -type f | wc -l
   ```
5. 确认没有 Unity 进程打开 vfx-lab：
   ```
   tasklist | findstr /i Unity
   ```
   同时用 `ffpane_lock list` 看 `unity` 锁有没有人占。

### 第 1 步：把有价值的未提交内容先入库（需要 Tony 同意 git 写操作）
- 提交：`docs/plans/DEV_MEMORY.md`、`docs/design/concepts/fireball_projectile_contract.json`、`docs/rules/README.md` 的改动；第 0 步列出的 docs 未跟踪文件里属于「留」或「归档」的；`research/commercial-vfx/`、`research/dirty-test/`、`research/unity-lab-setup.md`。
- `.gitignore` 的改动由执行窗口自己提交。
- **这一步不提交 `project/` 的删除。**

### 第 2 步：打归档 tag
```
git tag -a archive/old-route-20261110 -m "旧路线（VFX Composer 程序化/Recipe）封存；含 project/ 完整 Unity 工程"
```
- 打在第 1 步之后、任何删除之前的那个提交上。这样 tag 里同时有完整的 `project/`（HEAD 里还在）和最新文档。
- **推送到远端是对外操作，必须 Tony 确认**：`git push origin archive/old-route-20261110`。
- 不推的话，tag 只在本机，硬盘坏了就没了。

### 第 3 步：删（ignore 和未跟踪的垃圾，git 里找不回来，但都没有价值）
- `.codex_tmp/`（整个目录）
- `test-results/`（整个目录）
- `research/unity-lab-create.log`、`research/unity-lab-urp-resolve.log`
- `apps|src|services|tests/**/bin/`、`**/obj/`、`**/TestResults/`。如果第 4 步要整体归档旧栈，这一项可以省掉，直接删目录
- `vfx-lab/Library/`：先拿 `unity` 锁，确认没有 Unity 进程，删完放锁
- 可选：`git gc --prune=now`，清掉 tmp_obj 和 451 个 loose 对象

### 第 4 步：归档（tag 之后 `git rm -r`，一次提交，提交说明里写上 tag 名）
- `project/`：提交这 882 个删除，用 `git add -A project`
- `artifacts/`、`ArtSource/`、`batches/`、`eng/`
- `tools/vfx/`、`tools/Regenerate-W24StatusFreeze.ps1`
- `CHANGELOG.md`
- docs 归档项：
  - 顶层 5 份计划
  - `docs/plans/` 除 DEV_MEMORY 外的几份
  - `docs/rules/` 除 60、70、ADR-010 外的
  - `stage-notes`、`spike-notes`、`slash`、`allwork`、`ai-workflow`、`release`、`standards`、`schemas`
  - `vfx-reviews`、`vfx-status`、`vfx-migration`、`vfx-calibration`、`vfx-traces`、`vfx-contracts`
  - `s5-evidence`、`s7-evidence`、`s10-evidence`
  - `design/paradigm`
- 如果 Tony 同意第 2 节的建议，再加：`apps/`、`src/`、`services/`、`tests/`、`VFXComposer.sln`、`Directory.Build.props`、`Directory.Packages.props`、`NuGet.config`、`global.json`
- 同一次提交里**新增** `ARCHIVE.md`：列出归档了哪些路径、tag 名，以及取回方法 `git show archive/old-route-20261110:<path>` 或 `git worktree add ../old archive/old-route-20261110`
- 同一次提交里改写 `README.md`，讲新路线

### 第 5 步：等 Tony 定的项（拍板前不动）
| # | 项 | 建议 |
|---|---|---|
| T1 | 旧 .NET 栈整体归档，还是只删 bin/obj | 整体归档 |
| T2 | `project/` 的删除是不是有意的，同意提交删除吗 | 同意 |
| T3 | 归档 tag 是否推送到 GitHub 远端 | 推（不推只有本机一份） |
| T4 | `vfx-lab/` 在 vfx-lab-assets 验收后是否整体删除 | 删（Library 先删） |
| T5 | ADR-010 留着加横幅，还是归档 | 留，加横幅 |
| T6 | `docs/vfx-design/`、`docs/DECISIONS.md`、`docs/skills/vfx-artist/`、`docs/plans/CODING_STANDARDS.md`、visual-qa 下的 `calibration/` | 前两个留，后三个请 Tony 或设计角色看一眼 |
| T7 | `tools/Invoke-Unity.ps1`、`compile-check.bat`、`run-tests.bat` | 问执行窗口用不用；不用就归档 |

### 第 6 步：清理后的收尾
- `tools/Test-GitIgnore.ps1` 里关于 `project/` 的断言要更新或删掉。
- `.gitignore` 里 `/project/...` 那一大段、第 72~80 行的旧 vfx-lab 注释和规则可以删掉，再加 `/.workbench/`。等执行窗口用完 `.gitignore` 后再做。
- 留下的契约 json（如 `fireball_projectile_contract.json`）里引用 `project/` 的 prefab 路径要标注「已归档」。

---

## 6. 能省多少

| 项 | 文件数 | 工作区体积 | 能不能从 git 找回 |
|---|---|---|---|
| `.codex_tmp` | 3799 | 1424 MB | 不能（也不需要） |
| bin/obj/TestResults | 约 2980 | 约 500 MB（估） | 不能（重新编译就有） |
| `vfx-lab/Library` | 约 15000（估） | 2156 MB | 不能（Unity 打开时重新生成） |
| `test-results` 加 research 下的两个日志 | 10 | <1 MB | 不能 |
| **删，小计** | **约 21800** | **约 4.1 GB** | — |
| artifacts | 11905 | 268 MB | 能，从 tag |
| docs 归档部分 | 约 1100（估） | 约 35 MB（估） | 能，从 tag |
| ArtSource、batches、eng、tools/vfx | 约 75 | 约 7 MB | 能，从 tag |
| 旧 .NET 栈源码（T1 同意时） | 约 570 | 约 10 MB（估） | 能，从 tag |
| `project/` 删除提交 | 882（工作区已经是 0） | 0 | 能，从 tag |
| **归档，小计** | **约 13650 个入库文件** | **约 320 MB** | — |
| `vfx-lab` 其余部分（T4 同意时） | 约 1600 | 约 166 MB | 不能。素材包从 Asset Store 缓存重新导入 |

- 清理后主目录入库文件大约从 14500 降到 150 左右：docs 留下的部分、research、tools 少量、README、ARCHIVE。
- 工作区磁盘大约省 **4.4 GB**。
- **`.git` 仍然是 397 MB。** 归档文件的历史还在 pack 里，这是 tag 能取回的代价。要缩小只能改写历史（filter-repo），会破坏 tag，所有克隆都要重拉。不建议做。

---

## 7. 风险提示
- **R1 未跟踪文件删了找不回来**：
  - `research/` 全部 13 个；
  - docs 下 24 个未跟踪项；
  - `.ffpane/`、`.workbench/`；
  - `vfx-lab/` 整个目录（ignore 了，里面有 Tony 导入的素材和可能的手工改动）。
  第 1 步必须先提交 research 和 docs。`vfx-lab/` 除了 Library，在 T4 拍板前不要碰。
- **R2 tag 只在本机**：不推送的话，硬盘坏了 tag 就丢了。推送是对外操作，要 Tony 确认（T3）。
- **R3 体积预期**：清理不会让 .git 变小，见第 6 节。
- **R4 悬空引用**：
  - 契约 json、`Test-GitIgnore.ps1`、eng 脚本、`Desktop.Tests/UserModeProjectSelectionTests.cs`、`Cli.Tests/BuildCommandLineParityTests.cs` 都引用 `project/`；
  - 旧栈不归档的话，这些测试会失败；
  - 归档以后只剩契约 json 和 Test-GitIgnore 要处理（第 6 步）。
- **R5 并发**：
  - 执行窗口正在用 `vfx-lab-assets`，并改过 `.gitignore`；
  - 删 `vfx-lab/Library` 和做任何 git 提交前，要和执行窗口错开，并拿 `unity` 锁；
  - 第 1 步的提交不要把 `vfx-lab-assets/` 带进去。它已经被 ignore 了，但要再确认一次。
- **R6 本方案没核实的地方**：
  - docs 24 个未跟踪项具体是什么；
  - 各 docs 子目录的准确体积；
  - bin/obj 的准确体积；
  - `docs/skills/vfx-artist` 和 `docs/vfx-design` 的内容有没有绑死旧路线。
  第 0 步核实后，如果和本表不符，以核实结果为准，执行窗口按同样的分类规则归类。

## 验收标准（给执行窗口）
1. 第 0 步的输出存档在执行报告里。
2. 第 2 步打 tag 后，`git show archive/old-route-20261110:project/Packages/manifest.json` 能读出内容。
3. 清理后 `git status` 是干净的。主目录顶层只剩：`.ffpane`、`.workbench`、`.claude`、`_asset_inbox`、`docs`（只留「留」类）、`research`、`tools`（少量）、`vfx-lab-assets`、`README.md`、`ARCHIVE.md`、`.gitignore`，加上 T1、T4 决定保留的部分。
4. `ARCHIVE.md` 列出的每一条路径都能用 `git show <tag>:<path>` 读到。
5. `tools/audit-gitignore.bat` 不报错，或者已经按第 6 步更新。
