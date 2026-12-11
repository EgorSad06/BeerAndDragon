using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Проход URP "тошнота" (виски -- как эффект рыбы-фугу): крутит и тянет кадр шейдером Hidden/BeerAndDragon/Nausea.
// Сила -- глобальное свойство шейдеров _NauseaIntensity (0..1), его выставляет PlayerStatusEffects;
// при 0 проход не ставится вовсе. Стоит первой в списке фич рендерера -- до пикселизации Retro FX Lite,
// чтобы крупные PS1-пиксели оставались ровными. В рендерер её добавляет RetroLookSetupTool.
public sealed class NauseaFeature : ScriptableRendererFeature
{
    public const string ShaderName = "Hidden/BeerAndDragon/Nausea";
    public static readonly int IntensityId = Shader.PropertyToID("_NauseaIntensity");
    [SerializeField] private Shader shader;
    public RenderPassEvent passEvent = RenderPassEvent.AfterRenderingPostProcessing;

    private Material material;
    private WarpPass pass;

    public override void Create()
    {
        if (shader == null) shader = Shader.Find(ShaderName);
        pass = new WarpPass { renderPassEvent = passEvent };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (Shader.GetGlobalFloat(IntensityId) <= 0.001f) return;
        if (shader == null) shader = Shader.Find(ShaderName);
        if (shader == null) return;
        if (material == null) material = CoreUtils.CreateEngineMaterial(shader);
        pass.renderPassEvent = passEvent;
        pass.material = material;
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

    private sealed class WarpPass : ScriptableRenderPass
    {
        public Material material;
        private static readonly MaterialPropertyBlock Props = new MaterialPropertyBlock();
        private static readonly int BlitTextureId = Shader.PropertyToID("_BlitTexture");
        private static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");

        private sealed class PassData
        {
            public TextureHandle source;
            public Material material;
        }

        public WarpPass()
        {
            profilingSampler = new ProfilingSampler("Nausea");
            requiresIntermediateTexture = true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null) return;
            UniversalCameraData cam = frameData.Get<UniversalCameraData>();
            if (cam.cameraType != CameraType.Game || !cam.resolveFinalTarget) return;   // только экран игры
            UniversalResourceData res = frameData.Get<UniversalResourceData>();
            if (res.isActiveTargetBackBuffer) return;

            TextureHandle src = res.activeColorTexture;
            TextureDesc desc = renderGraph.GetTextureDesc(src);
            desc.name = "_Nausea";
            desc.clearBuffer = false;
            desc.msaaSamples = MSAASamples.None;
            TextureHandle dst = renderGraph.CreateTexture(desc);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Nausea", out var data, profilingSampler))
            {
                data.source = src;
                data.material = material;
                builder.UseTexture(src, AccessFlags.Read);
                builder.SetRenderAttachment(dst, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext ctx) =>
                {
                    Props.Clear();
                    Props.SetTexture(BlitTextureId, d.source);
                    Props.SetVector(BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                    ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1, Props);
                });
            }
            res.cameraColor = dst;
        }
    }
}
