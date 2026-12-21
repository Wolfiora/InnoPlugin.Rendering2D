using System;
using System.Collections.Generic;
using System.Linq;
using InnoEditor.Interactions;
using InnoEditor.Rendering;
using InnoEngine.Mathematics;
using InnoEngine.References;
using InnoEngine.Rendering;
using InnoEngine.Scene;

namespace Inno.Plugin.Rendering2D;

/// <summary>
/// Contributes an independently navigable 2D model layer and picking controller to the Scene viewport.
/// </summary>
[EditorViewportContributorExtension(
    "Inno.Plugin.Rendering2D." + nameof(Rendering2DSceneViewportContributor),
    "inno.editor.viewport.scene",
    order: 1000,
    controllerPriority: 100,
    sceneLabel = "2D"
)]
public sealed class Rendering2DSceneViewportContributor : EditorViewportContributor, IDisposable
{
    private readonly Rendering2DSceneScopeCache m_scopeCache = new();

    private readonly Rendering2DViewportOptions m_viewportOptions = new();

    private Rendering2DViewportFrame? m_latestFrame;
    private bool m_disposed;

    /// <summary>
    /// Determines whether the visible content contains at least one scene that selected the 2D rendering model.
    /// </summary>
    /// <param name="context">
    /// The current Scene viewport context and its explicit content scope.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when at least one scene declares a 2D extraction system.
    /// </returns>
    public override bool CanContribute(EditorViewportContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return CreateScope(context).scenes.Any(scene => scene.identity.persistentID == context.content.activeContent);
    }

    /// <summary>
    /// Configures planar navigation from the current 2D camera model and selected object bounds.
    /// </summary>
    /// <param name="context">
    /// The current Scene viewport context and host-owned navigation state.
    /// </param>
    /// <returns>
    /// A planar navigation profile owned by this contributor while it is the selected controller.
    /// </returns>
    public override EditorViewportNavigationProfile ConfigureNavigation(EditorViewportContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Rendering2DSceneScope scope = CreateScope(context);
        InitializeNavigation(context.navigation, scope);
        return new EditorViewportNavigationProfile(
            new EditorViewportNavigationProfileID("inno.rendering.2d.navigation.scene"),
            EditorViewportNavigationCapabilities.Planar
            | EditorViewportNavigationCapabilities.FrameSelection,
            EditorViewportNavigationMode.Planar
        )
        {
            worldUp = Vector3.UP,
            focusBounds = TryGetSelectionBounds(context),
            minimumOrthographicSize = 0.001f,
            maximumOrthographicSize = 100000f
        };
    }

    /// <summary>
    /// Builds the current 2D Scene viewport from the host's independent navigation state.
    /// </summary>
    /// <param name="context">
    /// The current Scene viewport context, navigation, and presentation preferences.
    /// </param>
    /// <returns>
    /// The immutable 2D frame contribution and matching transform-manipulation space.
    /// </returns>
    public override EditorViewportContribution Build(EditorViewportContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ObjectDisposedException.ThrowIf(m_disposed, this);
        Rendering2DSceneScope scope = CreateScope(context);
        InitializeNavigation(context.navigation, scope);
        EditorViewportNavigationState navigation = context.navigation;
        m_viewportOptions.clearColorOverride = context.presentation.backgroundColor;
        m_viewportOptions.viewContent = context.viewContent;
        m_viewportOptions.sessionId = context.viewportID;
        m_viewportOptions.content = context.content;
        m_viewportOptions.frameIndex = context.frameIndex;
        m_latestFrame = Rendering2DRenderer.CreateOrthographicFrame(
            scope,
            (navigation.position, navigation.rotation, navigation.orthographicSize),
            context.pixelWidth,
            context.pixelHeight,
            m_viewportOptions
        );
        return new EditorViewportContribution(
            m_latestFrame.data,
            pipeline,
            manipulationSpace: new EditorViewportManipulationSpace(
                m_latestFrame.viewMatrix,
                m_latestFrame.projectionMatrix,
                isOrthographic: true,
                plane: EditorViewportManipulationPlane.XY
            )
        )
        {
            pickRegions = CapturePickRegions(m_latestFrame),
            tools = SceneTools2D.Collect(context, m_latestFrame)
        };
    }

