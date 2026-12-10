# Rendering2D rewrite: Unity 2D authoring

Status: approved V1 design, implementation in progress. Core provides Camera 2D, Sorting Layers and Groups, and Scene 2D with the Rect Tool; Sprites remains at package bootstrap. Reference: Unity 2022.3 LTS. Compare authoring workflows, field order, states and visual hierarchy; do not copy proprietary artwork or imply pixel parity before review. The required generic sub-assets and Scene editing modes are available on the engine's `feat/editor-workbench-refinement` at `7869f116d2431d1e11eaed44e92d5bb920b7785c`. See the engine's `.agents/records/plans/ASSET_CHILDREN_AND_SCENE_MODES.md`.

## Scope and ownership

Rebuild the source models, runtime systems and authoring tools as one coherent 2D product, not a theme over the previous plugin. V1 includes Sprites, Atlas, Sprite Renderer, Sorting Group, Sprite Mask, Sorting Layers, Scene 2D tools, Grid/Tilemap/Tile/Palette, Rule Tile, sprite clips and an Animator state machine, Light 2D and Shadow Caster 2D. Physics, FlappyBird compatibility, and particle/post-processing replacement remain out of scope.

Unity uses the Animator state machine in both 2D and 3D. Keep the controller graph and evaluator independent of sprites, tiles, rendering and scene dimensions. V1 exposes sprite/2D bindings and previews; no 3D skeletal bindings, humanoid retargeting or root motion.

### Package graph

Public package names are `InnoPlugin.Rendering2D.{Core,Sprites,Animation,Tilemap,Lighting}`; project/package IDs are `rendering-2d-{core,sprites,animation,tilemap,lighting}`.

| Package | Direct dependencies | Responsibility |
|---|---|---|
| Core | none | Camera and output routing, draw-item and pass contracts, sorting rules, shared 2D editor controls and Scene 2D workspace |
| Sprites | Core | Sprite source, atlas packing, Sprite Renderer and Sprite Mask |
| Animation | Core, Sprites | Sprite clip editing and playback; controller graph, Animator runtime and 2D bindings |
| Tilemap | Core, Sprites | Grid, sparse Tilemaps, tiles, Rule Tile, palettes and brush gestures |
| Lighting | Core | Light 2D, Shadow Caster 2D and light composition |

```text
Sprites   → Core
Animation → Core, Sprites
Tilemap   → Core, Sprites
Lighting  → Core
Core      → (none)
```

Arrows point to required packages. Core defines narrow contracts for sortable draw items, material inputs and render-pass participation; it knows no concrete Sprite, Tile or Light component. Lighting consumes neutral draw/material inputs and does not own the sprite or tile pipeline. Core+Sprites is the minimum product; the other three install independently with their declared dependencies. Presentation uses host Inspector primitives and the Core 2D toolkit; Authoring uses UI-neutral contracts and History; Runtime never references an editor assembly.

### Packaging and versioning

Current repo is one source project with Runtime, Editor.Authoring and Avalonia Editor.Presentation assembly definitions and a single exported package. Existing importers produce native asset data plus named artifacts; the workspace tracks detached drafts, source fingerprints and History. Current code includes sprite batching/atlas slicing, timeline, standalone Tilemap/TileSet documents, stencil masking, camera, lights and shadows, particles and postprocessing. Its tests cover atlas slicing, animator lifecycle, animation and tile editing, validation and document lifetime. Treat that code and those tests as references and regression inputs, not as immutable APIs.

`BuildCommand.CreatePluginRequest` takes the ID from project identity. `PluginPackageBuilder` exports the writable project's sources and writes one manifest; multiple assembly definitions in one project do not generate multiple packages. Put a complete Inno project per package under `Packages/`; create stable project IDs through the engine's settings workflow. Stage the exact upstream packages into each dependent project's ignored `Plugins/` directory, run `InnoEngine.Build plugin --tools-target <target> --project <dir> --output <file.iplugin> --display-name <name> --dependencies <id,id>` (omit the dependency flag for Core), then install artifacts into a clean integration project's `Plugins/`. Export separate packages by default; `--include-dependencies` can embed dependencies for delivery, but is not the primary dependency model. Build in DAG order; confirm generated scripting references and package load, not just manifest generation. Mounts are read-only.

