using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal enum Shy096Phase { Calm, Distress, Chase, Recover }

    internal sealed partial class Creature
    {
        internal Shy096Phase ShyPhase {get; private set;}
        internal float ShyRemaining {get; private set;}
        internal SectorGame ShyTarget {get; private set;}
        Shy096Rig rig096;
        Scp096Voice shyVoice;
        float shyClock,shyStride,shyPaceBlend;
        bool shyRestChecked,paceSet;
        int paceEnd=1;
        Vector3 paceAxis;
        static readonly RaycastHit[] shyOccluders=new RaycastHit[40];

        // Sense only level geometry, not players, other NPCs, or triggers. A ceiling changes
        // posture and the solid capsule, never the size of the actual body underneath.
        void Sample096Ceiling(){
            const float probe=.25f;
            float clear=Shy096Rig.StandingHeight;
            var origin=Position+Vector3.up*(probe+.09f);
            if(Physics.SphereCast(origin,probe,Vector3.up,out var ceiling,clear+.22f,1<<8,QueryTriggerInteraction.Ignore))
                clear=Mathf.Clamp(ceiling.point.y-Position.y-.055f,2*Shy096Rig.BodyRadius+.02f,Shy096Rig.StandingHeight);
            rig096.Headroom=clear;
            if(Mathf.Abs(body.height-clear)>.018f){
                body.center=Vector3.up*(clear*.5f);body.height=clear;
            }
        }
        void BuildShy096(){
            rig096=Shy096Rig.Create(shell);shyVoice=Scp096Voice.Attach(gameObject);
            shyVoice.Follow(rig096.Jaw); Sample096Ceiling();
            rig096.Pose(Shy096Rig.Motion.Idle,0,0);
        }
        // Physical presentation only: no reader, drawing, icon, minimap or off-screen feed calls this.
        internal bool ShownShyFace(Camera source){
            if(Code!="096"||!rig096||!rig096.Face||!source||!source.gameObject.activeInHierarchy||
                !gameObject.activeInHierarchy||ShyPhase==Shy096Phase.Distress||
                (source.cullingMask&(1<<rig096.Face.gameObject.layer))==0)return false;
            var face=rig096.Face;
            Vector3 at=face.position,origin=source.transform.position,towards=origin-at;
            if(towards.sqrMagnitude<.0004f||Vector3.Dot(face.forward,towards.normalized)<.22f)return false;
            Vector3 view=source.WorldToViewportPoint(at);
            if(view.z<source.nearClipPlane||view.z>source.farClipPlane||view.x<0||view.x>1||view.y<0||view.y>1)return false;
            return Visible096Ray(source,origin,at)||Visible096Ray(source,origin,face.TransformPoint(Vector3.right*.035f))||Visible096Ray(source,origin,face.TransformPoint(Vector3.left*.035f));
        }
        bool Visible096Ray(Camera source,Vector3 from,Vector3 at){
            var v=at-from;float dist=v.magnitude;if(dist<=.018f)return true;
            int n=Physics.RaycastNonAlloc(from,v/dist,shyOccluders,dist-.007f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n>=shyOccluders.Length)return false;
            for(int i=0;i<n;i++){
                var c=shyOccluders[i].collider;if(!c)continue;var t=c.transform;
                if(t.IsChildOf(transform)||source.transform.IsChildOf(t))continue;
                var r=c.GetComponent<Renderer>();
                // Painted glass windows use the transparent render queue. Opaque frame bars still occlude.
                if(r&&r.sharedMaterial&&r.sharedMaterial.renderQueue>=3000)continue;
                return false;
            }return true;
        }

        void Restore096Rest(SectorGame viewer,Interior room=null){
            if(shyRestChecked||!viewer)return;shyRestChecked=true;
            float remaining=viewer.Prior096Rest(this,room);
            if(remaining>0){ShyPhase=Shy096Phase.Recover;ShyRemaining=remaining;shyClock=0;rig096.Pose(Shy096Rig.Motion.Seated,0,1);}
        }
        // Vision or a selected, actually rendered CCTV frame must already have been validated by its caller.
        internal bool ObserveShyViewer(SectorGame viewer){
            if(Code!="096"||!viewer||!viewer.ShyViewerAlive||!gameObject.activeInHierarchy)return false;
            Restore096Rest(viewer);
            if(ShyPhase!=Shy096Phase.Calm)return false;
            ShyTarget=viewer;ShyPhase=Shy096Phase.Distress;ShyRemaining=Random.Range(60f,120f);shyClock=0;
            shyVoice.SetState(Scp096VoiceState.Distress,0);
            if(!observed){if(Profile!=null)viewer.LogSpecimen(Profile);else viewer.Discover(Code);observed=true;}
            viewer.Notice("SCP-096 закрывает лицо. Слышен плач.");return true;
        }
        internal static float ShyChaseSpeed(float metres)=>35f/3.6f+Mathf.Min(40.27778f,Mathf.Max(0,metres)*.075f);
        void Set096Rest(){
            ShyTarget=null;ShyPhase=Shy096Phase.Recover;ShyRemaining=150;shyClock=0;
            shyVoice.SetState(Scp096VoiceState.Idle,0);
        }
        void TickShy096(SectorGame simulation,Interior room,float dt){
            if(!simulation||!rig096||!(dt>=0)||float.IsInfinity(dt))return;
            dt=Mathf.Min(dt,.25f);Sample096Ceiling();Restore096Rest(simulation,room);shyClock+=dt;
            if(ShyPhase==Shy096Phase.Calm){
                if(simulation.ShyViewInWorld&&FaceVisible(simulation)&&ObserveShyViewer(simulation))return;
                if(!paceSet){paceAxis=transform.right;paceAxis.y=0;paceAxis.Normalize();paceSet=true;}
                var dest=Home+paceAxis*paceEnd*.92f;var h=dest-Position;h.y=0;
                if(h.sqrMagnitude<.11f*.11f){paceEnd=-paceEnd;h=paceAxis*paceEnd;}
                var before=Position;
                if(h.sqrMagnitude>.0001f){
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(h.normalized),70*dt);
                    float alignment=Mathf.Clamp01(Vector3.Dot(transform.forward,h.normalized));
                    if(body.enabled)body.Move((h.normalized*(.50f*alignment)+Vector3.down*.45f)*dt);
                }
                var moved=Position-before;moved.y=0;float speed=dt>0?Mathf.Min(.55f,moved.magnitude/dt):0;
                shyStride=Mathf.Repeat(shyStride+moved.magnitude/Shy096Rig.WorldStride,1);
                shyPaceBlend=Mathf.MoveTowards(shyPaceBlend,Mathf.Clamp01(speed/.5f),dt*4.5f);
                rig096.Pose(Shy096Rig.Motion.Pace,shyClock,shyPaceBlend,shyStride);
                shyVoice.SetState(Scp096VoiceState.Idle,speed);return;
            }
            if(ShyPhase==Shy096Phase.Recover){
                if(shyClock<1.46f)rig096.Pose(Shy096Rig.Motion.Sink,shyClock,shyClock/1.46f);
                else if(ShyRemaining<2.1f)rig096.Pose(Shy096Rig.Motion.Stand,shyClock,1-ShyRemaining/2.1f);
                else rig096.Pose(Shy096Rig.Motion.Seated,shyClock);
                shyVoice.SetState(Scp096VoiceState.Idle,0);
                ShyRemaining=Mathf.Max(0,ShyRemaining-dt);
                if(ShyRemaining<=0){ShyPhase=Shy096Phase.Calm;shyClock=0;}
                return;
            }
            if(!ShyTarget||!ShyTarget.ShyViewerAlive){Set096Rest();return;}
            if(ShyPhase==Shy096Phase.Distress){
                shyVoice.SetState(Scp096VoiceState.Distress,0);
                float voice=shyVoice.CryEnvelope;
                if(shyClock<.59f)rig096.Pose(Shy096Rig.Motion.Startle,shyClock,shyClock/.59f);
                else if(ShyRemaining<.82f)rig096.Pose(Shy096Rig.Motion.Launch,shyClock,1-ShyRemaining/.82f);
                else if(voice>0)rig096.Pose(Shy096Rig.Motion.Wail,shyClock,voice);
                else rig096.Pose(Shy096Rig.Motion.Distress,shyClock);
                ShyRemaining=Mathf.Max(0,ShyRemaining-dt);
                if(ShyRemaining<=0){ShyPhase=Shy096Phase.Chase;shyClock=0;shyVoice.SetState(Scp096VoiceState.Chase,0);}return;
            }
            var target=ShyTarget.PlayerPosition;var v=target-Position;var flat=v;flat.y=0;
            float speed096=ShyChaseSpeed(v.magnitude);
            if(flat.sqrMagnitude>.0001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(flat.normalized),790f*dt);
            // 096 alone ignores movement collision in the chase. Never open/destroy shared doors or move a bystander.
            transform.position=Vector3.MoveTowards(Position,target,speed096*dt);
            float range=Vector3.Distance(target,Position);
            if(range<5.4f*Shy096Rig.WorldScale)rig096.Pose(Shy096Rig.Motion.Lunge,shyClock,Mathf.InverseLerp(5.4f*Shy096Rig.WorldScale,1.3f*Shy096Rig.WorldScale,range));
            else rig096.Pose(Shy096Rig.Motion.Pursuit,shyClock,Mathf.Clamp01(speed096/20));
            shyVoice.SetState(Scp096VoiceState.Chase,speed096);
            if((target-Position).sqrMagnitude<=Shy096Rig.CatchReach*Shy096Rig.CatchReach){
                var caught=ShyTarget;Set096Rest();caught.End096Encounter(this,room);
            }
        }
    }

    internal sealed partial class SectorGame
    {
        // AI and cameras are locally simulated by Sector17. Do not infer a remote player's gaze from roster yaw.
        internal bool ShyViewerAlive=>started&&state!=null&&panel!=Panel.Lost&&health>0;
        internal bool ShyViewInWorld=>ShyViewerAlive&&!Frozen;
        internal bool Direct096Face(Creature who)=>eye&&blinkClock<=.04f&&who.ShownShyFace(eye);
        readonly Dictionary<string,double> rest096=new Dictionary<string,double>(System.StringComparer.Ordinal);
        string Rest096Key(Creature c,Interior room){
            var area=room??Encounter;
            // Procedural tiles reuse local offsets. Use the home in encounter space, not in the individual tile.
            var p=area!=null&&area.Structure?area.Structure.InverseTransformPoint(c.Home):c.Home;
            return state.seed+":"+(activeWorldKey??"")+":"+area?.LanRoomKey+":"+
                Mathf.RoundToInt(p.x*10)+":"+Mathf.RoundToInt(p.y*10)+":"+Mathf.RoundToInt(p.z*10);
        }
        internal float Prior096Rest(Creature c,Interior room){
            if(state==null||rest096.Count==0)return 0;string key=Rest096Key(c,room);
            if(!rest096.TryGetValue(key,out double until))return 0;
            double left=until-Time.timeAsDouble;if(left>0)return (float)left;rest096.Remove(key);return 0;
        }
        internal void End096Encounter(Creature c,Interior room){
            if(!ShyViewerAlive)return;
            if(rest096.Count>=64){
                var prune=new List<string>();foreach(var e in rest096)if(e.Value<=Time.timeAsDouble)prune.Add(e.Key);
                foreach(var k in prune)rest096.Remove(k);
                if(rest096.Count>=64){string oldest=null;double when=double.MaxValue;foreach(var e in rest096)if(e.Value<when){oldest=e.Key;when=e.Value;}if(oldest!=null)rest096.Remove(oldest);}
            }
            rest096[Rest096Key(c,room)]=Time.timeAsDouble+150;
            Lose();
        }
    }
}
