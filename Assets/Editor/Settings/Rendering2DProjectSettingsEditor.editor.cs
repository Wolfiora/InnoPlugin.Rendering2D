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
public sealed class Rendering2DProjectSettingsEditor : IElementEditor
{
    private const string RENDERER = "Project/Rendering/2D/Renderer";
    private const string SORTING_LAYERS = "Project/Rendering/2D/Sorting Layers";
    private Guid m_draft;
    private string m_pipelinePath = string.Empty;
    private string m_pipelineError = string.Empty;
    private string m_layerError = string.Empty;
    private string m_newName = "Layer";
    private int m_newOrder;

    /// <inheritdoc/>
    public IReadOnlyList<Type> elementTypes { get; } = [typeof(Rendering2DProjectSettings)];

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
            m_pipelinePath = setting.pipeline?.assetPath.ToString() ?? string.Empty;
            m_pipelineError = string.Empty;
            m_layerError = string.Empty;
            m_newName = "Layer";
            m_newOrder = 0;
        }
        var form = new Rendering2DForm(frame);
        bool changed = frame.section switch
        {
            RENDERER => Renderer(frame, form, setting),
            SORTING_LAYERS => SortingLayers(form, setting),
            _ => throw new InvalidOperationException("Unknown 2D settings section.")
        };
        return new AssetEditorPage(form.items.ToArray(), changed ? frame.EncodeElement(setting) : null);
    }

    private bool Renderer(
        AssetEditorFrame frame,
        Rendering2DForm form,
        Rendering2DProjectSettings setting
    ) {
        form.Hint("Configure project-wide 2D rendering pipeline and batching limits.");
        form.Hint("Pipeline: " + (setting.pipeline?.name ?? "Not configured"));
        form.Hint("Use the bundled default, or enter a 2D Pipeline source path.");
        _ = form.Text("Pipeline Source", ref m_pipelinePath);
        IReadOnlyList<AssetEditorChoice> choices = frame.Choices<RenderPipelineAsset>();
        string bundled = AssetPath.Project("Pipelines/Default2D.irenderpipeline").WithCallerSource().ToString();
        bool changed = Assign("assign", "Assign Pipeline", m_pipelinePath);
        changed |= Assign("default", "Use Plugin Default Pipeline", bundled);
        if (m_pipelineError.Length != 0)
        {
            form.Hint(m_pipelineError);
        }
        float scale = setting.defaultPixelsPerUnit;
        if (form.Float("Default Pixels Per Unit", ref scale, 0.001f))
        {
            setting.defaultPixelsPerUnit = scale;
            changed = true;
        }
        int frameLimit = setting.maximumQuadsPerFrame;
        if (form.Integer("Maximum Quads Per Frame", ref frameLimit, 1))
        {
            setting.maximumQuadsPerFrame = frameLimit;
            changed = true;
        }
        int batchLimit = setting.maximumQuadsPerBatch;
        if (form.Integer("Maximum Quads Per Batch", ref batchLimit, 1))
        {
            setting.maximumQuadsPerBatch = batchLimit;
            changed = true;
        }
        int tileLimit = setting.maximumTiledSpriteQuads;
        if (form.Integer("Maximum Tiled Sprite Quads", ref tileLimit, 1))
        {
            setting.maximumTiledSpriteQuads = tileLimit;
            changed = true;
        }
        return changed;

        bool Assign(
            string id,
            string label,
            string path
        ) {
            AssetEditorChoice? choice = choices.FirstOrDefault(item => string.Equals(item.path, path, StringComparison.Ordinal));
            form.items.Add(new AssetEditorItem(id, "button", label, assetID: choice?.id ?? Guid.Empty));
            if (form.input.control != id || form.input.value != "click")
            {
                return false;
            }
            RenderPipelineAsset? candidate = choice is null ? null : frame.Find<RenderPipelineAsset>(choice.id);
            if (candidate is null || candidate.pipelineTypeId != Rendering2DIds.pipeline)
            {
                m_pipelineError = "Choose a valid 2D Pipeline source.";
                return false;
            }
            setting.pipeline = candidate;
            m_pipelinePath = candidate.assetPath.ToString();
            m_pipelineError = string.Empty;
            return true;
        }
    }

    private bool SortingLayers(
        Rendering2DForm form,
        Rendering2DProjectSettings setting
    ) {
        form.Hint("Configure sorting-layer names and order. IDs are generated automatically as projectId.name.");
        var layers = new List<SortingLayer2DDefinition>(setting.sortingLayers);
        bool changed = false;
        try
        {
            for (int index = 0; index < layers.Count; index++)
            {
                SortingLayer2DDefinition layer = layers[index];
                form.Heading(layer.name);
                string name = layer.name;
                int order = layer.order;
                bool edited = form.Text("Name", ref name);
                edited |= form.Integer("Order", ref order);
                if (edited)
                {
                    layers[index] = layer.With(name, order);
                    changed = true;
                }
                if (index > 0 && form.Button("Remove"))
                {
                    layers.RemoveAt(index--);
                    changed = true;
                }
            }
            _ = form.Text("New Name", ref m_newName);
            _ = form.Integer("New Order", ref m_newOrder);
            if (form.Button("Add Sorting Layer"))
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
            form.Hint(m_layerError);
        }
        return changed;
    }
}