`PluginManifest` declares IDs and activation dependencies, not versions or semver ranges. Release all packages as one versioned set; publish a lock/release manifest outside engine containers recording package IDs, SHA-256, tested engine revision and exact sibling versions. Don't change IDs for each release or assume the loader enforces that lock. Core and Sprites exported and activated together against the audit baseline; Sprites alone failed with the expected missing-Core diagnostic. Reload and the five-package matrix remain to be verified.

## Proposed file tree

This is the intended hand-written tree; paired `.imeta`, generated IDE projects, caches and built packages are omitted. Each package has its own `Settings.Project.inno` and `Settings.Build.inno`, with assembly definitions rooted as below. Within each leaf, keep one principal type per matching file and an explicit registration/IDs file for stable names.

```text
Documentation/
  RENDERING2D_REWRITE_DESIGN.md
  Acceptance/{UnityReference,PackageMatrix,AuthoringJourneys}.md
Packages/
  InnoPlugin.Rendering2D.Core/
    Settings.Project.inno
    Settings.Build.inno
    Assets/
      Runtime/
        Core.Runtime.iasmdef
        Camera/{Camera2D,OutputRouting2D}.cs
        Sorting/{SortingLayerSettings,SortingKey,SortingGroup2D,SortingResolver}.cs
        Rendering/{DrawItem2D,DrawSource2D,RenderPass2D,RenderFrame2D,RenderModel2D}.cs
        Pipelines/Default2D.irenderpipeline
      Editor/
        Authoring/{Core.Authoring.iasmdef,Scene2DMode,Scene2DTools,RectTool,SelectionBounds,SortingLayerEdits}
        Presentation/{Core.Presentation.iasmdef,Scene2DOverlay,InspectorFields2D,SortingGroupInspector,SortingLayersPage,Camera2DInspector}
  InnoPlugin.Rendering2D.Sprites/
    Settings.Project.inno
    Settings.Build.inno
    Assets/
      Runtime/
        Sprites.Runtime.iasmdef
        Assets/{SpriteAsset,SpriteAtlasAsset}.cs
        Components/{SpriteRenderer2D,SpriteMask2D}.cs
        Rendering/{SpriteDrawSource,SpriteGeometry,SpriteMaskPass}.cs
        Shaders/
      Editor/
        Authoring/{Sprites.Authoring.iasmdef,SpriteTextureSettings,SpriteChildContributor,SpriteAtlasImporter,SpriteRegionEdits,SpriteAtlasPacker}
        Presentation/{Sprites.Presentation.iasmdef,SpriteTextureInspector,SpriteEditorPanel,SpriteAtlasInspector,SpriteRendererInspector,SpriteMaskInspector}
  InnoPlugin.Rendering2D.Animation/
    Settings.Project.inno
    Settings.Build.inno
    Assets/
      Runtime/
        Animation.Runtime.iasmdef
        Assets/SpriteClipAsset.cs
        Playback/{SpriteClipPlayer2D,SpriteClipBinding,SpriteClipSampler}.cs
        Controller/{AnimatorControllerAsset,AnimatorState,AnimatorTransition,AnimatorParameter,AnimatorEvaluator,SpriteAnimator2D}.cs
      Editor/
        Authoring/{Animation.Authoring.iasmdef,ClipImporter,ClipEdits,ControllerImporter,ControllerEdits}
        Presentation/{Animation.Presentation.iasmdef,AnimationPanel,DopeSheetView,CurvesView,ClipInspector,ClipPlayerInspector,AnimatorPanel,AnimatorInspector,TransitionInspector}
  InnoPlugin.Rendering2D.Tilemap/
    Settings.Project.inno
    Settings.Build.inno
    Assets/
      Runtime/
        Tilemap.Runtime.iasmdef
        Assets/{TileAsset,RuleTileAsset,TileRule,TileRuleResolver}.cs
        Grid/{Grid2D,GridCoordinates,Tilemap2D,TilemapRenderer2D,TileDrawSource}.cs
      Editor/
        Authoring/{Tilemap.Authoring.iasmdef,TileImporter,RuleTileImporter,TilePaletteAsset,TilePaletteImporter,BrushSession,TilemapEdits}
        Presentation/{Tilemap.Presentation.iasmdef,GridInspector,TilemapInspector,TilemapRendererInspector,TileInspector,RuleTileInspector,TilePalettePanel}
  InnoPlugin.Rendering2D.Lighting/
    Settings.Project.inno
    Settings.Build.inno
    Assets/
      Runtime/
        Lighting.Runtime.iasmdef
        Components/{Light2D,ShadowCaster2D}.cs
        Settings/LightBlendStyles.cs
        Rendering/{LightPass2D,ShadowPass2D}.cs
        Shaders/
      Editor/
        Authoring/{Lighting.Authoring.iasmdef,LightShapeTool,ShadowOutlineTool}
        Presentation/{Lighting.Presentation.iasmdef,LightInspector,ShadowCasterInspector,LightBlendStylesPage}
Integration/
  Rendering2D.Workbench/
    Settings.Project.inno
    Settings.Build.inno
    Assets/{Scenes,Sprites,Animation,Tilemap,Lighting}
Tests/
  {Core,Sprites,Animation,Tilemap,Lighting}.Tests/
  Rendering2D.PackageIntegration.Tests/
Tools/
  {Build-Packages,Test-Authoring,Validate-Rendering2D}.{sh,ps1}
```

