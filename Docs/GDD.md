# Apex Rider FPP — Game Design Document (GDD)

> **Working Title:** Apex Rider FPP  
> **Genre:** Endless 3D First-Person Motorcycle Arcade Racer  
> **Engine:** Unity 6 LTS + Universal Render Pipeline (URP)  
> **Target Platforms:** PC (Keyboard/Gamepad) & Mobile (Tilt/Touch) — configurable via Unity Input System  
> **Version:** 0.1 (Concept & Architecture)

---

## 1. High Concept & Design Pillars

Weave through roaring highway traffic at 280 km/h from a visceral **first-person helmet view**. Lean into gaps between trucks, chain razor-close near misses to ignite Nitro, ride into oncoming lanes for double points, and push deeper across shifting procedural biomes before one mistake ends the run.

### Core Pillars
1. **Visceral FPP Speed:** Dynamic FOV, handlebar counter-steer, helmet roll on lean, braking dive, wheelie pitch, wind audio, and diegetic dash gauges make speed *feel* dangerous.
2. **Risk = Reward Flow:** Safe cruising earns modest points. High speed, oncoming lanes, wheelies, and chained near-misses multiply score and fill Nitro exponentially.
3. **Instant Readability:** At 250+ km/h, players must read gaps in under 0.5 seconds. Distinct vehicle silhouettes, bright brake lights, telegraphing blinkers, and crisp asphalt lane contrast come first.
4. **Zero-Friction Restart:** Crash → 1-second replay/summary → single-tap restart with zero loading screen.

---

## 2. Game Loop

```mermaid
flowchart TD
    A["Garage / Main Menu"] -->|"Select Bike & Mode"| B["Launch Run (FPP Highway)"]
    B --> C["Micro Loop (Every 1–5s)"]

    subgraph C["Micro Gameplay Loop"]
        C1["Scan Lanes & Traffic Telegraphs"] --> C2["Lean / Brake / Throttle / Wheelie"]
        C2 --> C3{"Close Pass / Hazard?"}
        C3 -->|"Near Miss (< 1.2m)"| C4["+Combo, +Nitro, Sparks VFX & Whoosh"]
        C3 -->|"Clean Gap"| C5["Maintain Speed & Flow"]
        C3 -->|"Collision"| F["Crash Sequence"]
        C4 --> C1
        C5 --> C1
    end

    C4 -->|"Nitro Full"| D["Boost / High-Speed Biome Push"]
    D -->|"Every 1,500m"| E["Biome Shift (FastNoiseLite Terrain)"]
    E --> C1

    F --> G["Run Summary: Distance, Combos, Credits, New Best"]
    G --> H{"Instant Restart or Garage?"}
    H -->|"Tap Retry (< 1s)"| B
    H -->|"Upgrade / Unlock Bike"| A
```

### Three Loop Layers
* **Micro Loop (every 1–5 sec):** Read oncoming traffic → pick a gap → lean through → land a near-miss → hear Doppler whoosh + see combo/Nitro spike.
* **Run Loop (1–4 min):** Build speed tier → survive denser traffic waves & lane-changers → trigger Nitro bursts → transition across procedural biomes → crash → bank earned credits.
* **Meta Loop (multi-session):** Spend credits on bike upgrades (Top Speed, Handling, Brakes, Nitro) or unlock faster bikes → complete bite-sized missions (e.g., *"10 near misses in one run"*, *"Ride 500m wrong-way"*) → climb local/online high scores.

---

## 3. Core Mechanics & Controls

### Camera & Bike Feel (FPP Cockpit)
* **Diegetic Cockpit:** 3D handlebars, brake lever, windshield tint, subtle mirror reflections, and a live digital LCD cluster (km/h, RPM bar, gear, Nitro indicator).
* **Procedural Motion:**
  * Roll/lean tilt (`±18°` visual camera bank, stronger at high speed).
  * Acceleration squat (`+2°` pitch) and braking dive (`-4°` pitch).
  * Wheelie mode (`+16°` pitch, lifts front fork; doubles style points but slows lateral lane steering).
  * Dynamic FOV (`62°` at 60 km/h → `84°` at 300 km/h → `92°` on Nitro).
  * Micro road rumble + hitstop/shake on near-miss shockwaves and crashes.

