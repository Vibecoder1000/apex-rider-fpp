# Ray Tracing, HDR Lighting & Subdivision Setup (Unity 6)

## Real-Time Hardware Ray Tracing (DXR / Vulkan)
The default project uses **URP** (best for 60 FPS PC + mobile) with baked/screen-space reflections and procedural lighting. For **hardware DXR ray-traced reflections, global illumination, and soft shadows** on RTX/RDNA GPUs:

1. Switch the project pipeline to **HDRP** (High Definition Render Pipeline) in Unity Package Manager (`com.unity.render-pipelines.high-definition`).
2. Enable **Direct3D 12** or **Vulkan** under **Project Settings → Player → Graphics APIs**.
3. Run the **HDRP Wizard** and enable **Ray Tracing** → check:
   * **Ray-Traced Reflections** (wet highway asphalt & bike mirrors)
   * **Ray-Traced Ambient Occlusion** (vehicle undersides & guardrails)
   * **Ray-Traced Directional Shadow** (crisp soft sun shadows across lanes)
4. Keep **Apex Rider**'s `ProceduralTextureFactory` asphalt roughness/smoothness maps so reflections stay physically grounded.

## HDR Lighting (URP — Already Included)
[`Assets/Scripts/World/HdrLightingRig.cs`](../Assets/Scripts/World/HdrLightingRig.cs) automatically configures:
* **ACES Filmic Tonemapping**
* **HDR Bloom** (overbright brake lights, headlights, tunnel sodium strips, sparks)
* **Dynamic Auto-Exposure** (brightens smoothly inside `Midnight Tunnel`, stops down in `Sunlit Coast`)
* **Speed & Nitro Vignette**

## Subdivision Surfaces
[`Assets/Scripts/World/MeshSubdivision.cs`](../Assets/Scripts/World/MeshSubdivision.cs) provides midpoint triangle subdivision + Laplacian smoothing (`SubdivideAndSmooth(mesh, iterations, smoothFactor)`) to refine procedural bike fairings, tunnel arches, and terrain strips without external DCC software.

## Suspension Physics
[`Assets/Scripts/Core/PureSimulation/SuspensionPhysics.cs`](../Assets/Scripts/Core/PureSimulation/SuspensionPhysics.cs) implements a dual-wheel Hooke's-law spring-damper solver for front-fork brake dive, rear-shock Nitro squat, wheelie extension, and `FastNoiseLite` road bumps.
