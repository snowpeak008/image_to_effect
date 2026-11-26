# 仓库清理硬数据（管理者代跑，2026-11-10，只读命令）

规划窗口要的 (1)~(5)。注：执行窗口已在 .gitignore 末尾追加 `/vfx-lab/` `/vfx-lab-assets/` `/_asset_inbox/`，所以 vfx-lab 现在全算 ignored。

## (1)(2) 顶层目录
| 目录 | 文件数 | MB | 跟踪 | 未跟踪 | ignored | 最后提交 |
|---|---|---|---|---|---|---|
| .claude | 1 | 1 | 0 | 0 | 1 | — |
| .codex_tmp | 3799 | 1424 | 0 | 0 | 3799 | —（内容：UnityCBMCrashes、VBCSCompiler、W15NextCandidate.*.dll/pdb、VFXComposer.Runtime.dll 等编译/崩溃临时物） |
| .ffpane | 10 | 1 | 0 | 10 | 0 | —（工作台协作记录，保留） |
| .workbench | 4 | 1 | 0 | 4 | 0 | — |
| ArtSource | 24 | 6 | 24 | 0 | 0 | 2026-08-28 038d1b0e chore: establish phase2 delivery baseline |
| _asset_inbox | 0 | 0 | 0 | 0 | 0 | —（新建的素材下载目录，保留） |
| apps | 1217 | 298 | 167 | 0 | 1050 | 2026-09-06 674ea539 feat(T2c-D): 旧范式资产全清… |
| artifacts | 11905 | 268 | 11905 | 0 | 0 | 2026-08-28 038d1b0e phase2 delivery baseline |
| batches | 16 | 1 | 16 | 0 | 0 | 2026-09-06 674ea539 |
| docs | 1229 | 39 | 1194 | 35 | 0 | 2026-09-08 d97ff804 docs(memory): 交接快照——火球契约销号完成… |
| eng | 10 | 1 | 10 | 0 | 0 | 2026-08-30 9c5e5ace feat(D4): dependencyHash 移出入库清单 |
| research | 13 | 1 | 0 | 13 | 0 | — |
| services | 595 | 24 | 99 | 0 | 496 | 2026-08-29 a6ee7253 chore(O3): fix baseline package lock drift |
| src | 1272 | 44 | 281 | 0 | 991 | 2026-09-06 674ea539 |
| test-results | 8 | 1 | 0 | 0 | 8 | — |
| tests | 455 | 145 | 12 | 0 | 443 | 2026-08-31 f615c6e1 test(F7a): XAML 索引器绑定… |
| tools | 30 | 1 | 30 | 0 | 0 | 2026-08-29 2e057923 feat(F2): Unity batchmode 受限构建入口 |
| vfx-lab | 16676 | 2322 | 0 | 0 | 16676 | —（其中 Library 2156 MB） |
| vfx-lab-assets | 1324 | 165 | 0 | 0 | 1324 | —（执行窗口正在用，**不在清理范围**） |
| project | 0（工作区已删） | 0 | 882（HEAD） | — | — | 见 (3) |

顶层文件：CHANGELOG.md、Directory.Build.props、Directory.Packages.props、NuGet.config、README.md、VFXComposer.sln、global.json。
apps/src/services/tests 的 ignored 大头推测是 bin/obj 构建产物（未逐个核对）。

## (3) git status 汇总
| 状态 | 顶层 | 数量 |
|---|---|---|
| D | project | 882 |
| ?? | docs | 24 |
| M | docs | 3 |
| M | .gitignore | 1 |
| ?? | research / .workbench / .ffpane | 各 1（目录） |

project/ 删除按子目录：
| 子目录 | 删除数 |
|---|---|
| project/Assets/VFX | 555 |
| project/Packages/com.vfxcomposer.unity | 285 |
| project/Assets/Settings | 6 |
| project/ProjectSettings/* | 约 30（全套设置文件） |
| project/Packages/manifest.json、packages-lock.json | 2 |
| 其他（InitTestScene*.unity、W15NewArchetypeAuthoring.dll 等） | 少量 |

## (4) 第三方素材历史扫描
- 历史上 `project/Assets` 下二级目录只出现过 `VFX`（5418 次文件变更）和 `Settings`（6 次）。
- 关键词 Hun0 / Vefects / Hovl / JMO / CartoonFX / Gabriel / Synty / POLYGON / Kenney / ParticlePack / TextMesh Pro / Plugins / Brackeys / Effekseer：**历史中均未出现**。
- `nova` 有命中，但都是自产特效名（如 `fire_nova_burst_3d`、`emp_nova_impact_2d`），不是 NOVA shader 包。
- **结论：git 历史里没有提交过 Asset Store 或第三方素材，公开仓库在 EULA 上是干净的。** 第三方包（Hun0FX、Vefects、NOVA）只在未入库的 vfx-lab/ 里，现在已被 ignore。

## (5) .git
- `.git` 397 MB；size-pack 329.09 MiB，in-pack 23825，loose 451（22.40 MiB），garbage 2 个 tmp_obj（141 字节）。
- remote：origin https://github.com/snowpeak008/image_to_effect.git
- tag：`phase2-delivery-baseline-20260828`
