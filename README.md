# Apex Rider FPP

Endless 3D first-person motorcycle arcade racer built for **Web (zero-dependency HTML5 3D)** and **Unity 6 LTS (URP)**.

## Play on the Web
Open [`Web/index.html`](Web/index.html) directly in any modern desktop or mobile browser (or enable **GitHub Pages** pointing at `/Web`). Includes all 4 `FastNoiseLite`-style biomes, FPP cockpit + live TFT dash, near-miss combos, procedural Web Audio 6-speed engine/Doppler SFX, persistent Garage upgrades, and touch controls.

## Documentation
* [Game Design Document & Game Loop](Docs/GDD.md)
* [Reference Repo Audit](Docs/REPO_AUDIT.md) — evaluation of all 10 repos from the reference screenshot.
* [Asset & Repo Pipeline Guide](Docs/ASSET_AND_REPO_PIPELINE.md) — how to get the most out of `FastNoiseLite`, `EffekseerForUnity`, `Material Maker`, and `meshoptimizer`.

## Integrated Open-Source Libraries
* **`Auburn/FastNoiseLite`** (MIT) — vendored at [`Assets/ThirdParty/FastNoiseLite/FastNoiseLite.cs`](Assets/ThirdParty/FastNoiseLite/FastNoiseLite.cs) and deeply integrated via [`HighwayNoiseField.cs`](Assets/Scripts/Core/PureSimulation/HighwayNoiseField.cs) for:
  * Procedural domain-warped biome terrain (`Sunlit Coast`, `Red Canyon`, `Midnight Tunnel`, `Alpine Dusk`)
  * Seamless tiling asphalt/crack/rock albedo & normal textures (`ProceduralTextureFactory.cs`)
  * Deterministic roadside prop scatter
  * Organic 3-axis FPP helmet shake & wind turbulence
* **`effekseer/EffekseerForUnity`** (MIT) — linked in [`Packages/manifest.json`](Packages/manifest.json) via official UPM Git URL (`org.effekseer.effekseerforunity`) and wired through [`EffekseerVfxBridge.cs`](Assets/Scripts/VFX/EffekseerVfxBridge.cs) with automatic Unity `ParticleSystem` fallbacks.

## Quick Start in Unity 6
1. Open this folder via **Unity Hub → Add → Add project from disk** (Unity 6 LTS).
2. Wait for Package Manager to resolve URP, Input System, Cinemachine, and `EffekseerForUnity`.
3. Run **`Tools → Apex Rider → Build Vertical Slice Scene`** from the top menu bar.
   * Automatically bakes `FastNoiseLite` PBR textures, creates 4 `BikeStats` presets, builds the procedural 3D FPP bike cockpit with live LCD dash, sets up pooled road/traffic/VFX, and builds the HUD.
4. Press **Play**!

### Controls
* **A / D** or **← / →**: Lean / Steer
* **W / ↑**: Throttle (auto-cruise built in)
* **S / ↓**: Brake
* **Shift / Space**: Nitro Boost
* **E / Q**: Wheelie (+50% style multiplier)
* **M**: Toggle One-Way / Two-Way (2X oncoming lane bonus)
* **Esc**: Pause • **R / Space**: Instant restart after crash

## Pure C# Unit Tests (Run Outside Unity)
```bash
dotnet run --project Tests/PureSimulation.Tests/PureSimulation.Tests.csproj
```
