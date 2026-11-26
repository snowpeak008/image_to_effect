# Fireball projectile C0 advisory — Visual QA

Package: `fireball_projectile_3d_C0_advisory`  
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
3. Schema `candidateId` allows only `C0`–`C2`. Package id `fireball_projectile_3d_C0_advisory` is recorded in `conflicts`; the JSON field is `C0`.

`sealedReportHash` is the canonical hash of this advisory document with that field omitted. It is not a formal Capture Profile bind.

Contract `contractHash` was recomputed (canonical JSON, `contractHash` omitted) and matches `sha256:4e1415065e1a3829439928a4ad7302fdefa56927361a1bf7e9b48ba5250fa815`. Approved plate hash matches the contract (`sha256:877820c6e2c84bca82213b37ba5fa0a27dd26b1ab6f131697fd3be288c7a9643`).

Evidence hashes (file SHA-256):

- `travel_side_bloom_off__fireball_projectile_APPROVED.png` — `sha256:08c2d144c35837cb295f1c996f09257ab559978f407494ce22d46bf2df444b5e`
- `travel_side_bloom_on__fireball_projectile_APPROVED.png` — `sha256:c385b0ff6589ef37e8efb88b4e3bd6b9fde4226f0c2e08da3ec4055a8ff11133`

Plates actually read: approved + both travel side stills (1024×768). Only those two stills exist. Missing: numbered travel interval 55–65, consecutive 3-frame series 55–85. Bloom on/off is not time. Impact is unpublished; travel stills were not used as a burst. Launch and end were not invented.

Behavioral / structural / budget / user-signoff were not judged.

## Visual three-state (advisory, not countable)

| ID | State | Frame | Region |
|---|---|---|---|
| `fb.travel.head.whitehot` | uncertain | Bloom-off travel still | head circle r≈12% vs mid-band |
| `fb.travel.head.attached` | fail | both travel stills | right-hand head-to-body junction |
| `fb.travel.body.emissive` | fail | Bloom-on travel still | mid-band + 4px exterior ring |
| `fb.travel.body.fourstep` | fail | Bloom-off travel still | full wake, head-right tail-left |
| `fb.travel.body.ribbons` | fail | Bloom-off travel still | tail x∈[0%,35%] and front x∈[65%,100%] |
| `fb.travel.smoke.weight` | fail | both travel stills | lower/rear half of wake |
| `fb.travel.sparks.restraint` | fail | Bloom-off travel still | full frame outside tongue bundle |
| `fb.travel.anisotropy` | uncertain | Bloom-off travel still | effect bbox; no world measure |
| `fb.travel.beat.alive` | uncertain | two Bloom stills only | no 3-frame series 55–85 |
| `fb.travel.bloomoff.comet` | pass | Bloom-off travel still | full effect bbox |
| `fb.travel.silhouette.comet` | fail | Bloom-off travel still | filled silhouette of effect bbox |

Any `pass` above is **non-gating**.

## Pixel notes (not a fix list)

Approved plate: white-hot cap on a dense multi-tongue comet, four head-to-tail steps, a wide deep-red rear-lower leaf, scattered top-bright motes.

Bloom-off travel still: head-right / tail-left streak; one smooth circular white disc joined to a posterized orange-red ribbon bundle; rear third shows more than four connected filament tips with large dark gaps; no readable half-composition smoke leaf; no 6–14 detached top-bright motes. Bloom-on adds a circular halo around the same disc; tongue interiors stay flat. Bloom is not the body.

`fb.travel.beat.alive` is uncertain because the 3-frame series is absent — not because a sequence was inferred. Impact was not reviewed from these travel stills.
