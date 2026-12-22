using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string RtProof = "RT teleport: ";

        // All disk writes from the game go into a disposable slot; no microphone, Discord or external relay.
        IEnumerator VerifyRtStandalone()
        {
            if(!verifying || !Application.isBatchMode || !SaveDisk.TestMode || started || lan!=null){
                Check(false,RtProof+"requires the isolated batch player"); yield break;
            }
            string dir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Path.GetTempPath(),"Sector17-RT-"+Guid.NewGuid().ToString("N"));
            Vector3 outside=default,inside=default,backOutside=default;
            int insideArea=0;string insideSpace=null;bool portalReady=false;
            try {
                try {
                    verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                    verifyUrbanStyleVersion=2;verifyWorldLayoutVersion=3;
                    if(!OpenWildFixture(1,781433))Check(false,RtProof+"disposable mainland world failed");
                    else {
                        VerifyRtCatalogAndConsole();
                        // Capture real poses and room identity from the same portal path used by a player.
                        outside=LanLocalPosition;
                        MoveTo(Location.Store,"test/rt-store");
                        inside=LanLocalPosition;insideArea=LanLocalArea;insideSpace=LanLocalSpace;
                        bool entered=insideArea==(int)Location.Store && insideSpace!="0" && interior!=null;
                        Leave();
                        backOutside=LanLocalPosition;
                        portalReady=entered && LanLocalArea==0 && LanLocalSpace=="0" &&
                            (backOutside-outside).sqrMagnitude<.04f;
                        if(!portalReady)Check(false,RtProof+"the disposable player did not enter and leave its store");
                    }
                } catch(Exception e){Check(false,RtProof+"world fixture exception: "+e);}
                if(started)BackToTitle();
                if(!portalReady)yield break;
                var network=VerifyRtWire(outside,inside,insideArea,insideSpace,backOutside);
                try {
                    while(true){
                        bool next; object step=null;
                        try{next=network.MoveNext();if(next)step=network.Current;}
                        catch(Exception e){Check(false,RtProof+"loopback fixture exception: "+e);next=false;}
                        if(!next)break;yield return step;
                    }
                } finally{(network as IDisposable)?.Dispose();}
            } finally {if(started)BackToTitle();SaveDisk.SlotTestDirectory=dir;}
        }

        bool RtStandableHere()
        {
            Physics.SyncTransforms();
            var feet=PlayerPosition;
            if(!controller.enabled || !Physics.Raycast(feet+Vector3.up*.38f,Vector3.down,out var hit,.83f,NoclipGroundMask,QueryTriggerInteraction.Ignore) ||
                hit.normal.y<.59f || (world.Sketch.Water(FlatPoint(feet))>0 && hit.point.y<SketchRegion.WaterLevel+.05f))return false;
            float radius=controller.radius*.92f;
            var touching=Physics.OverlapCapsule(feet+Vector3.up*(radius+.08f),feet+Vector3.up*(controller.height-radius),radius,NoclipGroundMask,QueryTriggerInteraction.Ignore);
            return !Array.Exists(touching,c=>c && c!=controller && !c.transform.IsChildOf(pawn));
        }

        void VerifyRtCatalogAndConsole()
        {
            var orig=PlayerPosition;
            // New content is allowed to use the rt_ convention without reserving a special parser branch.
            const string extension="rt_Особо длинное повторяющееся имя строения для проверки динамических меток";
            var extA=IndustrialArt.Group(world.FactionRoot,extension,orig+new Vector3(7,0,9));
            var extB=IndustrialArt.Group(world.FactionRoot,extension,orig+new Vector3(-9,0,12));
            var all=GetRtDestinations();
            Check(all!=null && all.Count(t=>t.Label==extension.Substring(3))==2 &&
                all.Any(t=>(t.Position-extA.position).sqrMagnitude<.01f) && all.Any(t=>(t.Position-extB.position).sqrMagnitude<.01f),
                RtProof+"two newly spawned RT roots with the same long non-Latin name get distinct entries");
            bool usable=all!=null && all.Count>4 && all.All(x=>x!=null && !string.IsNullOrWhiteSpace(x.Id) &&
                x.Id.StartsWith("rt_",StringComparison.Ordinal) && x.Id.Length>3 && !x.Id.Any(char.IsWhiteSpace) &&
                x.Id.Length<=60 && x.Id.Length+3<=ConsoleFieldLimit &&
                x.Id.All(c=>(c>='a'&&c<='z')||(c>='0'&&c<='9')||c=='-'||c=='_') && !string.IsNullOrWhiteSpace(x.Label) &&
                !float.IsNaN(x.Position.sqrMagnitude) && !float.IsInfinity(x.Position.sqrMagnitude));
            Check(usable,RtProof+"every entry has a finite location and a pasteable full rt_ ID that fits in the live console");
            if(!usable)return;
            var ids=new HashSet<string>(all.Select(x=>x.Id),StringComparer.OrdinalIgnoreCase);
            Check(ids.Count==all.Count,RtProof+"every ID is unique ignoring case ("+all.Count+" entries)");
            if(ids.Count!=all.Count)return; // A duplicate must remain an actionable assertion, not an exception.
            var lookup=all.ToDictionary(x=>x.Id,x=>x,StringComparer.OrdinalIgnoreCase);
            var hqs=state.factionWar?.bases;
            bool hq=hqs!=null && hqs.Length==4 && hqs.All(b=>lookup.TryGetValue("rt_hq_"+b.id,out var d) && Vector2.Distance(FlatPoint(d.Position),b.position)<1);
            Check(hq,RtProof+"all four distinct faction HQ identities resolve to the original coordinates");
            if(!hq)return;
            // Directly cross-check the registry against the generator's seeded data, not a second copy of the registry.
            bool Near(Vector2 p,float m)=>all.Any(t=>(FlatPoint(t.Position)-p).sqrMagnitude<=m*m);
            var realLots=world.UrbanPlan.Buildings.Where(x=>x.Kind!=UrbanBuildingKind.Rubble).ToArray();
            Check(realLots.Length>0 && realLots.All(b=>Near(b.Center,3)),RtProof+"every non-rubble procedural urban shell, including unloaded districts");
            Check(world.CityShops.Count>0 && world.CityShops.All(p=>Near(FlatPoint(p.Center),12)),RtProof+"all generated urban retail sites");
            Check(world.ResearchSites.Count>0 && world.ResearchSites.All(c=>Near(FlatPoint(world.SiteCenter(c.x,c.y)),16)),RtProof+"all remote laboratory sites");
            bool bridges=world.Sketch.Crossings.Count>0;
            for(int j=0;j<world.Sketch.Crossings.Count;j++){
                var bridge=world.Sketch.Crossings[j];
                if(bridge.span==null)continue; // No solid deck for unbuilt spans.
                bridges&=lookup.TryGetValue("rt_bridge_"+(j+1),out var d) && bridge.span.Locate(FlatPoint(d.Position),out _);
            }
            Check(bridges,RtProof+"every generated road, rail and broken crossing resolves to its own span rather than the nearest unrelated RT");
            bool districts=world.Sites.RtParcels.Where(k=>world.Sites.Points[k.Value].Place!=SketchPlace.Thermal)
                .All(k=>ids.Contains("rt_district_"+k.Key.x+"_"+k.Key.y));
            bool blocks=world.UrbanPlan.Buildings.All(lot=>ids.Contains("rt_block_"+lot.Parcel.x+"_"+lot.Parcel.y));
            Check(districts && blocks && ids.Contains("rt_home") && ids.Contains("rt_radio_0_0"),
                RtProof+"root post, radio mast and every generated structural district and city block are addressable");
            Check(world.Sites.Stops.All(stop=>ids.Contains("rt_platform_"+stop.Index)) &&
                ids.Any(s=>s.StartsWith("rt_station_",StringComparison.Ordinal)),RtProof+"platforms and actual railway station buildings are separately selectable");
            Check(!world.MetroWalkable || all.Any(d=>d.Subsurface && d.Id.StartsWith("rt_tunnel_",StringComparison.Ordinal)),RtProof+"walkable subway tunnel sections have selectable below-surface entries");
            bool metro=world.MetroAvailable;int stops=0;
            foreach(int id in SketchMetro.SiteIndices)if(world.TryMetroEntry(id,out var entry)){stops++;metro&=Near(FlatPoint(entry),16);}
            Check(metro&&stops>0,RtProof+"each metro surface access can be found before traveling to it");

            var remote=hqs.OrderByDescending(b=>(b.position-FlatPoint(orig)).sqrMagnitude).First();
            var dest=lookup["rt_hq_"+remote.id];
            Check((remote.position-FlatPoint(orig)).sqrMagnitude>135*135 &&
                (!factionBases[remote.id] || !factionBases[remote.id].gameObject.activeInHierarchy),
                RtProof+"chosen destination is an actual unstreamed HQ");
            Open(Panel.Console);
            string list=RunCommand("rt"), filtered=RunCommand("rt "+dest.Id);
            Check(!string.IsNullOrEmpty(list) && list.IndexOf("rt_",StringComparison.OrdinalIgnoreCase)>=0 &&
                filtered.IndexOf(dest.Id,StringComparison.OrdinalIgnoreCase)>=0,RtProof+"console lists real destinations and filters by their public ID");
            RunCommand("creative off");
            var denied=RunCommand("tp "+dest.Id);
            Check((PlayerPosition-orig).sqrMagnitude<.0001f&&!string.IsNullOrEmpty(denied) &&
                denied.IndexOf("creative",StringComparison.OrdinalIgnoreCase)>=0,RtProof+"ordinary solo play cannot move with the cheat");
            RunCommand("creative on");
            string missing=RunCommand("tp rt_missing_no_such_rt");
            string ambig=RunCommand("tp rt_hq_");
            Check((PlayerPosition-orig).sqrMagnitude<.0001f && !string.IsNullOrWhiteSpace(missing) && !string.IsNullOrWhiteSpace(ambig) && missing!=ambig,
                RtProof+"unknown IDs and ambiguous four-HQ prefixes report distinct errors without moving the player");

            // Drive the same IMGUI event path as a real Tab. Neither cycling nor completion executes Enter.
            ResetConsoleCompletion();int frame=Time.frameCount+70; string history=lastCommand;
            consoleInput="tp rt_hq_";int caret=consoleInput.Length;
            var hqChoices=ids.Where(s=>s.StartsWith("rt_hq_",StringComparison.Ordinal)).ToArray();
            bool tab=ConsoleCompletionTab(caret,caret,++frame,out caret);
            string first=consoleInput.TrimEnd();var choices=ConsoleCompletionChoices.ToArray();
            bool again=ConsoleCompletionTab(caret,caret,++frame,out caret);
            Check(tab && again && choices.Length==hqChoices.Length && !hqChoices.Except(choices,StringComparer.OrdinalIgnoreCase).Any() &&
                hqs.All(b=>choices.Contains("rt_hq_"+b.id)) && consoleInput.TrimEnd()!=first && caret==consoleInput.Length &&
                lastCommand==history && (PlayerPosition-orig).sqrMagnitude<.0001f,
                RtProof+"Tab cycles all four isolated candidates without selecting the entire line, teleporting or submitting");
            consoleInput="tp "+dest.Id.ToUpperInvariant();SubmitConsoleCommand();
            float arrival=(FlatPoint(PlayerPosition)-remote.position).magnitude;
            Check(arrival<28 && (PlayerPosition-orig).sqrMagnitude>10000 && RtStandableHere(),RtProof+
                "actual Enter streams the remote HQ, places a standing player beside it with support and capsule clearance: "+consoleResult);
            RefreshFactionViews(true,0);
            Check(factionBases[remote.id] && factionBases[remote.id].gameObject.activeInHierarchy,
                RtProof+"arrival at an initially absent HQ streams its actual building");
            var home=hqs.First(b=>b.id!=remote.id);
            var back=RunCommand("tp rt hq_"+home.id);
            Check((FlatPoint(PlayerPosition)-home.position).sqrMagnitude<28*28 && RtStandableHere(),
                RtProof+"spaced command with abbreviated structural namespace lands at a second HQ: "+back);
            var againCatalog=GetRtDestinations();
            Check(hqs.All(b=>againCatalog.Any(x=>x.Id=="rt_hq_"+b.id && Vector2.Distance(FlatPoint(x.Position),b.position)<1)),
                RtProof+"streaming does not duplicate, renumber or lose the four generated HQs");
            // Use an ID obtained from the terrain generator, outside the four-cell reveal radius, not from browsing the list.
            bool foundWild=false;
            foreach(var delta in new[]{new Vector3(1400,0,-500),new Vector3(-1800,0,1100),new Vector3(900,0,1500)}){
                if(!world.TryNearestWildernessRuin(orig+delta,WildernessKind.Cottage,out var wild,18))continue;
                var cell=world.Coordinate(new Vector3(wild.Center.x,0,wild.Center.y));var key="rt_wild_"+cell.x+"_"+cell.y;
                if(againCatalog.Any(d=>d.Id==key))continue;
                var travel=RunCommand("tp "+key);
                Check((FlatPoint(PlayerPosition)-wild.Center).sqrMagnitude<35*35 && RtStandableHere(),
                    RtProof+"direct coordinate ID reaches a never-streamed procedural ruin, not just known points: "+travel);
                foundWild=true;break;
            }
            Check(foundWild,RtProof+"seed independently supplied a previously unindexed remote cottage");
            var before=PlayerPosition;
            string playerById=RunCommand("tp #2"),playerByName=RunCommand("tp Typhoon");
            Check(playerById==playerByName && playerById==TpCommand(new[]{"tp","#2"}) &&
                playerById.IndexOf("сетев",StringComparison.OrdinalIgnoreCase)>=0 && PlayerPosition==before,
                RtProof+"ordinary player name and #ID still use the original network-only command route");
            bool riding=metroRiding;
            try{
                metroRiding=true;var blocked=RunCommand("tp "+dest.Id);
                Check(PlayerPosition==before && blocked.IndexOf("транспорт",StringComparison.OrdinalIgnoreCase)>=0,
                    RtProof+"a console issued during a vehicle ride cannot detach the rider");
            }finally{metroRiding=riding;}
            Open(null);
        }

        IEnumerator VerifyRtWire(Vector3 spawn,Vector3 inside,int insideArea,string insideSpace,Vector3 backOutside)
        {
            using(var h=new LanSession())using(var g=new LanSession())using(var bystander=new LanSession()){
                int port=TestFreeLanPort();var goal=spawn+Vector3.right*190;
                var w=new LanWorldData{Seed=781433,Map=1,Terrain=4,Shop=1,Bridge=1,Urban=2,Layout=3,Start=spawn,Clock=123,Shifts=3};
                if(!h.Host(w,5,port,true) || !g.Join("127.0.0.1",port) || !bystander.Join("127.0.0.1",port)){
                    Check(false,RtProof+"isolated loopback room failed to open");yield break;
                }
                bool allowed=false;int moves=0,bystanderMoves=0,lookups=0;
                var guestPos=spawn;int area=0;string space="0";const string key="rt_hq_0";
                h.CanConsoleTeleport=()=>allowed;g.CanConsoleTeleport=()=>true;
                h.FindHostRtLanding=(peer,id)=>{lookups++;return id==key?(Vector3?)goal:null;};
                g.CanReceiveRtLanding=(id,p)=>id==key && (p-goal).sqrMagnitude<.01f;
                int replies=0;g.TeleportStatus=_=>replies++;
                g.ConfirmSelfTeleport=p=>{guestPos=p;moves++;};
                bystander.ConfirmSelfTeleport=p=>bystanderMoves++;
                IEnumerator Wait(Func<bool> done,float seconds=5){
                    float until=Time.realtimeSinceStartup+seconds;
                    do{
                        h.SetPose(spawn,0,0,"0");h.Tick();g.SetPose(guestPos,0,area,space);g.Tick();
                        bystander.SetPose(spawn,0,0,"0");bystander.Tick();if(done())yield break;yield return null;
                    }while(Time.realtimeSinceStartup<until);
                }
                bool At(LanSession room,int id,Vector3 p)=>room.Roster.Any(a=>a.Id==id&&(a.Position-p).sqrMagnitude<.04f);
                bool Connected()=>g.Active&&bystander.Active&&h.Roster.Count==3&&g.Roster.Count==3&&bystander.Roster.Count==3;
                bool GuestState(LanSession room,Vector3 pos,int layer,string roomKey)=>room.Roster.Any(p=>
                    p.Id==g.Self && p.Area==layer && p.Space==roomKey && (p.Position-pos).sqrMagnitude<.04f);
                bool Synced(Vector3 pos,int layer,string roomKey)=>GuestState(h,pos,layer,roomKey)&&GuestState(bystander,pos,layer,roomKey);
                bool Require(bool passed,string why){if(!passed)Check(false,RtProof+why);return passed;}
                IEnumerator Cooldown(){float until=Time.realtimeSinceStartup+.85f;yield return Wait(()=>Time.realtimeSinceStartup>=until);}
                yield return Wait(()=>Connected()&&Synced(spawn,0,"0"));
                if(!Require(Connected()&&Synced(spawn,0,"0"),"fixture clients did not synchronize at the surface spawn"))yield break;

                // Request* emits a synchronous "sent" status; only a later status is a response.
                bool sent=g.RequestRtTeleport(key);int initialReply=replies;
                yield return Wait(()=>replies>initialReply);
                bool ok=sent&&replies>initialReply&&g.LastTeleportResult.IndexOf("creative on",StringComparison.OrdinalIgnoreCase)>=0&&
                    moves==0&&lookups==0&&Synced(spawn,0,"0");
                Check(ok,RtProof+"guest-side creative on cannot override the host's denial");if(!ok)yield break;

                yield return Cooldown();
                allowed=true;sent=g.RequestRtTeleport("rt_unlisted_for_test");initialReply=replies;
                yield return Wait(()=>replies>initialReply);
                string unavailable=g.LastTeleportResult;
                ok=sent&&replies>initialReply&&moves==0&&lookups==1&&Synced(spawn,0,"0");
                Check(ok,RtProof+"host independently resolves an unknown destination and leaves the guest in place");if(!ok)yield break;

                area=insideArea;space=insideSpace;guestPos=inside;
                yield return Wait(()=>Synced(inside,insideArea,insideSpace));
                if(!Require(Synced(inside,insideArea,insideSpace),"fixture failed to replicate the actual store entrance pose"))yield break;
                yield return Cooldown();
                int beforeMoves=moves,beforeLookups=lookups;
                sent=g.RequestRtTeleport(key);initialReply=replies;
                yield return Wait(()=>replies>initialReply);
                ok=sent&&replies>initialReply&&g.LastTeleportResult==unavailable&&moves==beforeMoves&&
                    lookups==beforeLookups&&Synced(inside,insideArea,insideSpace);
                Check(ok,RtProof+"a player in a separate interior cannot use the RT route to bypass the layer");if(!ok)yield break;

                area=0;space="0";guestPos=backOutside;
                yield return Wait(()=>Synced(backOutside,0,"0"));
                if(!Require(Synced(backOutside,0,"0"),"fixture did not synchronize after leaving the store"))yield break;
                yield return Cooldown();
                beforeMoves=moves;beforeLookups=lookups;bool asked=g.RequestRtTeleport(key);initialReply=replies;
                bool RtDone()=>replies>initialReply&&moves==beforeMoves+1&&Synced(goal,0,"0");
                yield return Wait(RtDone);
                ok=asked&&RtDone()&&lookups==beforeLookups+1&&bystanderMoves==0&&At(h,h.Self,spawn);
                Check(ok,RtProof+"only the requesting guest travels, to the host-confirmed point, visible to the uninvolved peer");if(!ok)yield break;

                // Old protocol must receive its own fresh result; a previous RT reply cannot satisfy this step.
                yield return Cooldown();
                var playerGoal=spawn+Vector3.right*1.5f;
                g.FindTpLanding=peer=>peer.Position+Vector3.right*1.5f;
                beforeMoves=moves;bool ordinary=g.RequestSelfTeleport(h.Self);initialReply=replies;
                bool PlayerDone()=>replies>initialReply&&moves==beforeMoves+1&&Synced(playerGoal,0,"0");
                yield return Wait(PlayerDone);
                Check(ordinary&&PlayerDone()&&bystanderMoves==0,
                    RtProof+"the same guest can still use the old player teleport protocol after the RT request");
            }
        }
    }
}
