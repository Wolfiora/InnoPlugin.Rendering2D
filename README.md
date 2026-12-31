# InnoPlugin.Rendering2D

A source-based 2D rendering plugin for [InnoEngine](https://github.com/Wolfiora/InnoEngine).

`InnoPlugin.Rendering2D` adds an orthographic 2D rendering model without coupling 2D concepts to the engine's rendering core.

The package includes the runtime and the full Editor source. Open the Scene viewport to navigate and pick objects. Open Game to see the camera output. Both views render through the engine's isolated scene execution path.

In the File Browser, choose **Create → Rendering 2D** to create a native asset. Select it to edit its draft in the Inspector. The dockable **Sprite Animation** panel shares the selected animation's draft and undo history. Saving publishes the source through the Editor's asset pipeline. A worker can supply controls and propose changes without owning the document, the window or the undo stack.

> [!IMPORTANT]
> InnoEngine and this plugin are works in progress. APIs and serialized formats may change without backward compatibility. Use matching revisions of both repositories.

## Working with 2D assets

- Install the single Rendering2D archive. `Assets/Canvas` owns the Canvas behavior, event subscriptions, material, shaders and preview. Leave `Canvas.screenSpace` off for **World Space** on an object plane. Enable it for **Screen Space** on the session HUD. Screen Space requires no Camera2D and closes only its own document on disable. Use relative image sources for per-document textures. The renderer consumes its world content through the same engine contracts as any other provider.
- In an atlas, select a region. Use **Automatic Outline** to trace the dominant alpha contour on import. Use **Edit Packed Outline** or **Rectangle Outline**, drag a vertex, then split or remove edges. Coordinates are normalized relative to the untrimmed source.
- Use the light or shadow Inspector to drag polygon vertices. The selected Scene object shows the transformed polygon. The Inspector stores local coordinates, with the light range applied during rendering.
- In a Tile Set, set a neighbor condition, orientation and result. Fixed rules use one image. Random rules select a stable variant per cell. Animation rules use the selected speed. Open a Tilemap to paint with the same projection the renderer uses. Choose Rectangle, Hexagon, Isometric or Isometric Z as Y.
- A native `.ianimation` can target the serialized `SpriteRenderer2D.sprite` property through the engine's property tracks. Use the engine Animation player for graphs and parameters. The Sprite Animation panel supports variable-duration sprite clips, frame events and cross-fades.

## Features

- Orthographic and pixel-perfect cameras, layer culling, and deterministic Base/Overlay camera stacks
- Textured, atlas-backed, nine-sliced, tiled, and procedural sprites
- Deterministically composed PNG/TGA sprite atlases and timed animation clips with stable region/event IDs
- Sparse layered tilemaps with dirty chunk revisions, persistent static instance buffers, compact Undo, and tools
- GPU-rasterized global, point, spot, and freeform 2D lights with cookies, four blend styles, layer masks,
  normal/emission maps, and D24S8 hard/soft shadow volumes
- Sorting groups and D24S8 stencil-backed sprite masks with inside/outside interactions
- HDR intermediate rendering with exposure, contrast, saturation, tone mapping, configurable multi-level Bloom,
  vignette, and pixelation
- Deterministic CPU particles with fixed-seed simulation and instanced rendering
- Stable sorting layers, shared-quad instancing, frustum culling, and bounded frame generation
- World Canvas content interleaved with sprites through neutral `IViewContentSource` and the same 2D sorting groups
- Straight alpha, premultiplied alpha, additive, multiply, and opaque material roles
- CPU picking against the same immutable frame used by the Scene viewport
- Scene and Game viewport integration, including pan, cursor-anchored zoom, framing, grid, and axes
- The Scene contributor declares an `EditorViewportManipulationPlane.XY` contract; the Editor owns native handle presentation, without ImGuizmo types in this Plugin
- Selected Spot Light gizmos follow the rendered local +Y direction, including reflections from negative scale, and show the spot arc and two cone edges instead of a full point-light circle. Point and spot outlines use the same world-unit range as rendering.
- Unified Asset Browser documents for atlases, animations, tile sets, tilemaps, post-processing, and particles
- Named Sprite/clip/layer selectors, isolated Sprite thumbnails, a dockable frame-animation workspace,
  Atlas move/resize handles, a graphical Tile Palette, and particle curve/gradient editors
- Deterministic MaxRects atlas composition with trim, rotation, extrusion, and named multi-page texture artifacts
- Plugin-owned project settings and native asset importers
- Self-hosted Editor smoke tests on Direct3D 11 (Windows x64) and Metal (macOS arm64)

Physics, navigation, audio, skeletal animation, SpriteShape, and Aseprite/PSD importing remain
separate product lines. The engine's text service and the embedded Canvas module own UI fonts, layout, and glyphs;
this 2D renderer consumes Canvas world drawables through the neutral view-content contract and does not
depend on Canvas or embed font and shaping policy. See the
[implementation status](Assets/Documentation/IMPLEMENTATION_STATUS.md) for the exact completed and pending milestones.

## Requirements

- A current checkout or build of [InnoEngine](https://github.com/Wolfiora/InnoEngine)
- The .NET SDK 10.0.402 and C# 14 toolchain declared in `global.json`
- Any platform support packs and native dependencies required by InnoEngine

Start with the [2D authoring guide](Assets/Documentation/AUTHORING.md) for the Inspector, Atlas,
Sprite Animation panel, Tile Palette, particles, and save/Undo workflows.

## Run the development project

The simplest source workflow is to clone the engine and this repository side by side:

```text
GameEngineDev/
├── InnoEngine/
└── InnoPlugin.Rendering2D/
```

From this repository, launch the Inno Editor with the repository root as the project directory:

```bash
dotnet run --project ../InnoEngine/entry/InnoEngine.Editor -- .
```

The editor imports the authored content under `Assets/` and regenerates `Library/`, IDE project files, logs, and other local state. The same launch command accepts a project path with a trailing directory separator.

The pipeline reports diagnostics through `RenderPipelineContext`. Missing shader products during preparation produce a temporary warning. Compilation and contract failures report errors. `Rendering2DModel` publishes camera output to the requested `RenderOutputSession`. The Scene view uses its own navigation parameters and shares the same frame collector without creating a temporary camera object.

## GPU validation

Shader sources use explicit vector components for cross-target BGFX compilation. The pipeline prepares the lighting, shadow and post-processing materials for a frame together. It reports an unavailable output until the required programs are ready.

On macOS arm64, build the Editor and run the project through a finite Metal smoke session with:

```bash
./Tools/Validate-Rendering2D.sh ../InnoEngine 600
```

On Windows x64, the Avalonia Editor requires a physical GPU with a Direct3D 11 driver.

```powershell
./Tools/Validate-Rendering2D.ps1 `
  -EngineRoot ../InnoEngine `
  -Backend d3d11 `
  -SmokeFrames 600
```

The scripts build the matching Editor and run the plugin project for a fixed frame count.
They confirm the renderer and frame count, check for asset, backend and shutdown errors, then run
`scripts --ide` and build the generated Editor scripts with warnings as errors. The Windows check also
rejects software renderers. The workflow uses self-hosted runners with the `gpu` label.

The Windows script accepts `-Configuration Debug|Release`, `-ArtifactsPath`, and `-TaskArtifactsPath`
for an explicit SDK output owner. Both the build and `TargetPath` evaluation use the same selection.
For example, keep build outputs on another volume with:

```powershell
./Tools/Validate-Rendering2D.ps1 -EngineRoot ../InnoEngine -Backend d3d11 `
  -Configuration Release -ArtifactsPath D:/InnoAcceptance/Editor `
  -TaskArtifactsPath D:/InnoAcceptance/Tasks
```

## Use the plugin in a scene

Every scene that opts into 2D rendering must contain exactly one `Rendering2DSceneSystem`. Add a `Camera2D`, then add `SpriteRenderer2D` or `TilemapRenderer2D` components to scene objects.

```csharp
using Inno.Plugin.Rendering2D;
using InnoEngine.Mathematics;
using InnoEngine.Scene;

scene.AddSystem<Rendering2DSceneSystem>();

GameObject cameraObject = scene.CreateObject("Camera");
Camera2D camera = cameraObject.AddComponent<Camera2D>();
camera.pixelPerfect = true;

GameObject spriteObject = scene.CreateObject("Sprite");
SpriteRenderer2D sprite = spriteObject.AddComponent<SpriteRenderer2D>();
sprite.primitive = SpritePrimitive2D.Circle;
sprite.color = new Color(0.2f, 0.65f, 1f, 1f);
sprite.size = new Vector2(2f, 2f);
```

New Sprite renderers serialize an explicit reference to `Materials/DefaultSprite.imaterial`. `None` means no
Material and suppresses that renderer with a diagnostic; the Pipeline never silently replaces a missing
`SpriteRenderer2D.material`.

Scenes without `Rendering2DSceneSystem` are skipped by this plugin, allowing 2D, 3D, and mixed scenes to coexist in the same project.
World content from compatible providers, including the embedded Canvas, enters the same camera view and sorting sequence through `IViewContentSource`. Rendering2D does not reference those plugins. When more than one render model accepts a host output, configure an exact `RenderOutputRoute` instead of relying on plugin order.

## Package and install

To produce an installable package, open this repository in the Inno Editor and choose **File → Export as Plugin...**. The package is written to:

```text
Builds/rendering-2d.iplugin
```

`Settings.Project.inno` explicitly owns the stable Project/Plugin ID `rendering-2d`; it is not inferred again from the checkout directory name. The equivalent headless export uses the same engine build pipeline:

```bash
dotnet run --project ../InnoEngine/entry/InnoEngine.Build -- plugin --tools-target windows-x64 --project . --output Builds/rendering-2d.iplugin --display-name InnoPlugin.Rendering2D
```

On macOS ARM64, use `--tools-target macos-arm64`.

Install it in another Inno project by copying the complete package to that project's `Plugins/` directory:

```text
MyGame/
├── Assets/
└── Plugins/
    └── rendering-2d.iplugin
```

Installed plugin mounts are read-only. To modify the plugin, edit this authoring project and export a new package. This plugin authoring project leaves its Player startup scene unassigned; consuming projects author their own scenes and select them in Build Settings.

## Project layout

```text
Assets/
├── Documentation/   Detailed design and authoring notes
├── Editor/
│   ├── Assets/      Creation, import, inspection, and document integration
│   ├── Authoring/   Sprite-atlas and tilemap authoring algorithms
│   ├── Inspection/ Sprite, component, curve, and gradient drawers
│   ├── Presentation/ Shared plugin fields and isolated previews
│   ├── Settings/    Project settings UI
│   ├── Shaders/     Internal Shader loading, templates, and previews
│   └── Viewports/   Scene and Game viewport contributors
├── Materials/       Default sprite material
├── Pipelines/       Default 2D render pipeline asset
├── Runtime/
│   ├── Assets/      Atlas, animation, tile set, and tilemap asset types
│   ├── Components/  Camera, light, sprite, animator, and tilemap components
│   ├── Pipeline/    Render model and pipeline integration
│   ├── Runtime/     Immutable frame extraction and batching
│   └── Systems/     Per-scene 2D extraction system
├── Shaders/
│   ├── Sprite/      Default Sprite graph, graph-authored nodes, and private sources
│   └── Pipeline/    Lighting, shadows, Bloom, and final-composite programs
```

For the full feature contract, authoring APIs, camera composition rules, custom materials, and viewport behavior, see the [plugin documentation](Assets/Documentation/README.md).

## Authoring tests

The GPU workflow targets InnoEngine commit `7795b40cdb53b6672b5a7a3b865e74c84e95a329`.
The animator lifecycle test opens its scene through `World.LoadNewScene` inside an active
`SceneWorld` scope and binds its asset lookup through an `AssetExecutionContext` instance.
The native draft test replaces the active editor and checks that unsaved edits and the saved baseline remain available.
Manual runs may supply an explicit engine revision.

`Tools/Test-Authoring.ps1` compiles the current plugin through the formal Build entry, regenerates IDE
references, and tests the resulting runtime and Editor assemblies through public contracts. Supply the
matching built engine host and an owned output directory:

```powershell
./Tools/Test-Authoring.ps1 -EngineRoot ../InnoEngine `
  -BuildAssembly <evaluated-InnoEngine.Build.dll> `
  -Output <owned-output-directory> -DotNet <dotnet-host>
```

Use `macos-arm64` on Apple Silicon. Both GPU validation scripts also run these tests and write TRX results
alongside their logs. The [authoring implementation plan](Documentation/EDITOR_AUTHORING_PLAN.md) and
[acceptance report](Documentation/EDITOR_AUTHORING_ACCEPTANCE.md) distinguish compilation, automated
contracts, actual interactions, and platform coverage.

## Version-control notes

`Assets/` and every `.imeta` sidecar are authored source and must remain under version control. `Settings.Project.inno` and `Settings.Build.inno`, when present, are also project-level source of truth. Generated caches, exported builds, IDE projections, logs, and per-user editor preferences are excluded by `.gitignore`.

## License

This project is available under the [MIT License](LICENSE).


## Editor presentation ownership

Each editor declares one attribute per target in `InnoEditor.Assets`. The asset document provider uses `[AssetEditor(typeof(SpriteAtlas2DAsset))]` alongside its other asset targets. The component inspector uses `[ElementEditor(typeof(SpriteRenderer2D))]` and the project settings editor uses `[ElementEditor(typeof(Rendering2DProjectSettings))]`. Adding a target to a provider reuses the same instance.

The isolated worker receives an `AssetEditorFrame` and returns an `AssetEditorPage` with controls, previews and any proposed edit. The Editor owns native widgets, selection, the draft revision, saving and undo history. A gesture can span several input samples. The Editor rejects stale responses if the draft changes or the worker retires.

The plugin keeps its viewport, asset and gameplay logic against logical `InnoEditor.*` / `InnoEngine.*` APIs. It does not access native ImGui pointers or own another event dispatcher or Undo stack.

## Editing a scene

The Scene viewport offers **2D** for an active scene with a 2D extraction system. The plugin supplies its camera, pick regions, icons and tools. Grid and axes are off by default. Middle-drag pans, the wheel zooms and F frames the selection.

- Select a freeform light or shadow caster and choose **Edit Light Shape** or **Edit Shadow Outline**. Drag a vertex in the Scene. The Inspector also supports inserting and removing vertices.
- Select a tilemap renderer with an editable map. Set the active layer, tile, rotation, flip and tint in the tilemap document. Choose **Tile Palette Brush** or **Erase Tiles** in the Scene. One release edits the same asset draft, so every renderer referencing that source sees the saved change. Save the document to publish the draft to the renderer.
- Press Escape before releasing to discard the preview. Switching scenes cancels unfinished input. Select **No tool** to return to picking.

Use an engine build that exports `AssetEditorAttribute` and `ElementEditorAttribute` to Editor scripts. The GPU workflow pins the tested engine revision.