### Controls
| Action | PC (Keyboard) | Mobile (Default) | Gamepad |
| :--- | :--- | :--- | :--- |
| Throttle | `W` / `↑` | Auto-throttle (or right pedal) | `RT` |
| Brake | `S` / `↓` | Left pedal button | `LT` |
| Steer / Lean | `A` / `D` or `←` / `→` | Accelerometer tilt (or buttons) | Left Stick |
| Nitro Boost | `Shift` / `Space` | Nitro icon button | `A` / `X` |
| Wheelie | `E` / `Q` | Wheelie toggle button | `RB` |
| Pause | `Esc` | Top-right pause icon | `Start` |

### Risk-Reward Scoring Formula
$$\text{Score Rate} = \text{Speed Bonus} \times \text{Mode Mult} \times \text{Combo Mult}$$

* **Speed Bonus:** Active above `100 km/h` (scales linearly up to max bike speed).
* **Oncoming (Wrong-Way) Bonus:** `2.0x` multiplier while riding in opposing traffic lanes.
* **Near-Miss Combo:** Passing any vehicle within `1.2 m` laterally while above `100 km/h` increments combo (`x1` → `x10` max), resets the `3.0 s` combo timer, and refills `+12%` Nitro.
* **Wheelie Bonus:** `+50%` distance score while front wheel is raised.
* **Crash Penalty:** Single solid impact ends the run (no rubber-banding forgiveness; glancing sideswipes can trigger sparks, wobble, and a brief `0.6 s` shield window if player has a "Bumper Armor" upgrade later).

---

## 4. Game Modes

1. **Endless One-Way (Default):** 4 same-direction highway lanes, progressive speed & traffic density. Best for learning.
2. **Endless Two-Way:** 2 same-direction + 2 oncoming lanes. Higher risk, `2x` oncoming multiplier, faster Nitro.
3. **Time Attack (Post-MVP):** Reach checkpoints before the timer hits zero; near-misses add `+0.5 s`.
4. **Free Ride (Post-MVP):** Relaxed traffic, no crash-end state, pure cruising.

---

## 5. World, Biomes & Traffic Systems

### Infinite Road Architecture (Zero Floating-Point Drift)
* **Treadmill / Floating Origin:** The bike stays near `z = 0` on a pooled chain of modular road segments (`60 m` each, ~12 active chunks = `720 m` draw distance). Wait-free recycling moves passed segments to the front.
* **Biomes via `FastNoiseLite`:** Roadside terrain heightmaps, rock ridges, and prop placement are generated deterministically using **`Auburn/FastNoiseLite`** (`Assets/ThirdParty/FastNoiseLite/FastNoiseLite.cs`):
  1. **Sunlit Coast (0–1,500 m):** Warm golden sky, low sandy hills, guardrails, palm silhouettes.
  2. **Red Canyon (1,500–3,000 m):** Steep ridged noise cliffs, dust haze, concrete barriers.
  3. **Midnight City Tunnel (3,000–4,500 m):** Overhead sodium light strips, steel girders, neon reflections.
  4. **Alpine Dusk (4,500 m+):** High-frequency jagged peaks, fog, headlight beam contrast (then cycles with escalated density).

### Traffic AI & Telegraphing
Vehicles follow strict lane splines (no NavMesh overhead needed):
* **Archetypes:** Compact Car, Sedan, SUV, Van, City Bus, Flatbed Truck (long blocker).
* **Fair Spawning Rule (Guaranteed Gap):** Traffic wave spawner guarantees at least one navigable lane corridor across any `1.5×` stopping-distance window so unwinnable walls never spawn.
* **Lane Changers:** Highlighted with bright amber **blinker telegraphing for `1.2 s`** before gliding smoothly across a lane.

---

## 6. Visuals, VFX & Audio

* **Art Direction:** Crisp stylized semi-realism (clean URP PBR asphalt, bold vehicle colors, high-contrast taillights, subtle distance fog + ACES tonemapping). Keeps mobile 60 FPS achievable.
* **VFX via `EffekseerForUnity`:**
  * Metallic spark showers on glancing barrier scrapes & near-misses.
  * Blue/amber Nitro exhaust streaks & peripheral speed lines.
  * Impact debris burst on crash.
