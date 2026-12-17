using System;
using System.IO;
using System.Linq;
using Xunit;
using Inno.Adapter.Modules.DotNet;
using Inno.Adapter.Serialization.DotNet;
using Inno.Assets;
using Inno.Assets.Pipeline;
using Inno.Core.Diagnostics;
using Inno.Core.Identity;
using Inno.Core.Input;
using Inno.Core.Logging;
using Inno.Core.Serialization;
using Inno.Editor.Assets;
using Inno.Editor.Core;
using Inno.Editor.Interactions;
using Inno.Extensibility.Modules;
using Inno.Extensibility.Types;

namespace Inno.Plugin.Rendering2D.Tests;

public sealed class DocumentLifecycleTests
{
    [Fact]
    public void ReplacingTheEditorRetainsDirtyNativeDraftsAndTheirSavedBaseline()
    {
        string root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Rendering2D-Documents-" + Guid.NewGuid().ToString("N")));
        string sources = Path.Combine(root, "Assets");
        Directory.CreateDirectory(sources);
        try
        {
            using var modules = new ModuleHost(new ModuleHostOptions
            {
                catalogSource = new DotNetAssemblyCatalogSource(typeof(DocumentLifecycleTests).Assembly)
            });
            modules.Register("Rendering2D.Tests.Runtime", [typeof(SpriteAnimation2DAsset).Assembly]);
            modules.Register("Rendering2D.Tests.Editor", [typeof(Rendering2DAssetDocumentProvider).Assembly]);
            using var types = new TypeCatalog(modules, new ReflectionTypeCatalogSource());
            types.Rebuild();
            using var serialization = new SerializationRegistry(types, new ReflectionSerializationMetadataSource());
            using var diagnostics = new DiagnosticHub();
            using var logs = new LogRouter();
            using var identities = new IdentityAllocator();
            using IDisposable identityScope = identities.EnterScope();
            AssetPipelineOptions options = AssetPipelineOptions.Create(sources, Path.Combine(root, "Library")) with
            {
                enableFileSystemWatcher = false
            };
            using var pipeline = new AssetPipeline(modules, types, serialization, identities, diagnostics, logs, options);
            AssetPath path = AssetPath.Project("Flight.ispriteanimation2d");
            AssetPath map = AssetPath.Project("Map.itilemap2d");
            using (new AssetExecutionContext().EnterScope(pipeline))
            {
                Assert.True(Rendering2DAssets.SaveAnimation(path, new SpriteAnimation2DAsset()));
                Assert.True(Rendering2DAssets.SaveTilemap(map, new Tilemap2DAsset()));
            }

            var context = new EditorContext(root, new EditorKeyboardPolicy(KeyModifier.Control, "Ctrl"));
            using var runtime = new EditorInteractionRuntime(context, types, logs, [types, identities, serialization], moduleIDs: []);
            runtime.Start();
            IEditorDocumentService documents = runtime.interactions.documents;
            EditorDocumentContext retained;
            byte[] baseline;
            byte[] replacement;
            using AssetDraftDocuments<byte[]> maps = Documents(".itilemap2d", "maps");
            maps.Start();
            using (AssetDraftDocuments<byte[]> animations = Documents(".ispriteanimation2d", "animations"))
            {
                animations.Start();
                Guid id = animations.Open(path);
                retained = Assert.Single(documents.documents);
                Assert.Equal("Flight.ispriteanimation2d", retained.title);
                AssetDraftAssignment draft = animations.CaptureDraft(id);
                baseline = draft.data;
                var provider = new Rendering2DAssetDocumentProvider();
                AssetEditorPage page = Present(provider, draft, new AssetEditorInput());
                string add = Assert.Single(page.items, item => item.label == "Add Clip").id;
                replacement = Assert.IsType<byte[]>(Present(provider, draft, new AssetEditorInput(add, "click")).replacement);
                draft.data = replacement;
                EditorActionResult edit = animations.ApplyEdit(new AssetDraftEdit { entries = [draft] }, null, default);
                Assert.True(edit.succeeded, edit.message);
                Assert.True(retained.isDirty);
                _ = maps.Open(map);
            }
            Assert.False(retained.isProviderAvailable);

            // The replacement editor receives the host's draft even while its source is unavailable.
            string source = Path.Combine(sources, path.localPath);
            File.Move(source, source + ".pending");
            using AssetDraftDocuments<byte[]> restored = Documents(".ispriteanimation2d", "animations");
            restored.Start();
            Assert.True(retained.isProviderAvailable);
            Assert.True(retained.isDirty);
            Assert.Equal(2, documents.documents.Count);
            AssetDraftAssignment current = restored.CaptureDraft(retained.assetID);
            Assert.Equal(replacement, current.data);
            AssetEditorPage reopened = Present(new Rendering2DAssetDocumentProvider(), current, new AssetEditorInput());
            Assert.Contains(reopened.items, item => item.label == "Name" && item.value == "Idle");
            Assert.Null(reopened.replacement);
            File.Move(source + ".pending", source);
            Assert.Equal(baseline, File.ReadAllBytes(source));

            AssetDraftDocuments<byte[]> Documents(
                string extension,
                string name
            ) => new(pipeline, serialization, runtime.interactions, name, name, extension, name, bytes => bytes, bytes => bytes);

            AssetEditorPage Present(
                Rendering2DAssetDocumentProvider provider,
                AssetDraftAssignment draft,
                AssetEditorInput input
            ) {
                using var scope = new AuthoringAssetScope(types, serialization, []);
                var request = new AssetEditorRequest(
                    draft.assetID,
                    types.GetTypeRef(typeof(SpriteAnimation2DAsset)).stableID,
                    draft.revision,
                    draft.data,
                    false,
                    [],
                    [],
                    input
                );
                return provider.Edit(new AssetEditorFrame(request, scope));
            }
        }
        finally
        {
            string temporaryRoot = Path.GetFullPath(Path.GetTempPath());
            Assert.StartsWith(temporaryRoot, root, StringComparison.OrdinalIgnoreCase);
            Directory.Delete(root, recursive: true);
        }
    }
}
