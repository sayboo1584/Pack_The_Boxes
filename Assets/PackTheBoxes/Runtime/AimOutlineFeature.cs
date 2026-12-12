using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace PackTheBoxes
{
    public sealed class AimOutlineFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader outlineShader;
        [SerializeField] private Color color = new(.98f, .86f, .32f, 1f);
        [SerializeField, Range(1f, 8f)] private float width = 4f;

        private Material material;
        private OutlinePass pass;

        public override void Create()
        {
            CoreUtils.Destroy(material);
            material = outlineShader == null ? null : CoreUtils.CreateEngineMaterial(outlineShader);
            pass = new OutlinePass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (material == null || data.cameraData.cameraType != CameraType.Game ||
                !data.cameraData.camera.TryGetComponent(out AimOutlineFocus focus) || focus.Draws.Count == 0)
                return;

            material.SetColor("_OutlineColor", color);
            material.SetFloat("_OutlineWidth", width);
            material.SetVector("_OutlineViewport", GetViewportExtent(data.cameraData.camera, focus));
            pass.Setup(focus, material);
            renderer.EnqueuePass(pass);
        }

        private static Vector4 GetViewportExtent(Camera camera, AimOutlineFocus focus)
        {
            Vector2 extent = Vector2.zero;
            Renderer previous = null;
            foreach (AimOutlineFocus.Draw draw in focus.Draws)
            {
                Renderer renderer = draw.Renderer;
                if (renderer == null || renderer == previous || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;

                previous = renderer;
                Bounds bounds = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 sign = new((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f,
                        (corner & 4) == 0 ? -1f : 1f);
                    Vector3 point = camera.WorldToViewportPoint(bounds.center + Vector3.Scale(bounds.extents, sign));
                    if (point.z <= camera.nearClipPlane)
                        return new Vector4(.5f, .5f, 0f, 0f);

                    extent.x = Mathf.Max(extent.x, Mathf.Abs(point.x - .5f));
                    extent.y = Mathf.Max(extent.y, Mathf.Abs(point.y - .5f));
                }
            }

            return new Vector4(extent.x, extent.y, 0f, 0f);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        private sealed class OutlinePass : ScriptableRenderPass
        {
            private AimOutlineFocus focus;
            private Material material;

            internal void Setup(AimOutlineFocus focus, Material material)
            {
                this.focus = focus;
                this.material = material;
            }

            private sealed class MaskData
            {
                internal AimOutlineFocus Focus;
                internal Material Material;
            }

            private sealed class CompositeData
            {
                internal TextureHandle Mask;
                internal Material Material;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (!resources.cameraDepthTexture.IsValid())
                    return;

                var desc = graph.GetTextureDesc(resources.activeColorTexture);
                desc.name = "Aimed item depth";
                desc.format = GraphicsFormat.R16_SFloat;
                desc.msaaSamples = MSAASamples.None;
                desc.bindTextureMS = false;
                desc.clearBuffer = true;
                desc.clearColor = Color.clear;
                TextureHandle mask = graph.CreateTexture(desc);

                using (var builder = graph.AddRasterRenderPass<MaskData>("Aim outline mask", out var data))
                {
                    data.Focus = focus;
                    data.Material = material;
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (MaskData data, RasterGraphContext context) =>
                    {
                        foreach (AimOutlineFocus.Draw draw in data.Focus.Draws)
                            if (draw.Renderer != null && draw.Renderer.enabled && !draw.Renderer.forceRenderingOff &&
                                draw.Renderer.gameObject.activeInHierarchy)
                                context.cmd.DrawRenderer(draw.Renderer, data.Material, draw.Submesh, 0);
                    });
                }

                using (var builder = graph.AddRasterRenderPass<CompositeData>("Aim outline composite", out var data))
                {
                    data.Mask = mask;
                    data.Material = material;
                    builder.UseTexture(mask, AccessFlags.Read);
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (CompositeData data, RasterGraphContext context) =>
                        Blitter.BlitTexture(context.cmd, data.Mask, new Vector4(1f, 1f, 0f, 0f), data.Material, 1));
                }
            }
        }
    }
}
