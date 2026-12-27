using System;
using UnityEngine;
using UnityEngine.Profiling;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const int StreamMapSide=21;
        bool streamDebug, streamReleasePending;
        double streamRefreshAt, streamQuietSince=-1, streamReleaseNotBefore;
        AsyncOperation streamRelease;
        Texture2D streamMap;
        Color32[] streamMapPixels;
        Plane[] streamPlanes;
        GUIContent streamReadout;
        GUIStyle streamReadoutStyle;
        float streamFrameMs,streamFramePeak,streamLoadPeak;
        int streamFrameSamples;
        /// <summary>Session-only HUD visibility; never persisted to game saves.</summary>
        internal bool StreamOverlayEnabled => streamDebug;
        internal bool StreamSweepActive => streamRelease!=null && !streamRelease.isDone;
        internal readonly struct StreamIdlePolicy
        {
            /// <summary>Only a quiet title screen may start an asynchronous global asset sweep.</summary>
            internal static bool Eligible(bool inWorld,bool isTitle,bool busy,bool audio,bool testing)
                => !inWorld && isTitle && !busy && !audio && !testing;
        }

        /// <summary>Arm cleanup only after a world has disposed its owned native meshes and pools.</summary>
        void StreamWorldRetired()
        {
            streamQuietSince=-1;DropStreamHud();streamRefreshAt=0;
            streamFrameSamples=0;streamFrameMs=streamFramePeak=streamLoadPeak=0;
            if(!verifying && !SaveDisk.TestMode && !landscapeRun)streamReleasePending=true;
        }

        /// <summary>Allocation-free steady-state telemetry and idle maintenance, not a per-tile global GC.</summary>
        void StreamMaintenanceTick(float dt)
        {
            if(Indoor || Frozen || metroRiding)world?.DrainRetired();
            if(streamDebug && world!=null && !Indoor && !panel.HasValue && dt>0 && dt<8){
                streamFrameMs+=dt*1000;streamFramePeak=Mathf.Max(streamFramePeak,dt*1000);streamFrameSamples++;
                streamLoadPeak=Mathf.Max(streamLoadPeak,world.StreamWorkMs);
            }
            if(streamRelease!=null){
                if(streamRelease.isDone)streamRelease=null;
                else return;
            }
            if(!streamReleasePending)return;
            bool quiet=StreamIdlePolicy.Eligible(started || world!=null,panel==Panel.Main,
                LanActive || OnlineBusy || Input.anyKey, (lanMic!=null) ||
                (sounds && sounds.isPlaying) || (roomTone && roomTone.isPlaying),verifying || SaveDisk.TestMode || landscapeRun);
            if(!quiet){streamQuietSince=-1;return;}
            double now=Time.realtimeSinceStartupAsDouble;
            if(streamQuietSince<0){streamQuietSince=now;return;}
            if(now-streamQuietSince<8 || now<streamReleaseNotBefore)return;
            // Do not call GC.Collect: visuals explicitly release owned GPU/Unity objects;
            // this sweep only releases unreferenced assets, at most once per 90 seconds.
            streamRelease=Resources.UnloadUnusedAssets();
            streamReleasePending=false;streamQuietSince=-1;streamReleaseNotBefore=now+90;
        }

        string StreamDebugCommand(string[] args)
        {
            if(args.Length>2)return "streamdebug on | off | status";
            string option=args.Length==2?args[1]:"status";
            if(option!="on" && option!="off" && option!="status")return "streamdebug on | off | status";
            if(option!="status"){
                streamDebug=option=="on";streamRefreshAt=0;streamFrameSamples=0;
                streamFrameMs=streamFramePeak=streamLoadPeak=0;
                if(!streamDebug)DropStreamHud();
            }
            return streamDebug ? "Стриминг: диагностика включена (streamdebug off — скрыть)." :
                "Стриминг: диагностика выключена (streamdebug on — показать).";
        }

        /// <summary>Release the optional HUD texture without touching any world-owned resource.</summary>
        void DropStreamHud()
        {
            if(streamMap)Destroy(streamMap);
            streamMap=null;streamMapPixels=null;streamPlanes=null;streamReadout=null;streamReadoutStyle=null;
        }

        /// <summary>Opt-in readout and map. Sampling, texture uploads and string formatting run twice a second in GUI, not Update.</summary>
        void DrawStreamDebug()
        {
            if(!streamDebug || world==null || !started || !eye || panel.HasValue || Indoor || Event.current.type!=EventType.Repaint)return;
            if(!streamMap){
                streamMap=new Texture2D(StreamMapSide,StreamMapSide,TextureFormat.RGBA32,false)
                    {name="Sector17 stream HUD",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave};
                streamMapPixels=new Color32[StreamMapSide*StreamMapSide];streamPlanes=new Plane[6];streamReadout=new GUIContent();
                streamReadoutStyle=new GUIStyle(small){fontSize=13,wordWrap=false,alignment=TextAnchor.UpperLeft};
            }
            double now=Time.realtimeSinceStartupAsDouble;
            if(now>=streamRefreshAt){
                streamRefreshAt=now+.5;
                GeometryUtility.CalculateFrustumPlanes(eye,streamPlanes);
                int seen=world.SampleStreamMap(streamMapPixels,StreamMapSide,streamPlanes);
                streamMap.SetPixels32(streamMapPixels);streamMap.Apply(false,false);
                long allocated=Profiler.GetTotalAllocatedMemoryLong(),reserved=Profiler.GetTotalReservedMemoryLong();
                string memory=reserved>0 ? (allocated>>20)+" / "+(reserved>>20)+" MiB" : "н/д";
                string maintenance=streamRelease!=null?"работает":streamReleasePending?"ждёт меню":
                    now<streamReleaseNotBefore?"пауза "+Mathf.CeilToInt((float)(streamReleaseNotBefore-now))+" с":"готова";
                float frame=streamFrameSamples>0?streamFrameMs/streamFrameSamples:0;
                streamReadout.text=$"СТРИМИНГ   •   ячейка {WorldLayout.ChunkSize} м\n"+
                    $"Загружено {world.StreamChunkCount}   В кадре¹ {seen}   Опора {world.GroundOnlyCount}   Выгрузка {world.StreamRetiringCount}   Очередь {world.StreamPendingCount}\n"+
                    $"Конус ±{world.StreamHalfAngle:0}°   Радиус {world.StreamOuterRadius:0} м   Буфер {world.StreamSafetyRadius:0} м\n"+
                    $"Кадр ср./пик {frame:0.0}/{streamFramePeak:0.0} мс   Стрим {streamLoadPeak:0.0}/{world.StreamBudgetMs:0.0} мс   >бюдж. {world.StreamBudgetOverruns}\n"+
                    (world.FocusArtReady
                        ? $"Детали² {world.FocusRenderedInstances}/{world.FocusDrawnInstances}   Пул {world.FocusPoolUsed}/{world.FocusPoolCapacity}\n"
                        : $"Трава {world.Fix14GrassRendered}   LOD {world.Fix14GrassLods}   Дальние деревья {world.Fix14FarTreesRendered}\n")+
                    $"Память Unity {memory}   Очистка: {maintenance}\n¹ Пересечение границ с камерой   ² Дополнительные экземпляры";
                streamFrameMs=streamFramePeak=streamLoadPeak=0;streamFrameSamples=0;
            }
            const float x=17,y=86,side=112; var box=new Rect(x,y,765,128);
            Fill(box,new Color(.024f,.043f,.037f,.92f));
            GUI.DrawTexture(new Rect(x+6,y+6,side,side),streamMap);
            var mid=new Vector2(x+6+side*.5f,y+6+side*.5f);
            var f=world.StreamDirection;var dir=new Vector2(f.x,-f.z).normalized;
            float ray=Mathf.Min(side*.48f,side*world.StreamOuterRadius/(StreamMapSide*WorldLayout.ChunkSize));
            DrawStreamRay(mid,dir,world.StreamHalfAngle,ray); DrawStreamRay(mid,dir,-world.StreamHalfAngle,ray);
            var old=GUI.contentColor;GUI.contentColor=Color.white;
            GUI.Label(new Rect(x+126,y+4,635,120),streamReadout,streamReadoutStyle);GUI.contentColor=old;
        }

        static void DrawStreamRay(Vector2 start,Vector2 dir,float degrees,float length)
        {
            float a=degrees*Mathf.Deg2Rad,co=Mathf.Cos(a),si=Mathf.Sin(a);
            var v=new Vector2(dir.x*co-dir.y*si,dir.x*si+dir.y*co);
            var old=GUI.matrix;GUIUtility.RotateAroundPivot(Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg,start);
            Fill(new Rect(start.x,start.y,length,1),new Color(.98f,.85f,.25f,.9f));GUI.matrix=old;
        }

