using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    // Read the native HDRP17 camera's freshly reprojected cloud transmittance AFTER
    // CombineVolumetricClouds. A dim nocturnal fill belongs only to those cloud pixels,
    // not to the lighting sky, world, fog, probe cubemap, or the pre-existing starfield.
    [Serializable]
    internal sealed class NightCloudRadiancePass : CustomPass
    {
        static readonly int HistoryId=Shader.PropertyToID("_S17CloudHistory");
        static readonly int SizeId=Shader.PropertyToID("_S17CloudHistorySize");
        static readonly int FillId=Shader.PropertyToID("_S17NightCloudFill");
        [NonSerialized] internal Camera Eye;
        [NonSerialized] Material material;
        [NonSerialized] bool attempted,stopped;
        [NonSerialized] int lastFrame=-100,consecutive;
        [NonSerialized] Vector2Int lastSize;
        internal float Weight {get;set;}
        internal int DrawnFrames {get;private set;}
        internal int LastDrawCount {get;private set;}
        internal bool Ready=>material;
        internal string LastReason {get;private set;}="never called";
        internal string LastHistory {get;private set;}="";
        [NonSerialized] bool qaPending;
        [NonSerialized] int qaToken;
        [NonSerialized] float[] qaOpacity;
        [NonSerialized] Vector4[] qaRaw;
        internal int QaOpacityFrame {get;private set;}
        internal Vector2Int QaOpacitySize=>qaSize;
        [NonSerialized] Vector2Int qaSize;
        internal string QaOpacityError {get;private set;}
        internal bool QaOpacityReady=>qaOpacity!=null;
        internal void QARequestCloudOpacity()
        {
            if(!SaveDisk.TestMode)return;
            qaToken++;qaPending=true;qaOpacity=null;qaRaw=null;QaOpacityError=null;QaOpacityFrame=-1;
        }
        int QAIndex(int x,int y,int width,int height,bool flipY)
        {
            if(qaOpacity==null||width<1||height<1)return -1;
            int ix=Mathf.Clamp(x*qaSize.x/width,0,qaSize.x-1);
            if(flipY)y=height-1-y;
            int iy=Mathf.Clamp(y*qaSize.y/height,0,qaSize.y-1);
            return iy*qaSize.x+ix;
        }
        internal float QAOpacityAt(int x,int y,int width,int height,bool flipY)
        {
            int i=QAIndex(x,y,width,height,flipY);return i<0?0:qaOpacity[i];
        }
        internal Vector4 QARawAt(int x,int y,int width,int height,bool flipY)
        {
            int i=QAIndex(x,y,width,height,flipY);return i<0?Vector4.zero:qaRaw[i];
        }
        internal void QACancelCloudOpacity(){qaToken++;qaPending=false;qaOpacity=null;qaRaw=null;QaOpacityError=null;}
        protected override void Setup(ScriptableRenderContext context,CommandBuffer cmd)
        {
            if(attempted||stopped)return;
            attempted=true;
            var shader=Resources.Load<Shader>("Sector17/NightCloudRadiance");
            if(shader&&shader.isSupported)material=CoreUtils.CreateEngineMaterial(shader);
        }
        protected override void Execute(CustomPassContext ctx)
        {
            if(stopped||!Eye||Eye!=ctx.hdCamera.camera)return;
            LastDrawCount=0;
            // Keep the new effect at exactly zero on day/fallback/indoor, and
            // discard invalid or non-realtime/native-cloud history paths.
            if(!material){Skip("shader unavailable");return;}
            bool qaCapture=SaveDisk.TestMode&&qaPending;
            if(Weight<=.0001f&&!qaCapture){Skip("zero cloud weight");return;}
            if(Eye.orthographic||Eye.stereoEnabled||Eye.cameraType!=CameraType.Game){Skip("not mono game camera");return;}
            if(!ctx.hdCamera.frameSettings.IsEnabled(FrameSettingsField.VolumetricClouds)||
                !ctx.hdCamera.volumeStack.GetComponent<VolumetricClouds>().enable.value)
            {Skip("native clouds disabled on camera");return;}
            RTHandle history=ctx.hdCamera.GetCurrentFrameRT((int)HDCameraFrameHistoryType.VolumetricClouds1);
            if(history==null||!history.rt){Skip("no current native history");return;}
            var rt=history.rt;
            // HDRP allocates TextureXR.dimension EVEN for the mono game camera.
            // This is a one-slice Texture2DArray on both D3D11 and D3D12.
            if(SaveDisk.TestMode)LastHistory=$"{rt.dimension} {rt.graphicsFormat} {rt.width}x{rt.height} slices={rt.volumeDepth} frame={Time.frameCount}";
            if(rt.dimension!=TextureXR.dimension||rt.graphicsFormat!=GraphicsFormat.R16G16B16A16_SFloat||
                (rt.dimension==TextureDimension.Tex2DArray&&rt.volumeDepth<1))
            {Skip("native history layout mismatch");return;}
            // The history is either full or half native render resolution; the
            // allocated RT may be larger than its current dynamic-resolution viewport.
            var size=history.GetScaledSize(new Vector2Int(ctx.hdCamera.actualWidth,ctx.hdCamera.actualHeight));
            if(size.x<1||size.y<1||size.x>rt.width||size.y>rt.height)
            {Skip("history viewport mismatch");return;}
            if(qaCapture)
            {
                qaPending=false;int token=qaToken,row=rt.width,requestedFrame=Time.frameCount;
                bool reversed=SystemInfo.usesReversedZBuffer;
                // This copy belongs only to disposable runtime QA. Queue after
                // actual cloud combine; never read back on the production route.
                ctx.cmd.RequestAsyncReadback(rt,0,GraphicsFormat.R32G32B32A32_SFloat,request=>{
                    if(stopped||token!=qaToken)return;
                    if(request.hasError){QaOpacityError="native history readback failed";return;}
                    var data=request.GetData<Vector4>(0);
                    if(data.Length<row*size.y){QaOpacityError="native history array too small";return;}
                    float far=reversed?0f:1f;
                    var result=new float[size.x*size.y];var raw=new Vector4[result.Length];
                    for(int y=0;y<size.y;y++)for(int x=0;x<size.x;x++){
                        var h=data[y*row+x];raw[y*size.x+x]=h;
                        if(h.x>=.5f&&h.x<=16.01f&&h.y==far&&h.z!=far&&h.w>=0f&&h.w<1f)
                            result[y*size.x+x]=1f-h.w;
                    }
                    qaSize=size;qaRaw=raw;qaOpacity=result;QaOpacityFrame=requestedFrame;
                });
            }
            if(Weight<=.0001f){Skip("zero cloud weight");return;} // QA readback, not a daytime draw.
            int f=Time.frameCount;
            if(size!=lastSize||(f!=lastFrame&&f!=lastFrame+1))consecutive=0;
            if(f!=lastFrame)consecutive++;
            lastSize=size;lastFrame=f;
            if(consecutive<2){LastReason="waiting for next native camera frame";return;}
            var pb=ctx.propertyBlock;
            pb.SetTexture(HistoryId,rt);
            pb.SetVector(SizeId,new Vector4(size.x,size.y,ctx.hdCamera.actualWidth,ctx.hdCamera.actualHeight));
            pb.SetFloat(FillId,Weight);
            CoreUtils.SetRenderTarget(ctx.cmd,ctx.cameraColorBuffer,ctx.cameraDepthBuffer);
            ctx.cmd.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1,pb);
            LastDrawCount=1;DrawnFrames++;LastReason="drawn native cloud history";
        }
        void Skip(string reason){LastReason=reason;consecutive=0;lastFrame=-100;}
        protected override void Cleanup()
        {
            CoreUtils.Destroy(material);material=null;attempted=false;consecutive=0;lastFrame=-100;LastDrawCount=0;
        }
        internal void Shutdown(){Weight=0;Eye=null;stopped=true;QACancelCloudOpacity();Cleanup();}
    }
}
