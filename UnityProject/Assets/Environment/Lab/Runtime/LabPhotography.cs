using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

namespace LabEnvironment
{
    // Attach to Lab shot cameras only. No asset-level renderer feature or global shader state.
    [ExecuteAlways, RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class LabPhotography : MonoBehaviour
    {
        public LabDirector director;
        public Material photography;
        Camera owner;
        FilmPass pass;
        public int Frames {get; private set;}

        void OnEnable()
        {
            owner=GetComponent<Camera>();
            pass=new FilmPass();
            RenderPipelineManager.beginCameraRendering+=OnCamera;
        }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=OnCamera;
            pass=null;
        }
        void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if(camera!=owner || !director || !photography || !isActiveAndEnabled) return;
            pass.owner=this;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        sealed class FilmPass : ScriptableRenderPass
        {
            public LabPhotography owner;
            readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
            public FilmPass()
            {
                renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture=true;
                ConfigureInput(ScriptableRenderPassInput.Normal|ScriptableRenderPassInput.Depth);
            }
            sealed class Data
            {
                public TextureHandle src,soft;
                public Material mat;
                public int stage,period;
                public Vector4 texel;
                public MaterialPropertyBlock block;
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources=frame.Get<UniversalResourceData>();
                if(resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid() ||
                   !resources.cameraNormalsTexture.IsValid()) return;
                var source=resources.activeColorTexture;
                var full=graph.GetTextureDesc(source);
                TextureHandle Layer(string name,TextureHandle input,int stage,int reduction,TextureHandle halo=default)
                {
                    var desc=full;
                    desc.name=name; desc.clearBuffer=false;
                    desc.width=Mathf.Max(1,full.width/reduction);
                    desc.height=Mathf.Max(1,full.height/reduction);
                    desc.filterMode=FilterMode.Bilinear;
                    var output=graph.CreateTexture(desc);
                    using(var builder=graph.AddRasterRenderPass<Data>(name,out var data))
                    {
                        data.src=input; data.soft=halo; data.stage=stage;
                        data.mat=owner.photography; data.period=(int)owner.director.activeTime;
                        data.block=block;
                        var size=graph.GetTextureDesc(input);
                        data.texel=new Vector4(1f/size.width,1f/size.height,size.width,size.height);
                        builder.UseTexture(input);
                        if(halo.IsValid()) builder.UseTexture(halo);
                        if(stage==0)
                        {
                            builder.UseTexture(resources.cameraDepthTexture);
                            builder.UseTexture(resources.cameraNormalsTexture);
                        }
                        builder.SetRenderAttachment(output,0,AccessFlags.Write);
                        builder.SetRenderFunc(static (Data p,RasterGraphContext ctx)=>{
                            var props=p.block;
                            props.Clear();
                            props.SetTexture("_BlitTexture",p.src);
                            props.SetVector("_BlitScaleBias",new Vector4(1,1,0,0));
                            props.SetVector("_PixelSize",p.texel);
                            props.SetFloat("_Period",p.period);
                            if(p.soft.IsValid()) props.SetTexture("_Halation",p.soft);
                            ctx.cmd.DrawProcedural(Matrix4x4.identity,p.mat,p.stage,MeshTopology.Triangles,3,1,props);
                        });
                    }
                    return output;
                }
                var painted=Layer("Lab / ink and window light",source,0,1);
                var light=Layer("Lab / luminous colour",painted,1,2);
                light=Layer("Lab / diffusion 4",light,2,4);
                light=Layer("Lab / diffusion 8",light,2,8);
                light=Layer("Lab / diffusion 16",light,2,16);
                resources.cameraColor=Layer("Lab / print and halation",painted,3,1,light);
                owner.Frames++;
            }
        }
    }
}