The tree is a design inventory, not a requirement to funnel each phase through a fixed set of filenames. Editor files use the repo's `.editor.cs` convention.

## Serialized sources and components

Use the engine's native file identity and serialization and explicit stable type IDs. Use one current format, not a legacy reader. A `ref<T>` is a persistent, scoped asset reference, not a plain string path; IDs for regions, layers, bindings and keys survive reorder and rename. Derived imports are not duplicate editable documents.

| Name | Extension | Purpose and serialized data |
|---|---|---|
| Sprite | None; sub-asset of a stock texture | Plugin-owned source metadata stores Single/Multiple, pixels per unit, mesh type/extrude and region GUIDs, names, rects, pivots, borders and outlines. The contributor emits independently addressable Sprite children without claiming the texture extension. |
| Sprite Atlas | `.ispriteatlas2d` | Packs textures or selected Sprite children into pages. Stores Master/Variant, master ref and scale, Include in Build, packing controls and texture settings. Emits pages and stable region UV/rotation maps; repacking preserves Sprite identity. Only expose platform overrides if deployment selects the intended artifact. |
| Animation Clip | `.ispriteclip2d` | Stores one playable clip: sample rate, duration, loop, bindings, typed frame keys, numeric tangent modes and events. Sprite references, flip and active state are stepped; color and supported Transform channels support curves. |
| Animator Controller | `.ianimatorcontroller` | Layers, typed parameters, entry/default state, state motions, transitions, conditions and exit times; include Any State, blend trees and layer weights for supported 2D bindings. Graph state and parameter IDs persist across rename and reorder. |
| Tile | `.itile2d` | Reusable cell content with sprite ref, tint, transform/locked fields and optional prefab. No collider field. |
| Rule Tile | `.iruletile2d` | Default tile output and ordered neighbor match rules with transform matching and fixed, deterministic random or animated Sprite outputs. No collider field. |
| Tile Palette | `.itilepalette2d` | Authoring-only grid layout, sparse palette cell→tile refs and presentation origin. Selecting a palette does not modify a scene. |

The following data is stored in existing scene, prefab or settings formats, not in new standalone asset types:

| Storage and types | Authored data |
|---|---|
| Scene/prefab / Grid, Tilemap | Grid: cell size/gap, layout (Rectangle, Hex, Isometric, Isometric Z as Y), swizzle. Tilemap: animated tile rate, tint, tile anchor, orientation/custom transform, cell size info and sparse signed cell coordinates mapped to tile refs and cell overrides. Persist cells through scene serialization; do not create a parallel primary Tilemap asset. |
| Scene/prefab / Renderers and sorting | Sprite Renderer: one region ref, color, flips, draw mode and size/threshold, material, Layer ID/order, sort point and mask interaction. Tilemap Renderer: traversal order, chunk/individual, culling bounds, material, sorting and mask controls. Sorting Group: Layer ID/order, Sort At Root. Sprite Mask: Sprite ref, cutoff, sort point and global or explicit back/front range. Sorting settings: permanent Default, ordered stable IDs plus display names. |
| Scene/prefab / Clip Player and Camera | Sprite Clip Player: clip reference, playback speed and play-on-start; runtime playback position is transient. Camera: orthographic size and output plus the minimum sorting controls needed for a scene. |
| Scene/prefab / Animator and lighting | Sprite Animator: controller reference, speed and parameter defaults. Light 2D: type, color/intensity, blend style, target sorting layers, shape/radii or Sprite input, falloff and shadows. Shadow Caster 2D: caster shape, casts shadows, self-shadow and optional renderer silhouette. Stable blend-style entries are project settings, not per-light assets. |

Use one explicit sort resolver for camera composition, Scene, previews and runtime: layer rank, order, sorting group, applicable sort point/distance and deterministic ties. A mask applies in its range and grouping scope, not merely because it was drawn first. Pass registration and stencil ownership are per output/generation. Player consumes cooked data only. Tile cell edits use sparse deltas and one History operation per stroke; unsupported grid/brush combinations surface a diagnostic, never silently paint the wrong cell.

## Unity authoring targets

All Inspectors use the same compact indentation and field grid, foldout plus icon/enable/name/menu where the host supports it, grouped diagnostics and preview, no spinner buttons or axis dividers. Fields keep full remaining width, drag-label edits coalesce into one Undo, mixed values are explicit, and read-only installed assets show why editing is disabled. Do not put fake toggles, secondary mini Inspectors, or duplicated generic host fields in custom content. Match Unity's hierarchy and workflow; measure both standard and narrow widths. Unity documentation provides the reference structures below; capture the actual editor screens and lock exact order for the pinned version before implementing.