    /// <summary>
    /// Resolves a primary-button click against the latest immutable 2D picking snapshot.
    /// </summary>
    /// <param name="context">
    /// Normalized pointer input and the owning viewport context.
    /// </param>
    public override void HandlePointer(EditorViewportPointerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.button != 0 || m_latestFrame is null)
        {
            return;
        }
        context.Select(m_latestFrame.Pick(context.x, context.y));
    }

    /// <summary>
    /// Drops the previous pick sample without accessing any world's identity domain.
    /// </summary>
    public void Dispose()
    {
        if (m_disposed)
        {
            return;
        }
        m_disposed = true;
        m_latestFrame = null;
        m_viewportOptions.content = null;
        m_viewportOptions.viewContent = null;
        GC.SuppressFinalize(this);
    }

    private RenderPipelineAsset pipeline => Rendering2DRenderer.ResolvePipeline();

    private Rendering2DSceneScope CreateScope(EditorViewportContext context) => m_scopeCache.Get(context.content);

    private static List<EditorViewportPickRegion> CapturePickRegions(Rendering2DViewportFrame frame)
    {
        List<EditorViewportPickRegion> regions = [];
        foreach (var region in frame.GetPickRegions())
        {
            Transform transform = region.owner.transform;
            var horizontal = new Vector3(region.horizontal.x, region.horizontal.y, 0f);
            var vertical = new Vector3(region.vertical.x, region.vertical.y, 0f);
            if (transform.parent is { } parent)
            {
                if (MathF.Abs(Matrix.Determinant(parent.localToWorldMatrix)) < MathHelper.TOLERANCE)
                {
                    horizontal = vertical = Vector3.ZERO;
                }
                else
                {
                    Matrix inverse = parent.worldToLocalMatrix;
                    horizontal = Vector3.TransformNormal(horizontal, inverse);
                    vertical = Vector3.TransformNormal(vertical, inverse);
                }
            }
            regions.Add(new EditorViewportPickRegion(
                EditorObjectReference.Capture(region.owner),
                region.bounds.left,
                region.bounds.top,
                region.bounds.right,
                region.bounds.bottom
            )
            {
                sampleOrigin = region.topLeft,
                sampleHorizontal = region.horizontal,
                sampleVertical = region.vertical,
                origin = transform.localPosition,
                horizontal = horizontal,
                vertical = vertical
            });
        }
        return regions;
    }

    private static void InitializeNavigation(
        EditorViewportNavigationState navigation,
        Rendering2DSceneScope scope
    ) {
        if (navigation.isInitialized)
        {
            return;
        }
        if (!Rendering2DRenderer.TryFindPrimaryCamera(scope, out Camera2D? runtime, out _)
            || runtime is null
        ) {
            navigation.ConfigureOrthographic(new Vector3(0f, 0f, -10f), Quaternion.identity, 5f);
            navigation.pivot = Vector3.ZERO;
            navigation.focusDistance = 10f;
            return;
        }
        navigation.ConfigureOrthographic(
            runtime.transform.worldPosition,
            runtime.transform.worldRotation,
            MathF.Max(0.01f, runtime.orthographicSize)
        );
        navigation.focusDistance = 10f;
        navigation.pivot = navigation.position
                           + Vector3.Transform(Vector3.FORWARD, navigation.rotation) * navigation.focusDistance;
    }

    private static EditorViewportFocusBounds? TryGetSelectionBounds(EditorViewportContext context)
    {
        Transform? transform = context.selectedTarget switch
        {
            GameObject gameObject when !gameObject.isDestroyed => gameObject.transform,
            GameBehavior behavior when !behavior.isDestroyed => behavior.transform,
            _ => null
        };
        if (transform is null)
        {
            return null;
        }
        Vector3 scale = transform.worldScale;
        float radius = MathF.Max(0.5f, MathF.Max(MathF.Abs(scale.x), MathF.Abs(scale.y)) * 0.5f);
        return new EditorViewportFocusBounds(transform.worldPosition, radius);
    }
}
