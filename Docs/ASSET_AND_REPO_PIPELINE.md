# Asset & Reference Repo Pipeline Guide

This project squeezes maximum value out of every **Unity-compatible** repository from the reference list.

---

## 1. `Auburn/FastNoiseLite` (Already Deeply Integrated — MIT)
Location: [`Assets/ThirdParty/FastNoiseLite/FastNoiseLite.cs`](../Assets/ThirdParty/FastNoiseLite/FastNoiseLite.cs)  
Wrapper: [`Assets/Scripts/Core/PureSimulation/HighwayNoiseField.cs`](../Assets/Scripts/Core/PureSimulation/HighwayNoiseField.cs)

How it powers the game right now:
1. **Roadside Terrain & Biome Morphing:** Combines `OpenSimplex2` (`FBm`), `OpenSimplex2S` (`Ridged`), and `OpenSimplex2Reduced` (`DomainWarp`) to sculpt smooth coastal hills, domain-warped Red Canyon cliffs, tunnel rock walls, and jagged Alpine Dusk peaks seamlessly along every 60 m road chunk.
2. **Seamless Procedural PBR Textures:** `ProceduralTextureFactory` uses 3D-wrapped periodic sampling of `Perlin` (`FBm`), `OpenSimplex2`, and `Cellular` (`Distance2Sub`) to synthesize tiling **asphalt albedo + crack normals** and **rock strata maps** (or bake PNGs via `Tools → Apex Rider → Generate FastNoiseLite Textures`).
3. **Deterministic Prop Scatter:** `Value` noise controls trees, boulders, and roadside rhythm deterministically from `worldSeed`.
4. **Organic FPP Helmet Shake:** `OpenSimplex2` drives 3-axis micro-vibration & roll shudder scaling with speed and Nitro.

---

## 2. `effekseer/EffekseerForUnity` (UPM Linked + Bridge Ready — MIT)
Package: `org.effekseer.effekseerforunity` in [`Packages/manifest.json`](../Packages/manifest.json)  
Bridge: [`Assets/Scripts/VFX/EffekseerVfxBridge.cs`](../Assets/Scripts/VFX/EffekseerVfxBridge.cs)

### Enabling Custom `.efkefc` VFX in URP
1. Open the project in Unity 6; verify **EffekseerForUnity** resolved in **Window → Package Manager**.
2. Follow the official URP Renderer Feature setup from the [Effekseer for Unity Help docs](https://effekseer.github.io/Help_Unity/index.html) (`EffekseerRendererFeature` added to your URP Renderer Asset).
3. Author these 3 effects in the free Effekseer desktop tool and import into `Assets/VFX/Effekseer/`:
   * `near_miss_sparks.efkefc` — radial metallic amber streaks (0.35 s burst, gravity `1.8`).
   * `nitro_pulse.efkefc` — cyan/white shockwave ring + forward wind streaks (0.45 s).
   * `crash_burst.efkefc` — bright orange sparks + smoke puff + debris shards (0.7 s).
4. In Unity, run **`Tools → Apex Rider → VFX → Toggle EFFEKSEER_ENABLED Define`**.
5. Drag the `.efkefc` assets into the **`EffekseerVfxBridge`** Inspector slots on `PlayerBike/EffekseerVfxBridge`.

> Until you enable `EFFEKSEER_ENABLED`, the built-in procedural `ParticleSystem` fallbacks automatically run so every spark, speed line, nitro glow, and crash works immediately!

---

## 3. `RodZill4/material-maker` (External PBR Texture Authoring — MIT)
Upgrade the baked `FastNoiseLite` textures anytime using [Material Maker](https://github.com/RodZill4/material-maker):
* Recommended materials to author (1024×1024 seamless):
  * **Highway Asphalt:** Combine Voronoi aggregate + subtle oil streaks + crack noise.
  * **Concrete Jersey Barrier:** Grime mask + chipped edges + vertical rain streaks.
  * **Canyon Stratified Rock:** Tri-planar horizontal bands + terracotta palette.
* Export for **Unity URP Lit**:
  * Albedo (`PNG`, sRGB) → `_BaseMap`
  * Normal (`PNG`, OpenGL tangent-space, mark as Normal Map in Unity) → `_BumpMap`
  * Mask Map (`R`=Metallic, `G`=AO, `B`=Detail, `A`=Smoothness) → `_MetallicGlossMap`
* Drop exports into `Assets/Textures/MaterialMaker/` and assign them to the materials in `Assets/Materials/`.

---

## 4. `zeux/meshoptimizer` (External Mesh Optimization CLI — MIT)
When replacing the procedural blockout cockpit or traffic cubes with real `.glb`/`.gltf` models, shrink vertex/index size & improve mobile GPU cache performance first using `gltfpack` from [meshoptimizer](https://github.com/zeux/meshoptimizer):

```bash
# Optimize a custom sportbike cockpit (preserve crisp handlebar detail)
gltfpack -i sportbike_raw.glb -o sportbike_opt.glb -tc -si 0.90

# Optimize distant traffic vehicles aggressively for 60 FPS mobile
gltfpack -i sedan_raw.glb -o sedan_opt.glb -tc -si 0.55
```
