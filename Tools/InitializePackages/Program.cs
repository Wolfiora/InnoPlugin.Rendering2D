using System;
using System.IO;
using Inno.Adapter.Modules.DotNet;
using Inno.Adapter.Serialization.DotNet;
using Inno.Assets;
using Inno.Assets.Pipeline;
using Inno.Core.Identity;
using Inno.Core.IO;
using Inno.Core.Settings;
using Inno.Runtime;
using Inno.Scripting.Compiler;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: InitializePackages <Rendering2D repo directory>");
    return 2;
}

using EngineHost host = new EngineHostBuilder().UseMetadataSources(
    new DotNetAssemblyCatalogSource(typeof(ScriptAssemblyDefinitionAsset).Assembly),
    new ReflectionTypeCatalogSource(),
    new ReflectionSerializationMetadataSource()
).Build();

string packages = Path.Combine(Path.GetFullPath(args[0]), "Packages");
Initialize("Core", []);
Initialize("Sprites", ["Inno.Rendering2D.Core.Runtime"]);
return 0;

void Initialize(
    string feature,
    string[] references
) {
    string project = Path.Combine(packages, "InnoPlugin.Rendering2D." + feature);
    string assetsRoot = Path.Combine(project, "Assets");
    string library = Path.Combine(project, "Library");
    var identities = new IdentityAllocator();
    using AssetPipeline assets = new(
        host.modules,
        host.types,
        host.serialization,
        identities,
        host.diagnostics,
        host.logs,
        AssetPipelineOptions.Create(assetsRoot, library) with { enableFileSystemWatcher = false }
    );
    string settingsPath = Path.Combine(project, "Settings.Project.inno");
    var defaultID = new ProjectID("rendering-2d-" + feature.ToLowerInvariant());
    using ProjectSettingsStore settings = new(
        new FileByteDocumentStore(settingsPath),
        host.types,
        host.serialization,
        ProjectID.FromName(Path.GetFileName(project)),
        AssetSerializationContext.Create(assets)
    );
    if (!File.Exists(settingsPath))
    {
        settings.Rebuild([]);
        settings.SetProjectOverride(
            ProjectIdentitySettings.settingID,
            new ProjectIdentitySettings { projectId = defaultID.value },
            []
        );
    }
    WriteDefinition(
        Path.Combine(assetsRoot, "Runtime", feature + ".Runtime.iasmdef"),
        new ScriptAssemblyDefinitionAsset(
            "Inno.Rendering2D." + feature + ".Runtime",
            ScriptAssemblyScope.Runtime,
            references
        )
    );
    if (feature == "Sprites")
    {
        WriteDefinition(
            Path.Combine(assetsRoot, "Editor", "Authoring", "Sprites.Authoring.iasmdef"),
            new ScriptAssemblyDefinitionAsset(
                "Inno.Rendering2D.Sprites.Editor.Authoring",
                ScriptAssemblyScope.Editor,
                ["Inno.Rendering2D.Sprites.Runtime"]
            )
        );
    }

    void WriteDefinition(
        string path,
        ScriptAssemblyDefinitionAsset definition
    ) {
        if (!File.Exists(path))
        {
            File.WriteAllBytes(
                path,
                assets.CreateSourceStore().Encode(definition)
            );
        }
    }
}