| Surface | Unity interaction and proposed Inno layout |
|---|---|
| Sprite import Inspector | Mode → PPU → mesh/extrude → pivot → Sprite Editor button, then texture/preview and Apply/Revert; Multiple mode opens the region list in Sprite Editor. Preserve the stock texture controls. Expanded texture rows expose Sprite children; no companion creation step. |
| Sprite Editor | Top mode switch (Sprite Editor, Custom Outline), Slice dropdown with Automatic, Grid by Cell Size/Count and manual editing, Apply/Revert on right; main checkerboard canvas with zoom/pan and selected handles; region list and Name/Pivot/Position/Border fields; pivot handles/presets, border handles, editable render outline with Generate. No Custom Physics Shape mode. |
| Sprite Atlas Inspector | Type, Include in Build, packing controls, texture/platform settings that actually affect output, Objects for Packing list with drop zone, Pack Preview, page/region preview and warnings. Variant replaces object controls with Master Atlas/Scale. Import-derived pages are read-only. |
| Sprite Renderer | Sprite → Color → Flip X/Y → Draw Mode, reveal Size and adaptive threshold by mode → Mask Interaction / Sprite Sort Point and Material/Sorting controls grouped as in reference. Single sprite picker resolves atlas automatically, never a nested texture/atlas picker. |
| Sorting Group / Sorting Layers | Group: Sorting Layer, Order in Layer, Sort At Root. Project Settings > 2D > Sorting Layers: compact draggable list; add/remove, stable Default and rename, visibly report assigned layers on removal; rank changes do not rewrite refs. |
| Sprite Mask | Sprite → Alpha Cutoff → sort/range controls; custom range exposes Front and Back rows with Sorting Layer and Order. Preview affected interval and clipped sprite silhouettes; Inno layout for existing host settings remains under 2D. |
| Animation window / Clip Inspector | Top selection/clip dropdown, record/preview plus transport and frame; left Add Property + track tree; right ruler, marquee and Keys; bottom Dopesheet/Curves toggle. Select/drag/copy keys, insert Event, preview scene without dirtying it; frame snap and one Undo per drag. Clip Inspector: sample rate, loop, length/events summary and preview. |
| Sprite Clip Player Inspector | Clip reference, playback speed and Play On Start, with a clear link to open the clip in the Animation window. Show only single-clip controls; no controller placeholder. |
| Animator / Controller | Layers and Parameters tabs at left, state/transition graph in the center, host Inspector on the right. State fields include Motion and Speed; transition fields include Exit Time, Duration, Offset and Conditions. Support Entry, Exit, Any State, default-state selection and runtime state preview; blend trees support neutral parameters with 2D motion bindings. Animator component exposes Controller and supported playback options. |
| Grid / Tilemap / Renderer | Grid: Cell Size, Cell Gap, Cell Layout, Cell Swizzle. Tilemap: Animation Frame Rate, Color, Tile Anchor, Orientation, custom position/rotation/scale only when Custom, Info foldout. Renderer: Sort Order, Mode, chunk culling mode/bounds, Material, Sorting Layer and Order, Mask Interaction. |
| Tile | Sprite, Color, Transform/flags and optional prefab, then preview. No collider row. |
| Rule Tile | Default Sprite, then ordered rules with a clickable neighbor matrix, transform match, output mode and Sprite list. Preview matching and exercise rule edits against real adjacent cells; palette drops and brushes work with plain and rule tiles. |
| Tile Palette | Dockable window with palette dropdown/Create Palette, active editable Tilemap target and brush selector; Pick, Paint, Box Fill, Erase, Flood Fill, Select, Move and brush rotate/flip where meaningful. Grid/Gizmos visibility, Edit Palette toggle distinct from painting the scene, sprite drops create Tile assets into a chosen folder. Active Brush foldout is under its canvas, not the scene Tilemap Inspector. |
| Scene 2D / Camera | Native Scene editing mode: top 2D mode switch, Pivot/Center, local/world where relevant and compact Rect/transform/brush tools. Orthographic pan/zoom, frame selection, anchored resize handles, grid snapping and ghost strokes. Camera Inspector shows orthographic size and output without unrelated 3D settings. |
| Light 2D / Shadow Caster 2D | Light Type (Global, Freeform, Sprite or Spot), Blend Style, Color, Intensity, Target Sorting Layers, then type-specific shape, angles, falloff and shadows. Shadow Caster shows silhouette/custom shape, Casts Shadows and Self Shadows. Scene handles edit Freeform and caster outlines with one Undo per gesture. Compare lit sprites and tiles, mask interactions and overlapping lights in the same fixture. |

