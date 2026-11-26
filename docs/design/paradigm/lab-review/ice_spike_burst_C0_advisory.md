# Ice spike burst C0 advisory — Visual QA

Package: `ice_spike_burst_3d_C0_advisory`  
Mode: **advisory**（S0a 未校准；`captureBindingStatus=PENDING_FIRST_FORMAL_BUILD`）

## 交付

| 项 | 值 |
|---|---|
| 顶层路由 | **EVIDENCE_INVALID** |
| 门禁 | **非门禁。** `qaGateAuthority=advisory-only`。任何逐条 `pass` 都不是普通 L3 闸。这不是 `VISUAL_PASS`。不授 L4。不写质感终审。 |
| 资产改动 | **无** |

## 为何不能封口为正式报告

已跑 `python docs/skills/unity-vfx-visual-qa/scripts/validate_visual_review.py`： **invalid**（预期）。失败项：

1. `buildHash` / `captureProfileHash` = `pending:formal-build`，不符合 `sha256:` + 64 hex。候选 scene / prefab 哈希未绑；禁止发明 hex bind。
2. 路由 `EVIDENCE_INVALID` 要求每条 `perRequirement` 均为 `state=uncertain` 且 `reasonCode=EVIDENCE_INVALID`。本文件按任务保留看图三态 `pass` / `fail` / `uncertain`，且全部 `countable: false`。
3. Schema `candidateId` 只允许 `C0`–`C2`。包名 `ice_spike_burst_3d_C0_advisory` 记在 `conflicts`；JSON 字段为 `C0`。

`sealedReportHash` = `sha256:86f405ab8bc57fb73bd8b43d722fef7d189d81b24e799dcacf12a71fef7a086d`（省略该字段后的规范哈希）。它不是正式 Capture Profile 绑定，也不使本报告可封口。

契约 `contractHash` 已重算（规范 JSON，省略 `contractHash`），等于 `sha256:ca471e510a69184d0d91614c58fd24488dae591690c1595ad9a6ce2c560dc84f`。认可稿文件哈希与契约一致：`sha256:26b1de23f4859125c22bcf8b1144b0d0f8fdb6f6bc758ca20b8fc6cc028aca0a`。

证据哈希（文件 SHA-256）：

- `onPeak_bloom_off.png` — `sha256:043212daa5e40ba86bed26418790ab2ae6a707fff24e90fe7978b5ee42b149df`
- `onPeak_bloom_on.png` — `sha256:47215b180ec5cf11237b2b08f171420760f519866273a8a788ceb3dfa01ee7ea`

实际读图：认可稿 + 两张峭点静帧（1920×1080）。只有这两张。缺：launch 0–2、onPeak 5–9 序列、end 30–54、碎晶下落、strobe 三帧、`local_light` 开关接收面。未发明帧。

未判 behavioral / structural / budget / user-signoff。

## Visual 三态（advisory，不可计入）

| ID | 三态 | 帧 | 区域 |
|---|---|---|---|
| `ice.spike.silhouette.omni_anchor` | fail | 峭点 Bloom-off | 包围盒（排除最低 12%） |
| `ice.spike.silhouette.grounded` | fail | 峭点 Bloom-off | 最低 28% / 暗示地面 |
| `ice.spike.needles.scale_density` | fail | 峭点 Bloom-off | 半径 18–72% 环带 |
| `ice.spike.scatter.internal` | fail | 峭点 Bloom-off | 刺球中央 40% |
| `ice.spike.hardsoft.split` | fail | 两张峭点静帧 | 全包围盒 |
| `ice.spike.bloomoff.hard_edge` | pass | 峭点 Bloom-off | 全包围盒 |
| `ice.spike.brightness.four_steps` | fail | 两张峭点静帧 | 全包围盒 |
| `ice.spike.cartoon.steps` | pass | 峭点 Bloom-off | 两条最长可见柱 |
| `ice.spike.fog.grounded_sink` | fail | 峭点 Bloom-off | 核下贴地环 |
| `ice.spike.forbid.hemisphere_bean` | pass | 峭点 Bloom-off | 全包围盒 |
| `ice.spike.forbid.alt_a_crown` | pass | 两张峭点静帧 | 全包围盒 |
| `ice.spike.forbid.alt_c_wedge` | pass | 两张峭点静帧 | 全包围盒 |
| `ice.spike.forbid.lightning_disc` | pass | 峭点 Bloom-off | 全包围盒 |
| `ice.spike.shards.faceted_fall` | uncertain | 仅峭点静帧 | 无下落序列 |
| `ice.spike.light.no_strobe` | uncertain | 仅两张峭点 | 无 5–9 三帧 |
| `ice.spike.launch.not_peak` | uncertain | 无 | 无 launch 0–2 |
| `ice.spike.end.not_peak` | uncertain | 无 | 无 end 30–54 |
| `ice.spike.flash.hdr` | uncertain | 峭点 Bloom-off | 核 vs 中环；8-bit PNG |
| `ice.spike.anchor.length_ratio` | uncertain | 峭点 Bloom-off | 全包围盒；无长度计量 |
| `ice.spike.bbox.near_isotropic` | uncertain | 峭点 Bloom-off | 单机位；无世界比 |
| `ice.spike.bloomoff.edge_gradient` | uncertain | 峭点 Bloom-off | 硬边 vs 找不到霜裙 |
| `ice.spike.light.receiver` | uncertain | 仅 Bloom 开/关 | 无 local_light 开关对 |

上表任何 `pass` 均为 **非门禁**。

## 像素记录（不是修复单）

认可稿：一点射出的六方冰星，超长锚可数、钉地，底下一小摊裂纹霜池，核白热，晶面有内透，光针在晶隙。

Bloom-off 峭点：斜侧全向低多边形刺球，硬边还在；长度挤在中带，读不出 ≥8 根明显更长的标枪锚；整体悬在淡光盘上方，无霜池、无贴地雾；发丝线从白核 360° 射出并盖在近晶面上，读不成从晶隙穿出的棱柱针。Bloom-on 加晕，不换主体。关 Bloom 不是糊团。

`ice.spike.launch.not_peak` / `ice.spike.end.not_peak` / `ice.spike.shards.faceted_fall` / `ice.spike.light.no_strobe` 为 uncertain，是因为缺序列，不是从峭点推断了起手或收尾。