* **Textures via `Material Maker` (External Tool):** Procedural tiling asphalt, weathered dashed paint, concrete barriers, canyon rock, and brushed aluminum exported as PBR maps (`Albedo`, `Normal`, `Mask`).
* **Audio:**
  * Continuous synthesized/looped engine audio driven by RPM and gear shifts.
  * Stereo Doppler whoosh pitched by relative passing speed on every near-miss.
  * Rising wind rush tied to `speedRatio`.
  * Subtle low-frequency bass thump when activating Nitro.

---

## 7. HUD & UI Layout

* **Minimal Outer HUD (FPP First):**
  * Top-left: `SCORE` + active `COMBO xN` pill with radial decay ring.
  * Top-right: `DISTANCE (m)` + `PAUSE`.
  * Bottom-center: Slim **Nitro Bar** (glows cyan when ready).
  * Edge Indicators: Subtle red arrow chevrons at top-edge when fast oncoming vehicles enter the player's lane ahead.
* **Diegetic Bike Cluster:** Live speed (`km/h`), gear (`1–6`), and RPM bar mounted directly on the bike's triple-tree dash.

---

## 8. Progression & Economy (Bikes)

| Tier | Bike | Top Speed | Handling | Brake | Cost (Credits) |
| :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | **Metro 250** (Starter) | 180 km/h | High | High | Free |
| 2 | **Vortex 600** | 240 km/h | Med-High | Med-High | 3,500 |
| 3 | **Apex RR 1000** | 305 km/h | Medium | High | 12,000 |
| 4 | **Hyper-X Proto** | 360 km/h | Very High | Very High | 35,000 |

Each bike has 3–5 upgrade levels for **Engine**, **Brakes**, **Handling**, and **Nitro**. Credits earned per run scale with distance, high-speed time, oncoming distance, and combo peak.

---

## 9. Unity Project Architecture & Integrated Repos

```text
apex-rider-fpp/
├── Docs/
│   ├── GDD.md                    # This document
│   └── REPO_AUDIT.md             # Evaluation of the 10 reference repos
├── Packages/
│   └── manifest.json             # Unity 6 URP, Input System, Cinemachine, EffekseerForUnity
└── Assets/
    ├── ThirdParty/
    │   └── FastNoiseLite/        # Auburn/FastNoiseLite (MIT) — procedural terrain & noise
    │       ├── FastNoiseLite.cs
    │       └── LICENSE
    └── Scripts/
        ├── Core/                 # GameManager, ScoreSystem, RunConfig (ScriptableObject), SaveSystem
        ├── Player/               # BikeController, BikeCameraFPP, BikeAudio, WheelieHandler
        ├── World/                # RoadChunkPool, BiomeManager, TerrainNoiseGenerator (uses FastNoiseLite)
        ├── Traffic/              # TrafficSpawner, TrafficVehicle, NearMissDetector
        ├── UI/                   # HUDController, DiegeticDashUI, GarageUI, SummaryUI
        └── Editor/               # One-click Unity scene builder (Tools → Apex Rider → Build Vertical Slice)
```

---

## 10. Development Roadmap

| Milestone | Scope | Done When |
| :--- | :--- | :--- |
| **M1: Vertical Slice** | FPP camera, handlebar placeholder, throttle/brake/lean, infinite pooled road, one-click Editor scene builder | Feels fast and responsive in Unity Play mode |
| **M2: Traffic & Game Loop** | Traffic wave spawner with guaranteed gaps, near-miss detector, combo/Nitro/wrong-way scoring, crash + instant restart | Full playable run loop with HUD |
| **M3: Biomes & VFX** | `FastNoiseLite` procedural roadside terrain + biome transitions + `EffekseerForUnity` spark/Nitro/speedline effects | Visually rich 3-biome endless highway |
| **M4: Progression & Polish** | Credits, 4 bikes, upgrade system, missions, `Material Maker` PBR textures, audio polish, Android/PC build | Release-ready vertical build |

---

## 11. Open Design Decisions
1. **Primary Platform:** Mobile-first (tilt/touch, portrait or landscape) or PC-first (keyboard/gamepad)?
2. **Visual Style:** Clean stylized low-poly (super fast to build & run) or realistic PBR highway?
3. **Bike Cockpit:** Simple procedural 3D handlebar blockout first, or do you have a `.glb`/`.fbx` bike model?
