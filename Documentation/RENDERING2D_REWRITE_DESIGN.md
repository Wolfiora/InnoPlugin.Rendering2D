# Rendering2D rewrite: Unity 2D authoring

Status: proposed design, not implemented. Reference: Unity 2022.3 LTS. Compare authoring workflows, field order, states and visual hierarchy; do not copy proprietary artwork or imply pixel parity before review. InnoEngine is read-only. Audit baseline: PR #129 at `7128f77a220e204d395cab9ebd33f5e789eb1734`.

## Scope and ownership

Rebuild the source models, runtime systems and authoring tools as one coherent 2D product, not a theme over the previous plugin. V1 includes Sprites, Atlas, Sprite Renderer, Sorting Group, Sprite Mask, Sorting Layers, 2D scene tools, Grid/Tilemap/Tile/Palette and sprite clip editing and playback. No Rigidbody, colliders, physics-shape editor or physics integration. No requirement to open FlappyBird, load previous scenes or convert old assets. No particle or post-processing rewrite in this milestone.

### Later (V2)

- **2D Lighting:** Light 2D and Shadow Caster.
- **Rule Tile:** neighbor-based rules and advanced palette brushes.
- **Animator state machine:** Unity uses its Animator Controller for 2D and 3D. The generic graph, parameters, transitions and blend trees belong at engine level, not in Rendering2D. V1 has no controller asset or state graph; it only edits and plays individual sprite clips.

### Package graph

Public package names are `InnoPlugin.Rendering2D.{Core,Sprites,Animation,Tilemap}`; proposed project/package IDs are `rendering-2d-{core,sprites,animation,tilemap}`.

| Package | Direct dependencies | Responsibility |
|---|---|---|
| Core | none | Camera and output routing, draw-item and pass contracts, sorting rules, shared 2D editor controls and Scene 2D workspace |
| Sprites | Core | Sprite source, atlas packing, Sprite Renderer and Sprite Mask |
| Animation | Core, Sprites | Sprite clip editing, sampling and single-clip playback |
| Tilemap | Core, Sprites | Grid, sparse Tilemaps, tiles, palettes and basic brush gestures |

```text
Sprites   → Core
Animation → Core, Sprites
Tilemap   → Core, Sprites
Core      → (none)
```

Arrows point to required packages. Core defines narrow interfaces for submitting sortable 2D items and registering render passes; it never consumes a concrete sprite or tile component. Tilemap submits through Core so masks can operate on the shared draw sequence. Install Core+Sprites as the minimum product; Animation and Tilemap can be installed independently of each other. Validate each optional package with its dependencies and all packages together. Each feature owns its asset registration and settings IDs. Presentation may use the host's shared Inspector primitives and one Core 2D tool/view kit; Authoring uses UI-neutral contracts and History; Runtime never references either editor assembly. No cross-package editor references unless to the shared Core toolkit.

### Packaging and versioning

Current repo is one source project with Runtime, Editor.Authoring and Avalonia Editor.Presentation assembly definitions and a single exported package. Existing importers produce native asset data plus named artifacts; the workspace tracks detached drafts, source fingerprints and History. Current code includes sprite batching/atlas slicing, timeline, standalone Tilemap/TileSet documents, stencil masking, camera, lights and shadows, particles and postprocessing. Its tests cover atlas slicing, animator lifecycle, animation and tile editing, validation and document lifetime. Treat that code and those tests as references and regression inputs, not as immutable APIs.

`BuildCommand.CreatePluginRequest` takes the ID from project identity. `PluginPackageBuilder` exports the writable project's sources and writes one manifest; multiple assembly definitions in one project do not generate multiple packages. Put a complete Inno project per package under `Packages/`; create stable project IDs through the engine's settings workflow. Stage the exact upstream packages into each dependent project's ignored `Plugins/` directory, run `InnoEngine.Build plugin --tools-target <target> --project <dir> --output <file.iplugin> --display-name <name> --dependencies <id,id>` (omit the dependency flag for Core), then install artifacts into a clean integration project's `Plugins/`. Export separate packages by default; `--include-dependencies` can embed dependencies for delivery, but is not the primary dependency model. Build in DAG order; confirm generated scripting references and package load, not just manifest generation. Mounts are read-only.

