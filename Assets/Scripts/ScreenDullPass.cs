using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Drains the color out of everything but the HUD, and tints it. ScreenFeedback uses it for low health, poison and ice. It adds itself to the
/// main camera only while there is something to show, so it costs nothing the rest of the time.
/// </summary>
public class ScreenDullPass : ScriptableRenderPass
{
    private static readonly int TintId = Shader.PropertyToID("_Tint"), ColorLossId = Shader.PropertyToID("_ColorLoss");

    private readonly Material _material;
    private bool _on;

    public ScreenDullPass(Shader shader)
    {
        _material = CoreUtils.CreateEngineMaterial(shader);
        renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
        requiresIntermediateTexture = true; // the screen itself can't be read back
    }

    /// <param name="tint">What white turns into.</param>
    /// <param name="colorLoss">1 leaves no colors but the tint.</param>
    public void Set(bool on, Color tint, float colorLoss)
    {
        _material.SetVector(TintId, tint);
        _material.SetFloat(ColorLossId, colorLoss);
        if (on == _on) return;
        _on = on;
        if (on) RenderPipelineManager.beginCameraRendering += AddTo;
        else RenderPipelineManager.beginCameraRendering -= AddTo;
    }

    public void Dispose()
    {
        if (_on) RenderPipelineManager.beginCameraRendering -= AddTo;
        _on = false;
        CoreUtils.Destroy(_material);
    }

    private void AddTo(ScriptableRenderContext context, Camera camera)
    {
        if (camera.cameraType == CameraType.Game) camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
    {
        // Only after the last camera, so the weapon is drained too, and the world isn't drained twice.
        if (!frame.Get<UniversalCameraData>().resolveFinalTarget) return;
        var resources = frame.Get<UniversalResourceData>();
        if (resources.isActiveTargetBackBuffer) return;

        TextureDesc desc = graph.GetTextureDesc(resources.activeColorTexture);
        desc.name = "ScreenDull";
        desc.clearBuffer = false;
        desc.msaaSamples = MSAASamples.None;
        TextureHandle result = graph.CreateTexture(desc);
        graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(resources.activeColorTexture, result, _material, 0), "ScreenDull");
        resources.cameraColor = result;
    }
}
