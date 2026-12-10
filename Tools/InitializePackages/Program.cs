using System;
using System.IO;
using System.Linq;
using Inno.Adapter.Modules.DotNet;
using Inno.Adapter.Serialization.DotNet;
using Inno.Assets;
using Inno.Assets.Pipeline;
using Inno.Core.Identity;
using Inno.Core.Graphs;
using Inno.Core.IO;
using Inno.Core.Serialization;
using Inno.Core.Settings;
using Inno.Runtime;
using Inno.Rendering.Shaders;
using Inno.Scripting.Compiler;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: InitializePackages <Rendering2D repo directory>");
    return 2;
}

using EngineHost host = new EngineHostBuilder().UseMetadataSources(
    new DotNetAssemblyCatalogSource(
        typeof(ScriptAssemblyDefinitionAsset).Assembly,
        typeof(ShaderGraphDocument).Assembly
    ),
    new ReflectionTypeCatalogSource(),
    new ReflectionSerializationMetadataSource()
).Build();

string packages = Path.Combine(Path.GetFullPath(args[0]), "Packages");
Initialize("Core", []);
Initialize("Sprites", ["Inno.Rendering2D.Core.Runtime"]);
Initialize("Lighting", ["Inno.Rendering2D.Core.Runtime"]);
return 0;

void Initialize(
    string feature,
    string[] references
) {
    string project = Path.Combine(packages, "InnoPlugin.Rendering2D." + feature);
    string assetsRoot = Path.Combine(project, "Assets");
    if (feature == "Lighting")
    {
        const string shader = "Shaders/Pipeline/Lighting/LightAccumulation.ishader";
        string destination = Path.Combine(assetsRoot, shader);
        string source = Path.Combine(Path.GetFullPath(args[0]), "Assets", shader);
        GraphDocument graph = GraphDocumentCodec.Decode(File.ReadAllBytes(source), host.serialization);
        GraphNodeRecord fragment = graph.FindNode(new GraphNodeID("Fragment"))!;
        var context = SerializationContext.empty;
        var stage = ShaderGraphDocument.Read<ShaderGraphStageSettings>(
            fragment, ShaderGraphDocument.SETTINGS_KEY, new(), host.serialization, context);
        stage.outputs = stage.outputs.Where(output => output.id != "color1").ToArray();
        fragment.SetValue(ShaderGraphDocument.SETTINGS_KEY, ShaderGraphDocument.Encode(stage, host.serialization, context));
        foreach (GraphEdgeRecord edge in graph.edges.Where(
            edge => edge.input.nodeID == fragment.id && edge.input.portID.value == "color1"
        ).ToArray())
        {
            graph.RemoveEdge(edge.id);
        }
        string[] outputs = stage.outputs.Select(static output => output.id).ToArray();
        string[] connections = graph.edges
            .Where(edge => edge.input.nodeID == fragment.id)
            .Select(static edge => edge.input.portID.value)
            .ToArray();
        if (outputs.Length != connections.Length
            || outputs.Distinct(StringComparer.Ordinal).Count() != outputs.Length
            || connections.Distinct(StringComparer.Ordinal).Count() != connections.Length
            || !outputs.ToHashSet(StringComparer.Ordinal).SetEquals(connections)
        ) {
            throw new InvalidOperationException("Light accumulation stage outputs must match their graph connections.");
        }
        File.WriteAllBytes(destination, GraphDocumentCodec.Encode(graph, host.serialization));
    }
    string library = Path.Combine(project, "Library", "InitializePackages");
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
    if (feature is "Core" or "Sprites")
    {
        WriteDefinition(
            Path.Combine(assetsRoot, "Editor", "Authoring", feature + ".Authoring.iasmdef"),
            new ScriptAssemblyDefinitionAsset(
                "Inno.Rendering2D." + feature + ".Editor.Authoring",
                ScriptAssemblyScope.Editor,
                ["Inno.Rendering2D." + feature + ".Runtime"]
            )
        );
    }
    if (feature is "Core" or "Sprites")
    {
        WriteDefinition(
            Path.Combine(assetsRoot, "Editor", "Presentation", feature + ".Presentation.iasmdef"),
            new ScriptAssemblyDefinitionAsset(
                "Inno.Rendering2D." + feature + ".Editor.Presentation",
                ScriptAssemblyScope.Editor,
                feature == "Core"
                    ? ["Inno.Rendering2D.Core.Runtime"]
                    :
                [
                    "Inno.Rendering2D.Sprites.Runtime",
                    "Inno.Rendering2D.Sprites.Editor.Authoring",
                    "Inno.Rendering2D.Core.Runtime"
                ],
                editorPresentation: true
            ),
            overwrite: feature == "Sprites"
        );
    }

    void WriteDefinition(
        string path,
        ScriptAssemblyDefinitionAsset definition,
        bool overwrite = false
    ) {
        if (overwrite || !File.Exists(path))
        {
            File.WriteAllBytes(
                path,
                assets.CreateSourceStore().Encode(definition)
            );
        }
    }
}
