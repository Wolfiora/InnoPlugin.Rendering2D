using System;
using System.IO;
using Inno.Assets;
using Inno.Adapter.Modules.DotNet;
using Inno.Core.Identity;
using Inno.Core.Input;
using Inno.Core.Logging;
using Inno.Editor.Core;
using Inno.Editor.Interactions;
using Inno.Extensibility.Modules;
using Inno.Extensibility.Types;
using Xunit;

namespace Inno.Plugin.Rendering2D.Tests;

public sealed class DocumentLifecycleTests
{
    [Fact]
    public void ProviderRegistrationPreservesNeutralDraftsWithoutReadingCandidateAssets()
    {
        string root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Rendering2D-Documents-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(Path.Combine(root, "Assets"));
        try
        {
            using var modules = new ModuleHost(new ModuleHostOptions
            {
                catalogSource = new DotNetAssemblyCatalogSource(typeof(DocumentLifecycleTests).Assembly)
            });
            using var types = new TypeCatalog(modules, new ReflectionTypeCatalogSource());
            using var logs = new LogRouter();
            var identities = new IdentityAllocator();
            var context = new EditorContext(root, new EditorKeyboardPolicy(KeyModifier.Control, "Ctrl"));
            using var runtime = new EditorInteractionRuntime(context, types, logs, [types, identities]);
            runtime.Start();
            IEditorDocumentService documents = runtime.interactions.documents;
            IDisposable placeholder = documents.RegisterProvider(new PendingProvider());
            EditorDocumentContext retained = documents.Open("Assets/Flight.ispriteanimation2d", Guid.NewGuid());
            retained.SetViewParameter("draft", "frozen neutral draft");
            retained.SetViewParameter("baseline", "frozen neutral baseline");
            documents.SetDirty(retained.documentID);
            placeholder.Dispose();

            // There is deliberately no Asset Pipeline or native UI context during registry activation.
            using (var first = new Rendering2DAssetDocumentModule())
            {
                first.Start(context);
                Assert.True(retained.isProviderAvailable);
                Assert.True(retained.isDirty);
                Assert.Equal("frozen neutral draft", retained.viewParameters["draft"]);
                Assert.Equal("Flight", retained.title);
                _ = documents.Open("Assets/Map.itilemap2d", Guid.NewGuid());
                string installedPath = new AssetPath(
                    new AssetSourceID("installed"),
                    "Assets/Flight.ispriteanimation2d"
                ).ToString();
                Assert.Throws<InvalidOperationException>(() => documents.Open(installedPath));
                first.Stop(context);
                Assert.False(retained.isProviderAvailable);
            }

            using var replacement = new Rendering2DAssetDocumentModule();
            replacement.Start(context);
            Assert.True(retained.isProviderAvailable);
            Assert.Equal(2, documents.documents.Count);
            Assert.Equal("frozen neutral baseline", retained.viewParameters["baseline"]);
            replacement.Stop(context);
        }
        finally
        {
            string temporaryRoot = Path.GetFullPath(Path.GetTempPath());
            Assert.StartsWith(temporaryRoot, root, StringComparison.OrdinalIgnoreCase);
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class PendingProvider : EditorDocumentProvider
    {
        public override string id => Rendering2DIds.assetDocumentProvider;
        public override bool CanOpen(string assetPath) => assetPath.EndsWith(".ispriteanimation2d", StringComparison.Ordinal);
        public override bool supportsRevert => false;
        public override bool Save(EditorDocumentContext context) => throw new InvalidOperationException("Candidate assets are unavailable.");
        public override bool Revert(EditorDocumentContext context) => throw new InvalidOperationException("Candidate assets are unavailable.");
    }

}
