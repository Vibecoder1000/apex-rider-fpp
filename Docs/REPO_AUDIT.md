# Reference Repository Audit (Unity 6 — Apex Rider FPP)

Evaluation of the 10 open-source GitHub repositories shared from the reference screenshot for our **Unity 6 (URP) endless 3D FPP bike game**.

| Repository | Lang / License | Unity Fit | Action Taken / How We Use It |
| :--- | :--- | :--- | :--- |
| [`Auburn/FastNoiseLite`](https://github.com/Auburn/FastNoiseLite) | C# / HLSL (MIT) | **Direct Drop-In** | **Added to repo** at `Assets/ThirdParty/FastNoiseLite/FastNoiseLite.cs`. Used for procedural roadside terrain, canyon ridges, biome variation, and noise helpers. |
| [`effekseer/Effekseer`](https://github.com/effekseer/Effekseer) (`EffekseerForUnity`) | C++ / C# (MIT) | **Official Unity Plugin** | **Added to `Packages/manifest.json`** via official UPM Git URL (`org.effekseer.effekseerforunity`). Used for near-miss sparks, nitro flames, speed lines, and crash VFX. Note: see URP setup note in `EffekseerForUnity` docs (`readme_URP.txt`). |
| [`RodZill4/material-maker`](https://github.com/RodZill4/material-maker) | GDScript (MIT) | **External Art Tool** | Do **not** embed in Unity project. Run externally to author procedural PBR textures (asphalt, lane markings, barriers, rock) and export PNG maps to `Assets/Textures/`. |
| [`zeux/meshoptimizer`](https://github.com/zeux/meshoptimizer) | C++ (MIT) | **External Asset CLI** | Do **not** embed in Unity project. Use externally (`gltfpack` / meshoptimizer CLI) to optimize custom `.glb`/`.gltf` bike and traffic meshes before import. |
| [`turanszkij/WickedEngine`](https://github.com/turanszkij/WickedEngine) | C++ (MIT) | Not Compatible | Standalone 3D engine; would replace Unity rather than plug into it. |
| [`jrouwe/JoltPhysics`](https://github.com/jrouwe/JoltPhysics) | C++ (MIT) | Redundant | Unity already ships PhysX/Physics. An endless FPP arcade bike game works best with lightweight kinematic lane motion + trigger colliders. |
| [`Zylann/godot_voxel`](https://github.com/Zylann/godot_voxel) | C++ (MIT) | Wrong Engine | Godot Engine module only. |
| [`TokisanGames/Terrain3D`](https://github.com/TokisanGames/Terrain3D) | C++ (MIT) | Wrong Engine | Godot 4 plugin only. We build pooled procedural terrain strips using `FastNoiseLite` in Unity instead. |
| [`recastnavigation/recastnavigation`](https://github.com/recastnavigation/recastnavigation) | C++ (zlib) | Redundant | Unity includes AI Navigation (NavMesh), and highway traffic follows deterministic lane splines rather than NavMesh pathfinding. |
| [`guillaumeblanc/ozz-animation`](https://github.com/guillaumeblanc/ozz-animation) | C++ (MIT/other) | Redundant | Unity includes Mecanim/Animator built in; bike lean/pitch/wheelies are driven procedurally in C#. |
