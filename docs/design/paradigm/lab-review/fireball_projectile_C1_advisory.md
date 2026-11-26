# Fireball projectile C1 advisory — Visual QA

Package: `fireball_projectile_3d_C1_advisory`  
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
3. Schema `candidateId` allows only `C0`–`C2`. Package id `fireball_projectile_3d_C1_advisory` is recorded in `conflicts`; the JSON field is `C1`.

`sealedReportHash` is the canonical hash of this advisory document with that field omitted. It is not a formal Capture Profile bind.

Contract `contractHash` was recomputed (canonical JSON, `contractHash` omitted) and matches `sha256:4e1415065e1a3829439928a4ad7302fdefa56927361a1bf7e9b48ba5250fa815`. Approved plate hash matches the contract (`sha256:877820c6e2c84bca82213b37ba5fa0a27dd26b1ab6f131697fd3be288c7a9643`). Frozen beat hash matches the contract (`sha256:978d6d395b20fcdefcb0889fe12abd24f143c070e9716caf70a4515053bbaf7b`).

Evidence hashes (file SHA-256 of this candidate's plates):

- `travel_side_bloom_off__fireball_projectile_APPROVED.png` — `sha256:e25d2b5b98780e4a0130e2379e6234f77218c242ed594bf822df43a06b86e193`
- `travel_side_bloom_on__fireball_projectile_APPROVED.png` — `sha256:1e831fd35fd6e5343f22d9d87a17bf8d8256fe29bc06b8f63bb7382e76c23c99`
- `travel_seq_00_t1.00s_bloom_off.png` — same bytes as the Bloom-off side still
- `travel_seq_01_t1.12s_bloom_off.png` — `sha256:bee9e3a5e046399e99fa7fee9eac6b978dc801f0817db8b50f00d8a289352caf`
- `travel_seq_02_t1.24s_bloom_off.png` — `sha256:ff75fcfa8dd40453445583644165d786b7ff66c4acd810eccae6fbdbc9a832a4`

Plates actually read: approved (1536×1024) + five travel captures (all 1024×768). `fb.travel.beat.alive` used seq_00 / seq_01 / seq_02; the series is present. Impact was not invented from travel.

Behavioral / structural / budget / user-signoff were not judged.

C0 report was not overwritten. This review does not treat C0 as a todo list and does not write a fix list from older stills.

## Visual three-state (advisory, not countable)

| ID | State | Frame | Region |
|---|---|---|---|
| `fb.travel.head.whitehot` | pass | Bloom-off t=1.00s | head disc vs mid-band |
| `fb.travel.head.attached` | fail | Bloom-off + Bloom-on | right-hand disc / junction |
| `fb.travel.body.emissive` | pass | Bloom-on t=1.00s | mid-band + 4px ring |
| `fb.travel.body.fourstep` | pass | Bloom-off t=1.00s | full wake, head-right |
| `fb.travel.body.ribbons` | fail | Bloom-off t=1.00s | front pinch + tail filaments |
| `fb.travel.smoke.weight` | fail | Bloom-off t=1.00s | rear/lower wake |
| `fb.travel.sparks.restraint` | fail | Bloom-off seq 1.00–1.24s | outside tongue bundle |
| `fb.travel.anisotropy` | pass | Bloom-off t=1.00s | effect bbox |
| `fb.travel.beat.alive` | pass | seq_00 / 01 / 02 | full frame, 3-frame series |
| `fb.travel.bloomoff.comet` | pass | Bloom-off t=1.00s | full effect bbox |
| `fb.travel.silhouette.comet` | fail | Bloom-off t=1.00s | filled silhouette |

Any `pass` above is **non-gating**.

## Pixel notes (not a fix list)

Approved plate: dense comet-beam; white-hot head fused into a multi-tongue body; wide deep-red smoke leaf about half the sheet; small detached motes.

Bloom-off travel: circular/pill white disc pinned at the right-hand front with no dark gap to a yellow pinch; sparse hairline filaments (rear tips countable, density not the approved bundle); dim red glow under the wake, not a half-composition leaf; no 6–14 spark field. Bbox aspect on this plate is about 2.93 along the flight axis. Bloom-on keeps the same disc and adds a rightward halo; Bloom is not the only body.

Three-frame Bloom-off series (1.00 / 1.12 / 1.24 s): filament layout changes; not a static stamp. Head stays clipped white, so a beat pulse is not readable there.

Travel plates were not used as an impact / A06 burst.
