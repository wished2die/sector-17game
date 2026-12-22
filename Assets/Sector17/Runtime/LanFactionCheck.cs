using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyFactionReplication(LanSession host,LanSession a,LanSession b,LanSession indoors,
            Func<Func<bool>,float,IEnumerator> wait,Action<Vector3> positionA)
        {
            const string tag="LAN factions: ";
            var state=FactionWar.Create(host.World.Seed,Vector2.zero,p=>true);
            if(!FactionWar.Valid(state,host.World.Seed)){Check(false,tag+"valid authoritative fixture");yield break;}
            // Exercise every record slot and a worst-case string payload in memory. OnlineTransport and the live relay
            // use the same max of 16 KiB for the gameplay frame; no chunking or external service is involved.
            var max=FactionWar.Create(host.World.Seed,Vector2.zero,p=>true);
            Array.Resize(ref max.anomalies,FactionWar.MaxObjects);
            for(int i=0;i<max.anomalies.Length;i++)
                max.anomalies[i]=new FactionObjectState{id=i,code=new string('岩',10),key=new string('岩',62)+i.ToString("D2"),position=new Vector2(i,-i)};
            for(int i=0;i<max.events.Length;i++)max.events[i]=new string('岩',128);
            max.lastEvent=max.events[0];max.recruits[5]=true;max.squads[1].serial=29;max.squads[1].evacReady=178.25f;
            using(var m=new MemoryStream()){
                using(var writer=new BinaryWriter(m,System.Text.Encoding.UTF8,true))LanSession.FactionWire.Write(writer,max);
                bool bounded=m.Length+2<=16384;m.Position=0;
                using(var reader=new BinaryReader(m,System.Text.Encoding.UTF8,true)){
                    var roundtrip=LanSession.FactionWire.Read(reader);
                    Check(bounded && FactionWar.Valid(roundtrip,host.World.Seed) && !FactionWar.Valid(roundtrip,host.World.Seed+1) &&
                        m.Position==m.Length && JsonUtility.ToJson(max)==JsonUtility.ToJson(roundtrip),
                        tag+"all fields survive 24 objects + longest records inside the TCP/relay limit; wrong world seed not accepted");
                }
            }

            host.FactionSource=()=>state;
            yield return wait(()=>a.FactionSnapshot!=null && b.FactionSnapshot!=null && indoors.FactionSnapshot!=null,5);
            Check(a.FactionSnapshot!=null && !ReferenceEquals(a.FactionSnapshot,state) && a.FactionSnapshot.lastEvent==state.lastEvent &&
                b.FactionSnapshot!=null && b.FactionSnapshot.squads.Length==8,tag+"host publishes one complete campaign to existing peers");
            if(a.FactionSnapshot==null||b.FactionSnapshot==null)yield break;

            int applied=0,feedback=0,otherFeedback=0;
            a.FactionEffect=(k,id,dest)=>{if(k==0&&id==3)feedback++;};b.FactionEffect=(k,id,dest)=>otherFeedback++;
            host.FactionAction=(player,id,kind)=>{
                if(player.Id!=a.Self || kind!=0 || id!=3)return false;
                applied++;FactionWar.HitSquad(state,id,9);host.SendFactionEffect(player.Id,0,id);return true;
            };
            bool wrong=!indoors.SendFactionRequest(3,0) && !a.SendFactionRequest(-1,0) && !a.SendFactionRequest(3,2) &&
                !a.SendFactionEffect(b.Self,0,3) && !host.SendFactionEffect(host.Self,1,3);
            bool once=a.SendFactionRequest(3,0)&&!a.SendFactionRequest(3,0);
            yield return wait(()=>feedback>0&&b.FactionSnapshot.squads[3].hp==91,5);
            Check(wrong && once && applied==1 && feedback==1 && otherFeedback==0 && state.squads[3].hp==91 &&
                b.FactionSnapshot.squads[3].hp==91,tag+"bounded guest intent reaches host once; authoritative mutation replicates and effect reaches only its recipient");
            // A long host-authorized rescue bypasses the normal step limit only at its exact gate.
            var gate=host.World.Start+new Vector3(450,2,350);Vector3 delivered=default;int rescues=0;
            a.FactionEffect=(k,id,dest)=>{if(k==1&&id==3){delivered=dest;rescues++;}};
            var peer=System.Linq.Enumerable.First(host.Roster,p=>p.Id==a.Self);
            bool withGate=!host.SendFactionEffect(a.Self,1,3)&&host.SendFactionEffect(a.Self,1,3,gate);
            yield return wait(()=>rescues!=0,4);
            var prior=peer.Position;
            positionA(gate+Vector3.right*35);float until=Time.realtimeSinceStartup+.26f;
            yield return wait(()=>Time.realtimeSinceStartup>=until,1);bool onlyGate=(prior-peer.Position).sqrMagnitude<1;
            positionA(gate);yield return wait(()=>(peer.Position-gate).sqrMagnitude<1,4);
            bool moved=(peer.Position-gate).sqrMagnitude<1;
            positionA(host.World.Start);yield return wait(()=>(peer.Position-host.World.Start).sqrMagnitude<1,4);
            positionA(gate);until=Time.realtimeSinceStartup+.26f;yield return wait(()=>Time.realtimeSinceStartup>=until,1);
            Check(withGate && rescues==1 && delivered==gate && onlyGate && moved && (peer.Position-host.World.Start).sqrMagnitude<1 && otherFeedback==0,
                tag+"host gate is private, requires the authoritative destination and allows one relocation, not arbitrary future jumps");
            positionA(host.World.Start);
            // Publish a later ownership result. The reconnect assertion in VerifyLanTransport runs against this state.
            state.bases[1].owner=FactionId.Foundation;state.revision++;
            yield return wait(()=>b.FactionSnapshot.bases[1].owner==FactionId.Foundation,5);
            Check(b.FactionSnapshot.bases[1].owner==FactionId.Foundation,tag+"changed ownership arrives on the next snapshot");
        }
    }
}