Reference manuals: [Sprite Editor](https://docs.unity3d.com/2022.3/Documentation/Manual/sprite-editor-use.html), [Atlas](https://docs.unity3d.com/2022.3/Documentation/Manual/SpriteAtlasWorkflow.html), [Sprite Renderer](https://docs.unity3d.com/2022.3/Documentation/Manual/class-SpriteRenderer.html), [Sorting Groups](https://docs.unity3d.com/2022.3/Documentation/Manual/class-SortingGroup.html), [Mask](https://docs.unity3d.com/2022.3/Documentation/Manual/class-SpriteMask.html), [Animation](https://docs.unity3d.com/2022.3/Documentation/Manual/AnimationEditorGuide.html), [Grid](https://docs.unity3d.com/2022.3/Documentation/Manual/class-Grid.html), [Tilemap](https://docs.unity3d.com/2022.3/Documentation/Manual/class-Tilemap.html), [Tile Palette](https://docs.unity3d.com/2022.3/Documentation/Manual/Tilemap-Palette.html).

## Extension seams and exact-parity limits

| Capability | Verified entry point and design implication |
|---|---|
| Asset import and picking | Adopt the proposed generic child-asset writer, contributor registration and catalog enumeration. Sprites contributes children to a stock TextureAsset; File Browser, picker, serialization and drag/drop use the same typed child identity. The companion Sprite Sheet is a bootstrap prototype, not a V1 fallback. |
| Inspector / panels / settings | `[EditorInspector]`, `EditorPanelContent`, `[EditorPanel]`, `AvaloniaEditorPanel`, `ProjectSettingEditor<T>`; current plugin demonstrates each presentation path. `AvaloniaPreviewControls` + `IEditorPreviewService` allow scoped previews. Host outer chrome stays host-owned; v1 plans plugin content, not an Inspector shell replacement. No shared timeline framework identified: build plugin-local controls with shared Core presentation styling, not an engine patch. |
| Main Scene viewport | Adopt the proposed per-viewport editing mode and input lifecycle in the host. Rendering2D owns orthographic projection, navigation, Rect Tool and brush semantics; the host owns routing, capture, selection, History and preview retirement. A separate Scene 2D panel is no longer the V1 target. |
| Rendering | `RenderStencilState` and the current `Rendering2DPipeline` demonstrate mask writes/tests, and viewport contributors already build an independent planar layer. This proves backend primitives are available, not that every Unity mask case works. Validate default materials, exact sorting/group ranges, per-camera stencil separation and layers across supported backends. |

## Implementation and acceptance sequence

1. **Freeze comparison and prove seams:** collect pinned Unity screenshots with equivalent fixtures. Core+Sprites bootstrap has separate exports and headless package activation evidence. After approval, land generic asset children and Scene editing modes on #129 and prove lookup, input, capture and retirement with independent fixtures.
2. **Core + Sprites vertical slice:** deterministic sorting/masking, stock texture child publication, Sprite Editor and atlas, Inspector layouts and native Scene 2D tools. Validate single vs multiple sprite, rename/repack stability, mixed selections, mask range, Ctrl/Shift input, shared Undo and save/reload.
3. **Tilemap, Animation and Lighting:** Tilemap adds Grid, signed sparse cells, Rule Tile and Palette. Animation adds key/curve editing, preview, single-clip playback and the controller/state graph. Lighting adds lights, shadows, settings and shape editing through the Core render graph. Prove canceled strokes, deterministic rule output and controller evaluation, sorting-layer light targeting and shadow ownership.
4. **Integrated acceptance:** use a fresh fixture, independent of FlappyBird. Validate all five packages and the supported subsets; compare Unity/Inno and test sorting, masking, transitions, rule painting, lighting and shadows across save/reopen and reload.
5. **Cut over after acceptance:** retire old package source registrations, monolithic project/assembly layout, old document/Inspector panels and fixture-specific settings, rather than running legacy and rewrite registrations simultaneously. Old particle/postprocess functionality remains in old releases, not a hidden compatibility package. Do not attempt migration in v1. Existing behavior tests that cover applicable mathematical or History invariants are ported to the new suites with equivalent assertions.

Use the engine's published `Build plugin` and `Build scripts` entries and `dotnet test` per package. Extend the existing Bash rewrite bootstrap check and its PowerShell counterpart to build the full DAG, stage packages and run the same integration matrix. Install shared dependencies once, as separate archives; inspect each archive for unexpected embedded plugins. Exercise Core + Sprites, that pair with Lighting or Animation, all five packages, and the full set with each package removed. Expect the engine's duplicate-ID diagnostic when a second Core is installed and the release lock's version-mismatch diagnostic when sibling artifacts come from different releases. Run independent-package, dependency failure, full install, reload/retirement, save/reopen, headless/no-Avalonia references, deterministic cooked output and player smoke tests. Automation checks that each gesture commits once and Escape restores unchanged state; rendering checkpoints cover occlusion, masking, tile ordering, clip playback, lights and shadows. Metal is the first smoke target; rerun on other supported native targets before claiming backend parity. Capture side-by-side Unity/Inno full-window evidence for every Inspector and workflow above at regular and narrow widths, including mixed/read-only/error states. Keep tests and written deviations with the release lock. The bootstrap Metal smoke is not visual evidence or runtime acceptance of the proposed features.
