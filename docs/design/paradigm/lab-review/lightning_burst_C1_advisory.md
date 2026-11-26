# Lightning burst C1 advisory — Visual QA

Package: `lightning_burst_3d_C1_advisory`  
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
3. Schema `candidateId` allows only `C0`–`C2`. Package id `lightning_burst_3d_C1_advisory` is recorded in `conflicts`; the JSON field is `C1`.

`sealedReportHash` is the canonical hash of this advisory document with that field omitted. It is not a formal Capture Profile bind.

Contract `contractHash` was recomputed (canonical JSON, `contractHash` omitted) and matches `sha256:6c94699068cf7489b9b87eabba872e313589dbc63463ecba6e1d77363896ea1a`. Approved plate hash matches the contract (`sha256:af01e8cddc652017f2e21bf751eb8a5c39ab689258bf4b58fccf4a16402c5ea5`). Frozen beat hash matches the contract (`sha256:0e690c3d55e92618335650940c8774bac4216e73f3ee132e93513bd5d0ab9974`).

Evidence hashes (file SHA-256 of this candidate's peak stills):

- `peak_bloom_off.png` — `sha256:e8abdbac7fd087c3bc5ed4d0bb29df4e9e62ca715072a01ae54b020ef1037efa`
- `peak_bloom_on.png` — `sha256:2533ee35d34fc90e1f43bab08df027c7df131571b9260fa79becdbf63ab65262`

Plates actually read: approved + both peak stills (1920×1080). Only those two cliff stills exist. Missing: impact series 4–7, strobe 4–9, expansion 10–20, end 30–54, `local_light` on/off receiver pair. End was not invented.

Behavioral / structural / budget / user-signoff were not judged.

C0 report was not overwritten. This review does not treat C0 as a todo list and does not write a fix list from older stills.

## Visual three-state (advisory, not countable)

| ID | State | Frame | Region |
|---|---|---|---|
| `lb.silhouette.grounded_disc` | fail | peak Bloom-off | whole disc / interior / core |
| `lb.core.no_solid_orb` | fail | peak Bloom-off | central circular core |
| `lb.arcs.ground_fork` | pass | peak Bloom-off | ground band, hoop plane |
| `lb.ring.thin_ellipse` | pass | peak Bloom-off | thin elliptical hoop |
| `lb.bloomoff.hard_filaments` | pass | peak Bloom-off | whole effect bbox |
| `lb.light.strobe_visible` | uncertain | two peak stills only | core + receiver; no 4–9 series |
| `lb.veil.under_disc` | pass | peak Bloom-off | interior and outside hoop |
| `lb.sparks.restraint` | uncertain | peak only | no expansion 10–20 |
| `lb.forbid.alt_a` | pass | both peak stills | whole bbox |
| `lb.forbid.alt_c` | pass | both peak stills | whole bbox |
| `lb.forbid.ice_cluster` | pass | peak Bloom-off | whole bbox |
| `lb.end.not_peak` | uncertain | none | no end 30–54 |
| `lb.flash.hdr` | uncertain | peak Bloom-off | core vs interior; 8-bit PNG |
| `lb.bbox.wide_flat` | uncertain | peak Bloom-off | disc bbox; no world measure |
| `lb.bloomoff.filament_gradient` | uncertain | peak Bloom-off | hard edges vs smooth veil |
| `lb.light.receiver` | uncertain | Bloom on/off only | no light-toggle receiver pair |

Any `pass` above is **non-gating**.

## Pixel notes (not a fix list)

Approved plate: crack-seated white flash, dense ground Lichtenberg, thin closed hoop, dark cyan-blue filled skirt.

Bloom-off peak: elevated side view; thin closed hoop; sparse planar jagged forks; circular white core with no visible crack seat; interior a dark field, not a filled rupture disc. A large dark cyan-blue ground falloff sits under and beyond the hoop and stays darker than the flash. Bloom-on adds glow around the same subjects; it does not replace the body. Hard filaments remain with Bloom off.

`lb.light.strobe_visible`, `lb.sparks.restraint`, and `lb.end.not_peak` are uncertain because the sequence / expansion / end plates are absent — not because those frames were inferred.
