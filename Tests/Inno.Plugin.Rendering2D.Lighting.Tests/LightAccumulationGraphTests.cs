using System;
using System.IO;
using System.Linq;
using Inno.Adapter.Modules.DotNet;
using Inno.Adapter.Serialization.DotNet;
using Inno.Core.Graphs;
using Inno.Core.Serialization;
using Inno.Rendering.Shaders;
using Inno.Runtime;
using Inno.Scripting.Compiler;
using Xunit;

namespace Inno.Plugin.Rendering2D.Lighting.Tests;

public sealed class LightAccumulationGraphTests
{
    [Fact]
    public void FragmentStageOutputsMatchTheirGraphConnections()
    {
        using EngineHost host = new EngineHostBuilder().UseMetadataSources(
            new DotNetAssemblyCatalogSource(
                typeof(ScriptAssemblyDefinitionAsset).Assembly,
                typeof(ShaderGraphDocument).Assembly
            ),
            new ReflectionTypeCatalogSource(),
            new ReflectionSerializationMetadataSource()
        ).Build();
        string path = Path.Combine(AppContext.BaseDirectory, "LightAccumulation.ishader");
        GraphDocument graph = GraphDocumentCodec.Decode(
            File.ReadAllBytes(path),
            host.serialization
        );
        GraphNodeRecord fragment = graph.FindNode(new GraphNodeID("Fragment"))!;
        ShaderGraphStageSettings stage = ShaderGraphDocument.Read<ShaderGraphStageSettings>(
            fragment,
            ShaderGraphDocument.SETTINGS_KEY,
            new(),
            host.serialization,
            SerializationContext.empty
        );
        var connections = graph.edges
            .Where(edge => edge.input.nodeID == fragment.id)
            .GroupBy(edge => edge.input.portID.value, System.StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), System.StringComparer.Ordinal);
        string[] outputs = stage.outputs
            .Select(static output => output.id)
            .OrderBy(static id => id, System.StringComparer.Ordinal)
            .ToArray();
        string[] connected = connections.Keys
            .OrderBy(static id => id, System.StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(outputs, connected);
        Assert.All(connections.Values, count => Assert.Equal(1, count));
    }
}
