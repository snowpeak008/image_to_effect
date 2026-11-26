# Lightning burst C0 advisory — Visual QA

Package: `lightning_burst_3d_C0_advisory`  
Mode: **advisory** (S0a uncalibrated; `captureBindingStatus=PENDING_FIRST_FORMAL_BUILD`)

## Delivery

| Item | Value |
|---|---|
| Top-level route | **EVIDENCE_INVALID** |
| Gate | **Non-gating.** `qaGateAuthority=advisory-only`. No per-item `pass` is an ordinary L3 gate. This is not `VISUAL_PASS`. No L4. No 质感过. |
| Assets changed | **No** |

## Why this cannot be a sealed formal report

Ran `python docs/skills/unity-vfx-visual-qa/scripts/validate_visual_review.py` on this JSON: **invalid** (expected). Failures:

1. `buildHash` / `captureProfileHash` = `pending:formal-build` do not match `sha256:` + 64 hex. Candidate scene/prefab hashes are unbound; inventing a hex bind is forbidden.
2. Route `EVIDENCE_INVALID` requires every `perRequirement` `state=uncertain` and `reasonCode=EVIDENCE_INVALID`. This file keeps advisory visual `pass` / `fail` / `uncertain` with `countable: false`.
3. Schema `candidateId` allows only `C0`–`C2`. Package id `lightning_burst_3d_C0_advisory` is recorded in `conflicts`; the JSON field is `C0`.

`sealedReportHash` matched the canonical advisory document (field omitted). That does not make the report formally sealable.

`sealedReportHash` is the canonical hash of this advisory document with that field omitted. It is not a formal Capture Profile bind.

Contract `contractHash` was recomputed (canonical JSON, `contractHash` omitted) and matches `sha256:6c94699068cf7489b9b87eabba872e313589dbc63463ecba6e1d77363896ea1a`. Approved plate hash matches the contract (`sha256:af01e8cddc652017f2e21bf751eb8a5c39ab689258bf4b58fccf4a16402c5ea5`).

Evidence hashes (file SHA-256):

- `peak_bloom_off.png` — `sha256:8c84babe4fb0aa6deda81ceccaabe1905236680b6b571211ec9b346d4f844244`
- `peak_bloom_on.png` — `sha256:f271afc76496a9f67371b37ba3bf4dac3deea78f7027ec266a6d283f83513e95`

Plates actually read: approved + both peak stills (1920×1080). Only those two cliff stills exist. Missing: impact series 4–7, strobe 4–9, expansion 10–20, end 30–54, `local_light` on/off receiver pair. End was not invented.

Behavioral / structural / budget / user-signoff were not judged.

## Visual three-state (advisory, not countable)

| ID | State | Frame | Region |
|---|---|---|---|
| `lb.silhouette.grounded_disc` | fail | peak Bloom-off | whole disc / interior / core |
| `lb.core.no_solid_orb` | fail | peak Bloom-off | central circular core |
| `lb.arcs.ground_fork` | pass | peak Bloom-off | ground band, hoop plane |
| `lb.ring.thin_ellipse` | pass | peak Bloom-off | thin elliptical hoop |
| `lb.bloomoff.hard_filaments` | pass | peak Bloom-off | whole effect bbox |
| `lb.light.strobe_visible` | uncertain | two peak stills only | core + receiver; no 4–9 series |
| `lb.veil.under_disc` | fail | peak Bloom-off | interior and outside hoop |
| `lb.sparks.restraint` | uncertain | peak only | no expansion 10–20 |
| `lb.forbid.alt_a` | pass | both peak stills | whole bbox |
| `lb.forbid.alt_c` | pass | both peak stills | whole bbox |
| `lb.forbid.ice_cluster` | pass | peak Bloom-off | whole bbox |
| `lb.end.not_peak` | uncertain | none | no end 30–54 |
| `lb.flash.hdr` | uncertain | peak Bloom-off | core vs interior; 8-bit PNG |
| `lb.bbox.wide_flat` | uncertain | peak Bloom-off | disc bbox; no world measure |
| `lb.bloomoff.filament_gradient` | uncertain | peak Bloom-off | hard edges vs missing skirt |
| `lb.light.receiver` | uncertain | Bloom on/off only | no light-toggle receiver pair |

Any `pass` above is **non-gating**.

## Pixel notes (not a fix list)

Approved plate: crack-seated white flash, dense ground Lichtenberg, thin closed hoop, dark cyan-blue filled skirt.

Bloom-off peak: elevated side view; thin closed hoop; sparse planar jagged forks; circular white core with no visible crack seat; interior near-black, no readable veil larger than the ring. Bloom-on adds glow around the same subjects; it does not replace the body. Hard filaments remain with Bloom off.

`lb.light.strobe_visible` and `lb.end.not_peak` are uncertain because the sequence / end plates are absent — not because an end was inferred.