#if UNITY_EDITOR
        /// <summary>In Play Mode enable Gizmos and the console overlay to inspect the actual scheduler footprint.</summary>
        void OnDrawGizmos()
        {
            if(!Application.isPlaying || !streamDebug || world==null || !eye)return;
            world.DrawStreamGizmos(eye);
        }
#endif
    }

    internal sealed partial class ZoneWorld
    {
        // Highlight surface bounds projected into the current camera, not an occlusion query or an estimated GPU draw count.
        static Bounds StreamCellBounds(Chunk c)
        {
            var b=c.Mesh.bounds; b.center+=c.Root.position;
            b.Encapsulate(b.max+Vector3.up*36);
            b.Encapsulate(b.min-Vector3.up*12);
            return b;
        }

        /// <summary>Snapshot resident cells for the opt-in overlay. Uses caller-owned buffers and a non-boxed enumerator.</summary>
        internal int SampleStreamMap(Color32[] pixels,int side,Plane[] planes)
        {
            Color32 empty=new Color32(32,44,40,255), near=new Color32(77,163,148,255),
                seenColor=new Color32(117,170,75,255),rear=new Color32(99,101,103,255),player=new Color32(255,230,167,255);
            for(int i=0;i<pixels.Length;i++)pixels[i]=empty;
            int center=side/2,seen=0;
            foreach(var pair in chunks){
                var tile=pair.Value;if(!tile.Root || !tile.Mesh)continue;
                bool inView=GeometryUtility.TestPlanesAABB(planes,StreamCellBounds(tile));
                if(inView)seen++;
                int x=pair.Key.x-current.x+center,z=pair.Key.y-current.y+center;
                if((uint)x>=(uint)side || (uint)z>=(uint)side)continue;
                bool safety=CanopyRing(current,pair.Key)*Size<=StreamSafetyRadius;
                pixels[z*side+x]=safety?near:inView?seenColor:rear;
            }
            pixels[center*side+center]=player;
            return seen;
        }
#if UNITY_EDITOR
        readonly Plane[] streamGizmoPlanes=new Plane[6];
        internal void DrawStreamGizmos(Camera camera)
        {
            var color=Gizmos.color;
            GeometryUtility.CalculateFrustumPlanes(camera,streamGizmoPlanes);
            foreach(var pair in chunks){
                var tile=pair.Value;if(!tile.Root || !tile.Mesh)continue;
                var b=StreamCellBounds(tile);
                Gizmos.color=GeometryUtility.TestPlanesAABB(streamGizmoPlanes,b)?new Color(.34f,1,.39f,.8f):new Color(.56f,.59f,.61f,.48f);
                Gizmos.DrawWireCube(b.center,b.size);
            }
            var p=StreamPosition+Vector3.up*.7f;var f=StreamDirection;f.y=0;f.Normalize();
            Gizmos.color=Color.yellow;var start=Quaternion.AngleAxis(-StreamHalfAngle,Vector3.up)*f;
            var a=p+start*StreamOuterRadius;Gizmos.DrawLine(p,a);
            for(int i=1;i<=24;i++){var b=p+Quaternion.AngleAxis(2*StreamHalfAngle*i/24f,Vector3.up)*start*StreamOuterRadius;Gizmos.DrawLine(a,b);a=b;}
            Gizmos.DrawLine(a,p);Gizmos.color=Color.cyan;a=p+Vector3.forward*StreamSafetyRadius;
            for(int i=1;i<=48;i++){var b=p+Quaternion.AngleAxis(360*i/48f,Vector3.up)*Vector3.forward*StreamSafetyRadius;Gizmos.DrawLine(a,b);a=b;}
            Gizmos.color=color;
        }
#endif
    }
}
