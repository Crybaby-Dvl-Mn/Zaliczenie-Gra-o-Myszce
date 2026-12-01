using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

namespace PSXShaderKit
{
    public class PSXRendererFeature : ScriptableRendererFeature
    {
        private class PSXRenderPass : ScriptableRenderPass
        {
            private static readonly int s_BlitTextureId = Shader.PropertyToID("_BlitTexture");
            private static readonly int s_BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
            private static readonly MaterialPropertyBlock s_PropertyBlock = new MaterialPropertyBlock();

            private Material m_Material;
            private PSXPostProcessEffect m_Effect;
            private RTHandle m_CopiedColor;

            public PSXRenderPass()
            {
                profilingSampler = new ProfilingSampler("PSX Post Process");
            }

            public void Setup(Material material, PSXPostProcessEffect effect)
            {
                m_Material = material;
                m_Effect = effect;
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public void Dispose()
            {
                m_CopiedColor?.Release();
            }

            private static void ExecuteCopyColorPass(RasterCommandBuffer cmd, RTHandle sourceTexture)
            {
                Blitter.BlitTexture(cmd, sourceTexture, new Vector4(1, 1, 0, 0), 0.0f, false);
            }

            private static void ExecuteMainPass(RasterCommandBuffer cmd, RTHandle sourceTexture, Material material, PSXPostProcessEffect effect)
            {
                s_PropertyBlock.Clear();
                if (sourceTexture != null)
                {
                    s_PropertyBlock.SetTexture(s_BlitTextureId, sourceTexture);
                    s_PropertyBlock.SetTexture("_MainTex", sourceTexture);
                }
                s_PropertyBlock.SetVector(s_BlitScaleBiasId, new Vector4(1, 1, 0, 0));

                if (effect != null)
                {
                    effect.UpdateMaterialProperties(material, s_PropertyBlock);
                }

                cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1, s_PropertyBlock);
            }

            // Compatibility Mode (legacy URP)
            [Obsolete]
            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                #pragma warning disable CS0618
                ResetTarget();
                #pragma warning restore CS0618
                var desc = renderingData.cameraData.cameraTargetDescriptor;
                desc.msaaSamples = 1;
                desc.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
                RenderingUtils.ReAllocateHandleIfNeeded(ref m_CopiedColor, desc, name: "_PSXColorCopy");
            }

            [Obsolete]
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (m_Material == null || m_Effect == null) return;

                ref var cameraData = ref renderingData.cameraData;
                var cmd = CommandBufferPool.Get("PSX Post Process");

                using (new ProfilingScope(cmd, profilingSampler))
                {
                    RasterCommandBuffer rasterCmd = CommandBufferHelpers.GetRasterCommandBuffer(cmd);
                    CoreUtils.SetRenderTarget(cmd, m_CopiedColor);
                    ExecuteCopyColorPass(rasterCmd, cameraData.renderer.cameraColorTargetHandle);

                    CoreUtils.SetRenderTarget(cmd, cameraData.renderer.cameraColorTargetHandle);
                    ExecuteMainPass(rasterCmd, m_CopiedColor, m_Material, m_Effect);
                }

                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            private class CopyPassData
            {
                public TextureHandle inputTexture;
            }

            private class MainPassData
            {
                public Material material;
                public TextureHandle inputTexture;
                public PSXPostProcessEffect effect;
            }

            // Unity 6 Render Graph Mode
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (m_Material == null || m_Effect == null) return;

                UniversalResourceData resourcesData = frameData.Get<UniversalResourceData>();
                if (!resourcesData.cameraColor.IsValid()) return;

                var targetDesc = renderGraph.GetTextureDesc(resourcesData.cameraColor);
                targetDesc.name = "_PSXColorCopy";
                targetDesc.clearBuffer = false;

                TextureHandle source = resourcesData.activeColorTexture;
                TextureHandle copiedTexture = renderGraph.CreateTexture(targetDesc);

                // Copy active color
                using (var builder = renderGraph.AddRasterRenderPass<CopyPassData>("PSX Copy Color", out var passData, profilingSampler))
                {
                    passData.inputTexture = source;
                    builder.UseTexture(passData.inputTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(copiedTexture, 0, AccessFlags.Write);
                    builder.SetRenderFunc((CopyPassData data, RasterGraphContext rgContext) =>
                    {
                        ExecuteCopyColorPass(rgContext.cmd, data.inputTexture);
                    });
                }

                // Render effect back to active color target
                TextureHandle destination = resourcesData.activeColorTexture;

                using (var builder = renderGraph.AddRasterRenderPass<MainPassData>("PSX Post Process Main", out var passData, profilingSampler))
                {
                    passData.material = m_Material;
                    passData.inputTexture = copiedTexture;
                    passData.effect = m_Effect;

                    if (passData.inputTexture.IsValid())
                        builder.UseTexture(passData.inputTexture, AccessFlags.Read);

                    builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
                    builder.SetRenderFunc((MainPassData data, RasterGraphContext rgContext) =>
                    {
                        ExecuteMainPass(rgContext.cmd, data.inputTexture, data.material, data.effect);
                    });
                }
            }
        }

        private PSXRenderPass m_Pass;
        [SerializeField] private Shader m_Shader;
        private Material m_Material;

        public override void Create()
        {
            m_Pass = new PSXRenderPass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (renderingData.cameraData.cameraType == CameraType.Preview ||
                renderingData.cameraData.cameraType == CameraType.Reflection)
                return;

            Camera cam = renderingData.cameraData.camera;
            if (cam == null) return;

            PSXPostProcessEffect effect = cam.GetComponent<PSXPostProcessEffect>();
            if (effect == null || !effect.isActiveAndEnabled) return;

            if (m_Material == null)
            {
                if (m_Shader == null)
                    m_Shader = Shader.Find("Hidden/PSX-PostProcess-URP");

                if (m_Shader != null)
                    m_Material = CoreUtils.CreateEngineMaterial(m_Shader);
            }

            if (m_Material == null) return;

            m_Pass.Setup(m_Material, effect);
            renderer.EnqueuePass(m_Pass);
        }

        protected override void Dispose(bool disposing)
        {
            m_Pass?.Dispose();
            CoreUtils.Destroy(m_Material);
        }
    }
}