`PluginManifest` declares IDs and activation dependencies, not versions or semver ranges. Release all packages as one versioned set; publish a lock/release manifest outside engine containers recording package IDs, SHA-256, tested engine revision and exact sibling versions. Don't change IDs for each release or assume the loader enforces that lock. Validate no duplicates, missing dependencies and clean reactivation when installing an updated matched set. Packaging is code-audited, not exercised in this design pass.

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
        Authoring/{Core.Authoring.iasmdef,Scene2DTools,RectTool,SelectionBounds,SortingLayerEdits}
        Presentation/{Core.Presentation.iasmdef,Scene2DPanel,Scene2DOverlay,InspectorFields2D,SortingGroupInspector,SortingLayersPage,Camera2DInspector}
  InnoPlugin.Rendering2D.Sprites/
    Settings.Project.inno
    Settings.Build.inno
    Assets/
      Runtime/
        Sprites.Runtime.iasmdef
        Assets/{SpriteSheetAsset,SpriteAtlasAsset,SpriteReference,SpriteRegion}.cs
        Components/{SpriteRenderer2D,SpriteMask2D}.cs
        Rendering/{SpriteDrawSource,SpriteGeometry,SpriteMaskPass}.cs
        Shaders/
      Editor/
        Authoring/{Sprites.Authoring.iasmdef,SpriteSheetImporter,SpriteAtlasImporter,SpriteSheetEdits,SpriteAtlasPacker}
        Presentation/{Sprites.Presentation.iasmdef,SpriteSheetInspector,SpriteEditorPanel,SpriteAtlasInspector,SpriteRendererInspector,SpriteMaskInspector,SpritePicker}
  InnoPlugin.Rendering2D.Animation/
    Settings.Project.inno
    Settings.Build.inno
    Assets/
      Runtime/
        Animation.Runtime.iasmdef
        Assets/SpriteClipAsset.cs
        Playback/{SpriteClipPlayer2D,SpriteClipBinding,SpriteClipSampler}.cs
      Editor/
        Authoring/{Animation.Authoring.iasmdef,ClipImporter,ClipEdits}
        Presentation/{Animation.Presentation.iasmdef,AnimationPanel,DopeSheetView,CurvesView,ClipInspector,ClipPlayerInspector}
  InnoPlugin.Rendering2D.Tilemap/
    Settings.Project.inno
    Settings.Build.inno
    Assets/
      Runtime/
        Tilemap.Runtime.iasmdef
        Assets/TileAsset.cs
        Grid/{Grid2D,GridCoordinates,Tilemap2D,TilemapRenderer2D,TileDrawSource}.cs
      Editor/
        Authoring/{Tilemap.Authoring.iasmdef,TileImporter,TilePaletteAsset,TilePaletteImporter,BrushSession,TilemapEdits}
        Presentation/{Tilemap.Presentation.iasmdef,GridInspector,TilemapInspector,TilemapRendererInspector,TileInspector,TilePalettePanel}
Integration/
  Rendering2D.Workbench/
    Settings.Project.inno
    Settings.Build.inno
    Assets/{Scenes,Sprites,Animation,Tilemap}
Tests/
  {Core,Sprites,Animation,Tilemap}.Tests/
  Rendering2D.PackageIntegration.Tests/
Tools/
  {Build-Packages,Test-Authoring,Validate-Rendering2D}.{sh,ps1}
