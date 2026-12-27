# Apex Rider FPP

Endless 3D first-person motorcycle arcade racer built for **Unity 6 LTS (URP)**.

## Documentation
* [Game Design Document & Game Loop](Docs/GDD.md)
* [Reference Repo Audit](Docs/REPO_AUDIT.md) — breakdown of all 10 repos from the reference list and how each fits Unity.

## Integrated Open-Source Libraries
* **`Auburn/FastNoiseLite`** (MIT) — vendored at [`Assets/ThirdParty/FastNoiseLite/FastNoiseLite.cs`](Assets/ThirdParty/FastNoiseLite/FastNoiseLite.cs) for procedural roadside terrain, canyon ridges, and biome noise.
* **`effekseer/EffekseerForUnity`** (MIT) — linked in [`Packages/manifest.json`](Packages/manifest.json) via official Unity Package Manager Git URL (`https://github.com/effekseer/EffekseerForUnity_Release.git?path=Assets/Effekseer`) for spark, nitro, speed-line, and crash VFX.

> **URP Note:** After opening the project in Unity, configure the Effekseer URP Renderer Feature per the [Effekseer for Unity Help docs](https://effekseer.github.io/Help_Unity/index.html).

## Opening in Unity
1. Install **Unity 6 LTS** (or adjust package versions in `Packages/manifest.json` for Unity 2022.3 LTS).
2. Open this folder via **Unity Hub → Add → Add project from disk**.
3. Wait for Package Manager to resolve URP, Input System, Cinemachine, and `EffekseerForUnity`.
4. (Coming next) Run `Tools → Apex Rider → Build Vertical Slice` once the C# gameplay scripts and Editor builder are added.
