# Epic ATMOSPHERE Plan 2: Combat & Economy Juice (`ATM-2`)

- **Branch:** `feat/atmosphere`
- **Epic:** [docs/epics/epic-atmosphere.md](../docs/epics/epic-atmosphere.md)
- **Complexity:** Possibly Complex (world-space pooled particles/popups/slash arcs, injured health pips, rotated projectile trails, impact flash, and damped boss micro-shake across Presentation & Client with zero-allocation hot paths)
- **Invariants:** Core `golden check` 3/3 unchanged; save format `17` unchanged; `FrameAllocationTests` 0 bytes; `AtlasIndependenceTests` 0 px diff; MonoGame 0 warnings; `HurtCoatTests` 100% green.

---

## Phase 1: Effect Sprites & Impact Flash / Health Pips — **Possibly Complex**
1. **Create `EffectSprites` & register in `SpriteSheets.World`** `[Basic]` — `Fx_Slash` (`12×12` curved melee slash), `Fx_Spark` (`4×4` diamond spark/mote), `Fx_Dust` (`6×6` soft dust/steam puff), registered right after `ShotSprites.All` and pinned in `art-pins.txt`.
2. **Refine `HurtCoat` & add `EntityView.CrawlerHealth`** `[Possibly Complex: snapshot field + WorldScene hurt pip alignment]` — Snap impact flash in `HurtCoat` (`{ 0.72f, 0.28f, 0f, 0f }`, warm-white `255, 224, 212` while keeping `BlinksPerSecond = 2f` & `HurtCoatTests` invariants); snapshot `CrawlerHealth` in `WorldViewFrame`; draw compact injured health bars (`AddHealthPip`) over damaged living non-carried crawlers and non-boss creatures (`< 0.995f` HP).

## Phase 2: Rotated Shots, Trails, Pooled Particles & Popups (`WorldEffects`) — **Possibly Complex**
1. **Rotate projectiles & emit trails / impacts** `[Basic]` — Rotate `AddShots` sprites along `Projection.ToView(trail.To - trail.From)` via `Atan2`, render 2 fading trail motes (`Fx_Spark`), and spawn 3 impact sparks in `WorldEffects` when a shot completes.
2. **Build zero-allocation `WorldEffects` ring buffers & `LabelKind.Popup`** `[Possibly Complex: state-delta tracking & zero-alloc string cache]` — Track entity HP & tick/epoch inside `WorldScene.Advance` (never inside `Present`); spawn melee slash arcs, footstep dust, mining sparks, forge embers, alchemy steam, healing motes, collapsed blood drops, shot impacts, and pre-cached zero-alloc floating damage/heal/gold/milestone popups rendered via `MapLabelLayout` (`LabelKind.Popup`).

## Phase 3: Damped Boss-Slam Camera Micro-Shake & Gate — **Possibly Complex**
1. **Add damped shake to `CameraRig` & gate in `WorldView.Update`** `[Possibly Complex: ClientOptions.UiMotion gating so renders stay deterministic]` — Offset `CameraRig.ToView` during active shake; advance shake each frame; trigger `0.18f` shake ONLY when `ClientOptions.UiMotion` is `true` and a new frame shows a boss striking or `GateBreached` flipping true.
2. **Add `AtmosphereJuiceTests.cs`, record pins & baselines, inspect & commit** `[Possibly Complex: render verification & zero-alloc assertions]` — Verify `HurtCoat`, health pips, slash arcs, rotated shots, particles, 0-alloc popups, shake decay + gating, MonoGame parity, `golden check` 3/3, container `--record` + visual inspection, clean container pass, and 3 clean commits (art pins, code+tests, baselines).