```

The tree is a design inventory, not a requirement to funnel each phase through a fixed set of filenames. Editor files use the repo's `.editor.cs` convention.

## Serialized sources and components

Use the engine's native file identity and serialization, explicit stable type IDs and a schema revision for new structured docs. Extend in place only with defined defaults or a versioned reader. For these sketches `ref<T>` means a persistent, scoped asset reference, not a plain string path; IDs for regions, layers, bindings and keys survive reorder and rename. Derived imports are immutable artifacts, not duplicate editable documents.

| Name | Extension | Purpose and serialized data |
|---|---|---|
| Sprite Sheet | `.ispritesheet2d` | Non-destructive import settings and named regions: texture reference, Single/Multiple, pixels per unit, mesh type/extrude, default pivot; regions keyed by GUID with name, rect in pixels, pivot, L/B/R/T borders and render-outline polygons. Emits region lookup and tight/full meshes. The PNG remains a regular texture. |
| Sprite Atlas | `.ispriteatlas2d` | Packs sheets or selected regions into pages. Stores Master/Variant, master ref and scale, Include in Build, packing controls and texture settings. Emits pages and stable region UV/rotation maps; repacking preserves sprite identity. Only expose platform overrides if deployment selects the intended artifact. |
| Animation Clip | `.ispriteclip2d` | Stores one playable clip: sample rate, duration, loop, bindings, typed frame keys, numeric tangent modes and events. Sprite references, flip and active state are stepped; color and supported Transform channels support curves. |
| Tile | `.itile2d` | Reusable cell content with sprite ref, tint, transform/locked fields and optional prefab. No collider field. |
| Tile Palette | `.itilepalette2d` | Authoring-only grid layout, sparse palette cell→tile refs and presentation origin. Selecting a palette does not modify a scene. |

The following data is stored in existing scene, prefab or settings formats, not in new standalone asset types:

| Storage and types | Authored data |
|---|---|
| Scene/prefab / Grid, Tilemap | Grid: cell size/gap, layout (Rectangle, Hex, Isometric, Isometric Z as Y), swizzle. Tilemap: animated tile rate, tint, tile anchor, orientation/custom transform, cell size info and sparse signed cell coordinates mapped to tile refs and cell overrides. Persist cells through scene serialization; do not create a parallel primary Tilemap asset. |
| Scene/prefab / Renderers and sorting | Sprite Renderer: one region ref, color, flips, draw mode and size/threshold, material, Layer ID/order, sort point and mask interaction. Tilemap Renderer: traversal order, chunk/individual, culling bounds, material, sorting and mask controls. Sorting Group: Layer ID/order, Sort At Root. Sprite Mask: Sprite ref, cutoff, sort point and global or explicit back/front range. Sorting settings: permanent Default, ordered stable IDs plus display names. |
| Scene/prefab / Clip Player and Camera | Sprite Clip Player: clip reference, playback speed and play-on-start; runtime playback position is transient. Camera: orthographic size and output plus the minimum sorting controls needed for a scene. |

Use one explicit sort resolver for camera composition, Scene, previews and runtime: layer rank, order, sorting group, applicable sort point/distance and deterministic ties. A mask applies in its range and grouping scope, not merely because it was drawn first. Pass registration and stencil ownership are per output/generation. Player consumes cooked data only. Tile cell edits use sparse deltas and one History operation per stroke; unsupported grid/brush combinations surface a diagnostic, never silently paint the wrong cell.

## Unity authoring targets

All Inspectors use the same compact indentation and field grid, foldout plus icon/enable/name/menu where the host supports it, grouped diagnostics and preview, no spinner buttons or axis dividers. Fields keep full remaining width, drag-label edits coalesce into one Undo, mixed values are explicit, and read-only installed assets show why editing is disabled. Do not put fake toggles, secondary mini Inspectors, or duplicated generic host fields in custom content. Match Unity's hierarchy and workflow; measure both standard and narrow widths. Unity documentation provides the reference structures below; capture the actual editor screens and lock exact order for the pinned version before implementing.

| Surface | Unity interaction and proposed Inno layout |
|---|---|
| Sprite import Inspector | Mode → PPU → mesh/extrude → pivot → Sprite Editor button, then texture/preview and Apply/Revert; Multiple mode exposes region list in Sprite Editor. Place stock texture compression/filtering on the texture's own Inspector unless real overrides are implemented. No manual two-file setup: Create Sprite Sheet from Texture copies the reference into a new companion asset, selects it and offers Sprite Editor. |
| Sprite Editor | Top mode switch (Sprite Editor, Custom Outline), Slice dropdown with Automatic, Grid by Cell Size/Count and manual editing, Apply/Revert on right; main checkerboard canvas with zoom/pan and selected handles; region list and Name/Pivot/Position/Border fields; pivot handles/presets, border handles, editable render outline with Generate. No Custom Physics Shape mode. |
| Sprite Atlas Inspector | Type, Include in Build, packing controls, texture/platform settings that actually affect output, Objects for Packing list with drop zone, Pack Preview, page/region preview and warnings. Variant replaces object controls with Master Atlas/Scale. Import-derived pages are read-only. |
| Sprite Renderer | Sprite → Color → Flip X/Y → Draw Mode, reveal Size and adaptive threshold by mode → Mask Interaction / Sprite Sort Point and Material/Sorting controls grouped as in reference. Single sprite picker resolves atlas automatically, never a nested texture/atlas picker. |
| Sorting Group / Sorting Layers | Group: Sorting Layer, Order in Layer, Sort At Root. Project Settings > 2D > Sorting Layers: compact draggable list; add/remove, stable Default and rename, visibly report assigned layers on removal; rank changes do not rewrite refs. |
| Sprite Mask | Sprite → Alpha Cutoff → sort/range controls; custom range exposes Front and Back rows with Sorting Layer and Order. Preview affected interval and clipped sprite silhouettes; Inno layout for existing host settings remains under 2D. |
| Animation window / Clip Inspector | Top selection/clip dropdown, record/preview plus transport and frame; left Add Property + track tree; right ruler, marquee and Keys; bottom Dopesheet/Curves toggle. Select/drag/copy keys, insert Event, preview scene without dirtying it; frame snap and one Undo per drag. Clip Inspector: sample rate, loop, length/events summary and preview. |
| Sprite Clip Player Inspector | Clip reference, playback speed and Play On Start, with a clear link to open the clip in the Animation window. Show only single-clip controls; no controller placeholder. |
| Grid / Tilemap / Renderer | Grid: Cell Size, Cell Gap, Cell Layout, Cell Swizzle. Tilemap: Animation Frame Rate, Color, Tile Anchor, Orientation, custom position/rotation/scale only when Custom, Info foldout. Renderer: Sort Order, Mode, chunk culling mode/bounds, Material, Sorting Layer and Order, Mask Interaction. |
| Tile | Sprite, Color, Transform/flags and optional prefab, then preview. No collider row. |
| Tile Palette | Dockable window with palette dropdown/Create Palette, active editable Tilemap target and brush selector; Pick, Paint, Box Fill, Erase, Flood Fill, Select, Move and brush rotate/flip where meaningful. Grid/Gizmos visibility, Edit Palette toggle distinct from painting the scene, sprite drops create Tile assets into a chosen folder. Active Brush foldout is under its canvas, not the scene Tilemap Inspector. |
| Scene 2D / Camera | Scene 2D panel: top 2D button, Pivot/Center, local/world control where meaningful, compact Rect/transform/brush tools; orthographic planar pan/zoom, frame selection, anchored resize handles and grid snapping; show ghost strokes and preserve selected object identity. Camera Inspector exposes orthographic size and output without unrelated 3D sky/physical camera settings. |

Reference manuals: [Sprite Editor](https://docs.unity3d.com/2022.3/Documentation/Manual/sprite-editor-use.html), [Atlas](https://docs.unity3d.com/2022.3/Documentation/Manual/SpriteAtlasWorkflow.html), [Sprite Renderer](https://docs.unity3d.com/2022.3/Documentation/Manual/class-SpriteRenderer.html), [Sorting Groups](https://docs.unity3d.com/2022.3/Documentation/Manual/class-SortingGroup.html), [Mask](https://docs.unity3d.com/2022.3/Documentation/Manual/class-SpriteMask.html), [Animation](https://docs.unity3d.com/2022.3/Documentation/Manual/AnimationEditorGuide.html), [Grid](https://docs.unity3d.com/2022.3/Documentation/Manual/class-Grid.html), [Tilemap](https://docs.unity3d.com/2022.3/Documentation/Manual/class-Tilemap.html), [Tile Palette](https://docs.unity3d.com/2022.3/Documentation/Manual/Tilemap-Palette.html).

## Extension seams and exact-parity limits

| Capability | Verified entry point and design implication |
|---|---|
| Asset import and picking | `AssetImporter<T>`, `AssetImportWriter<T>`, creation templates and current native document providers support plugin source types; `TextureAssetImporter` already owns PNG/JPG/TGA/HDR and `AssetImporterRegistry` throws on duplicate extensions. `AssetImportWriter.SetAsset` permits one managed asset and named artifacts, not Unity's independently addressable Sprite sub-assets under a PNG. **Parity limitation:** native host import/picker/Project tree cannot behave exactly like Unity. Use scoped region refs plus plugin sprite picker and generated companion sheet. No reflection or overriding built-in importer. |
| Inspector / panels / settings | `[EditorInspector]`, `EditorPanelContent`, `[EditorPanel]`, `AvaloniaEditorPanel`, `ProjectSettingEditor<T>`; current plugin demonstrates each presentation path. `AvaloniaPreviewControls` + `IEditorPreviewService` allow scoped previews. Host outer chrome stays host-owned; v1 plans plugin content, not an Inspector shell replacement. No shared timeline framework identified: build plugin-local controls with shared Core presentation styling, not an engine patch. |
| Main Scene viewport | `EditorViewportContributor` supplies planarity, request composition, gizmos and click input; `AvaloniaViewport` dispatches the contributor click, not full pointer capture/move/up/cancel. `EditorViewportToolSession` is exported but no built-in viewport consumer was found. **Parity limitation:** do not promise dragging brushes, Rect Tool, or mounting Unity-style controls in the stock Scene toolbar. Minimum alternative: a dockable **Scene 2D** panel owns its preview surface and pointer/tool session while using the actual scene, selection, actions and History. Prototype real viewport-to-world projection, capture/rollback, and preview retirement early; if any required input path is unavailable on exported APIs, stop rather than replacing the engine Scene infrastructure. |
| Rendering | `RenderStencilState` and the current `Rendering2DPipeline` demonstrate mask writes/tests, and viewport contributors already build an independent planar layer. This proves backend primitives are available, not that every Unity mask case works. Validate default materials, exact sorting/group ranges, per-camera stencil separation and layers across supported backends. |

## Implementation and acceptance sequence

1. **Freeze comparison and prove seams:** collect pinned Unity screenshots with equivalent fixtures. Export/install Core+Sprites as two packages; prove one-way assembly references and clean headless authoring. Prototype Scene 2D draw/input/retirement and sprite sheet picking against the locked engine revision. Record any interaction that cannot meet its native-surface requirement.
2. **Core + Sprites vertical slice:** deterministic sorting/masking, sprite sheet importer/editor and atlas, Inspector layouts and scoped Scene tools. Validate single vs multiple sprite, rename/repack stability, mixed selections, mask range, Ctrl/Shift input, shared Undo and save/reload.
3. **Tilemap and Animation:** work independently after Core/Sprites. Tilemap gets signed sparse cells, Grid conversions, basic tiles and the Tile Palette paint workflow. Animation gets clips, key/curve manipulation, scrubbing, preview and single-clip playback. Prove stroke replay/cancellation and deterministic clip playback.
4. **Integrated acceptance:** use a fresh fixture, independent of FlappyBird. Validate all four packages together and the supported package subsets, collect Unity/Inno comparisons, and test sorting, masking, playback and painting across save/reopen and reload.
5. **Cut over after acceptance:** retire old package source registrations, monolithic project/assembly layout, old document/Inspector panels and fixture-specific settings, rather than running legacy and rewrite registrations simultaneously. Old particle/postprocess functionality remains in old releases, not a hidden compatibility package. Do not attempt migration in v1. Existing behavior tests that cover applicable mathematical or History invariants are ported to the new suites with equivalent assertions.

Use the engine's published `Build plugin` and `Build scripts` entries and `dotnet test` per new test project; update `Tools/Validate-Rendering2D.sh` and its PowerShell counterpart to build the DAG, stage packages and run the same opt-in integration matrix. Run independent-package, dependency failure, full install, reload/retirement, save/reopen, headless/no-Avalonia references, deterministic cooked output and player smoke tests. Automation checks each gesture commits once and Escape restores unchanged state; rendering checkpoints cover occlusion, masking, tile ordering and clip playback. Metal is the first smoke target; rerun on other supported native targets before claiming backend parity. Capture side-by-side Unity/Inno full-window evidence for every Inspector and workflow above at regular and narrow widths, including mixed/read-only/error states; verify controls work, not just render. Keep tests and written deviations with the release lock. No visual or runtime validation was performed for this design.
