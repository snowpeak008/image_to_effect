# Ice spike burst C1 advisory — Visual QA

Package: `ice_spike_burst_3d_C1_advisory`  
Mode: **advisory** (S0a uncalibrated; `captureBindingStatus=PENDING_FIRST_FORMAL_BUILD`)

## Delivery

| Item | Value |
|---|---|
| Top-level route | **EVIDENCE_INVALID** |
| Gate | **Non-gating.** `qaGateAuthority=advisory-only`. No per-item `pass` is an ordinary L3 gate. This is not `VISUAL_PASS`. No L4. No 质感过. |
| Assets changed | **No** |

## Why this cannot be a sealed formal report

Ran `python docs/skills/unity-vfx-visual-qa/scripts/validate_visual_review.py` on this JSON: **invalid** (expected). Validator did not flag `sealedReportHash`. Failures:

1. `buildHash` / `captureProfileHash` = `pending:formal-build` do not match `sha256:` + 64 hex. Candidate scene/prefab hashes are unbound; inventing a hex bind is forbidden.
2. Route `EVIDENCE_INVALID` requires every `perRequirement` `state=uncertain` and `reasonCode=EVIDENCE_INVALID`. This file keeps advisory visual `pass` / `fail` / `uncertain` with `countable: false`.

Schema `candidateId` allows only `C0`–`C2`. Package id `ice_spike_burst_3d_C1_advisory` is recorded in `conflicts`; the JSON field is `C1`.

`sealedReportHash` matched the canonical advisory document (field omitted). That does not make the report formally sealable.

`sealedReportHash` is the canonical hash of this advisory document with that field omitted. It is not a formal Capture Profile bind.

Contract `contractHash` was recomputed (canonical JSON, `contractHash` omitted) and matches `sha256:ca471e510a69184d0d91614c58fd24488dae591690c1595ad9a6ce2c560dc84f`. Approved plate hash matches the contract (`sha256:26b1de23f4859125c22bcf8b1144b0d0f8fdb6f6bc758ca20b8fc6cc028aca0a`). Frozen beat hash matches the contract (`sha256:7882f33df67ce914a28d87ded66e647da9d1cdbc9a7a85f52c8100da1d17e5ce`).

Evidence hashes (file SHA-256):

- `onPeak_bloom_off.png` — `sha256:84a6c3b31d696aec7b67e84869ab38a17641291d0235f5a7e9e45d46dd3c1752`
- `onPeak_bloom_on.png` — `sha256:b8424c85d210a932ddb0d98b56f7b94d13c8fcc87ad078b4d3264c7e59396020`

Plates actually read: approved + both onPeak stills (1920×1080). Only those two cliff stills exist. Missing: launch 0–2, onPeak 5–9 series, shards interval, strobe 3-frame span, end 30–54, `local_light` on/off receiver pair. Launch, end, shards motion, and strobe were not invented.

The world-up extra-long spear is cropped at `y=0` on the Bloom-off plate.

Behavioral / structural / budget / user-signoff were not judged.

## Visual three-state (advisory, not countable)

| ID | State | Frame | Region |
|---|---|---|---|
| `ice.spike.silhouette.omni_anchor` | pass | onPeak Bloom-off | effect bbox minus lowest 12% sliver |
| `ice.spike.silhouette.grounded` | pass | onPeak Bloom-off | lowest 28% ground plane |
| `ice.spike.needles.scale_density` | uncertain | onPeak Bloom-off | annular 18–72% radius |
| `ice.spike.scatter.internal` | fail | onPeak Bloom-off | central 40% of spike-ball |
| `ice.spike.hardsoft.split` | pass | both onPeak stills | full effect bbox |
| `ice.spike.bloomoff.hard_edge` | pass | onPeak Bloom-off | Bloom-off effect bbox |
| `ice.spike.brightness.four_steps` | pass | onPeak Bloom-off | full effect bbox |
| `ice.spike.cartoon.steps` | pass | onPeak Bloom-off | two longest shafts |
| `ice.spike.fog.grounded_sink` | fail | onPeak Bloom-off | ground ring below mid-ball |
| `ice.spike.forbid.hemisphere_bean` | pass | onPeak Bloom-off | whole bbox |
| `ice.spike.forbid.alt_a_crown` | pass | both onPeak stills | whole bbox |
| `ice.spike.forbid.alt_c_wedge` | pass | both onPeak stills | whole bbox |
| `ice.spike.forbid.lightning_disc` | pass | onPeak Bloom-off | whole bbox |
| `ice.spike.shards.faceted_fall` | uncertain | none | no shards / end series |
| `ice.spike.light.no_strobe` | uncertain | two onPeak stills only | same pose; no 5–9 series |
| `ice.spike.launch.not_peak` | uncertain | none | no launch 0–2 |
| `ice.spike.end.not_peak` | uncertain | none | no end 30–54 |
| `ice.spike.flash.hdr` | fail | onPeak Bloom-off | center r≈8% vs mid-annulus |
| `ice.spike.anchor.length_ratio` | pass | onPeak Bloom-off | extra-long vs medium fill |
| `ice.spike.bbox.near_isotropic` | uncertain | onPeak Bloom-off | bbox; top spear cropped |
| `ice.spike.bloomoff.edge_gradient` | pass | onPeak Bloom-off | hard silhouette vs frost skirt |
| `ice.spike.light.receiver` | uncertain | Bloom on/off only | no light-toggle receiver pair |

Any `pass` above is **non-gating**.

## Pixel notes (not a fix list)

Approved plate: jewelry hexagonal ice-star from one point, extra-long anchors, luminous inner leak, compact white core, small grounded frost burst with cracks.

Bloom-off onPeak: oblique high-side; hard faceted spike-ball plus planted extra-long spears; dense thin 360° needles; small pale frost splat; compact near-white origin. Crystal interiors are two-tone cel paint, not volume scatter. No low darker-than-core fog skirt. World-up spear cropped at the frame top. Bloom-on lifts the same subjects slightly; it does not replace the body. Hard edges remain with Bloom off.

`ice.spike.launch.not_peak`, `ice.spike.end.not_peak`, `ice.spike.shards.faceted_fall`, and `ice.spike.light.no_strobe` are uncertain because those plates / series are absent — not because a missing window was inferred from the peak still.
