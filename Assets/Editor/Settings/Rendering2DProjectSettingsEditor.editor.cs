using System;
using System.Collections.Generic;
using System.Linq;
using InnoEditor.Assets;
using InnoEngine.Assets;
using InnoEngine.Rendering;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Presents renderer limits, pipeline selection and sorting layers in the staged Project Settings document.
/// </summary>
[ElementEditor(typeof(Rendering2DProjectSettings))]
public sealed class Rendering2DProjectSettingsEditor : IElementEditor
{
    private const string RENDERER = "Project/Rendering/2D/Renderer";
    private const string SORTING_LAYERS = "Project/Rendering/2D/Sorting Layers";
    private Guid m_draft;
    private string m_pipelineError = string.Empty;
    private string m_layerError = string.Empty;
    private string m_newName = "Layer";
    private int m_newOrder;

    /// <inheritdoc/>
    public IReadOnlyList<string> sections { get; } = [RENDERER, SORTING_LAYERS];

    /// <inheritdoc/>
    public AssetEditorPage Edit(
        AssetEditorFrame frame,
        object element
    ) {
        Rendering2DProjectSettings setting = (Rendering2DProjectSettings)element;
        if (m_draft != frame.assetID)
        {
            m_draft = frame.assetID;
            m_pipelineError = string.Empty;
            m_layerError = string.Empty;
            m_newName = "Layer";
            m_newOrder = 0;
        }
        var ui = new InspectorContext(frame);
        bool changed = frame.section switch
        {
            RENDERER => Renderer(frame, ui, setting),
            SORTING_LAYERS => SortingLayers(ui, setting),
            _ => throw new InvalidOperationException("Unknown 2D settings section.")
        };
        return ui.Complete(changed ? frame.EncodeElement(setting) : null);
    }

    private bool Renderer(
        AssetEditorFrame frame,
        InspectorContext ui,
        Rendering2DProjectSettings setting
    ) {
        ui.Label("Configure project-wide 2D rendering pipeline and batching limits.");
        InspectorProperty pipeline = ui.Property(nameof(setting.pipeline), "Pipeline");
        RenderPipelineAsset? candidate = pipeline.Get<RenderPipelineAsset?>();
        bool requested = ui.Asset(pipeline.label, ref candidate);
        if (ui.Button("Use Plugin Default Pipeline"))
        {
            string bundled = AssetPath.Source("Pipelines/Default2D.irenderpipeline").ToString();
            AssetEditorChoice? choice = frame.Choices<RenderPipelineAsset>().FirstOrDefault(item => item.path == bundled);
            candidate = choice is null ? null : frame.Find<RenderPipelineAsset>(choice.id);
            requested = true;
        }
        if (requested)
        {
            if (candidate is null || candidate.pipelineTypeId != Rendering2DIds.pipeline)
            {
                m_pipelineError = "Choose a valid 2D Pipeline source.";
            }
            else
            {
                pipeline.Set(candidate);
                m_pipelineError = string.Empty;
            }
        }
        if (m_pipelineError.Length != 0)
        {
            ui.Label(m_pipelineError);
        }
        ui.Edit(ui.Property(nameof(setting.defaultPixelsPerUnit), "Default Pixels Per Unit"), minimum: 0.001);
        ui.Edit(ui.Property(nameof(setting.maximumQuadsPerFrame), "Maximum Quads Per Frame"), minimum: 1);
        ui.Edit(ui.Property(nameof(setting.maximumQuadsPerBatch), "Maximum Quads Per Batch"), minimum: 1);
        ui.Edit(ui.Property(nameof(setting.maximumTiledSpriteQuads), "Maximum Tiled Sprite Quads"), minimum: 1);
        return ui.changed;
    }

    private bool SortingLayers(
        InspectorContext ui,
        Rendering2DProjectSettings setting
    ) {
        ui.Label("Configure sorting-layer names and order. IDs are generated automatically as projectId.name.");
        var layers = new List<SortingLayer2DDefinition>(setting.sortingLayers);
        bool changed = false;
        try
        {
            for (int index = 0; index < layers.Count; index++)
            {
                SortingLayer2DDefinition layer = layers[index];
                ui.Heading(layer.name);
                string name = layer.name;
                int order = layer.order;
                bool edited = ui.Text("Name", ref name);
                edited |= ui.Integer("Order", ref order);
                if (edited)
                {
                    layers[index] = layer.With(name, order);
                    changed = true;
                }
                if (index > 0 && ui.Button("Remove", id: ui.NextID("Remove")))
                {
                    layers.RemoveAt(index--);
                    changed = true;
                }
            }
            _ = ui.Text("New Name", ref m_newName);
            _ = ui.Integer("New Order", ref m_newOrder);
            if (ui.Button("Add Sorting Layer"))
            {
                layers.Add(new SortingLayer2DDefinition(m_newName, m_newOrder));
                changed = true;
            }
            if (changed)
            {
                setting.SetSortingLayers(layers);
                m_layerError = string.Empty;
            }
        }
        catch (ArgumentException error)
        {
            m_layerError = error.Message;
            changed = false;
        }
        if (m_layerError.Length != 0)
        {
            ui.Label(m_layerError);
        }
        return changed;
    }
}
