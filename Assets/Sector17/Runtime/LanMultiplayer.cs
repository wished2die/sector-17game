using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class Interior {internal string LanRoomKey=>key;}
    internal sealed partial class SectorGame
    {
        LanSession lan;
        int lanCheckVoiceCount;
        bool lanGuestWorld,lanWasBackground,lanBackgroundSet;
        string lanStatus="",lastEndpoint="",joinTicket="",lanSpace="0";
        Interior lanSpaceOf;
        float lanReuseAt;
        readonly Dictionary<int,GameObject> lanBodies=new Dictionary<int,GameObject>();
        readonly Dictionary<int,int> lanBodyLooks=new Dictionary<int,int>();
        readonly List<int> lanGone=new List<int>();
        readonly HashSet<string> lanApplied=new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string,Interaction> lanPickups=new Dictionary<string,Interaction>(StringComparer.Ordinal);
        static readonly LanPeer[] NoLanPeers=Array.Empty<LanPeer>();
        internal bool LanActive=>lan!=null&&lan.Active;
        internal bool LanIsHost=>LanActive&&lan.Hosting;
        internal bool LanConnecting=>lan!=null&&lan.Connecting;
        internal int LanSelfId=>lan?.Self??0;
        internal int LanPort=>lan?.Port??27817;
        internal string LanStatus=>lan?.Status??lanStatus;
        internal IReadOnlyList<LanPeer> LanRoster=>lan!=null?lan.Roster:NoLanPeers;
        internal int LanLocalArea=>OnResearchFloor?(int)Location.Zone:(int)location;
        internal Vector3 LanLocalPosition=>pawn!=null?pawn.position:Vector3.zero;
        internal string LanLocalSpace{
            get{
                if(FieldVisible||interior==null){lanSpaceOf=null;return "0";}
                if(lanSpaceOf!=interior){
                    lanSpaceOf=interior;uint h=2166136261;
                    void Mix(string s){if(s!=null)foreach(char c in s){h=(h^c)*16777619;}}
                    foreach(var f in previous){Mix(((int)f.Location).ToString());Mix(f.Interior?.LanRoomKey);}
                    Mix(interior.LanRoomKey);lanSpace=((int)location).ToString()+":"+h.ToString("x8",CultureInfo.InvariantCulture);
                }return lanSpace;
            }
        }
        partial void OnLanChat(int senderId,string label,string text);
        partial void OnLanVoice(int senderId,byte[] frame);
        partial void TickLanVoice();
        partial void StopLanVoice();

        LanSession NewLan(){
            // Hosts wear their world-slot appearance. A guest may join straight from a fresh title screen,
            // or after cancelling an intake edit: announce the last confirmed profile, not that draft.
            UnpackLook(DefaultLook,out int face,out int skin,out int hair);
            var s=new LanSession{Face=started&&state!=null?state.dFace:face,Skin=started&&state!=null?state.dSkin:skin,Hair=started&&state!=null?state.dHair:hair};
            s.Chat=(id,label,msg)=>OnLanChat(id,label,msg);s.Voice=(id,buf)=>{if(verifying)lanCheckVoiceCount++;OnLanVoice(id,buf);};
            s.MimicFrame=Receive939Voice;s.MimicRevoked=Revoke939Voice;s.Gathered=ApplyLanGather;s.ValidateGather=ValidateLanGather;s.AuthoredSiteLift=AcceptCampusLift;s.ExpandedPose=(prior,candidate)=>ValidateExpandedScpPose(prior,candidate)&&ValidateStorageDepotPose(prior,candidate);BindTeleport(s);BindLanFactions(s);BindUrbanDoors(s);return s;
        }
        internal bool LanHost(int port=27817)=>StartWorldHost(port,null);
        bool StartWorldHost(int port,OnlineTransport via){
            if(location==Location.Anomaly1499){lanStatus="Снимите SCP-1499 перед открытием мира по сети";return false;}
            if(lan!=null || !started || world==null || state==null || !ValidRole(state.role)){lanStatus="Сначала откройте свой мир";return false;}
            if(state.worldLayoutVersion>=RailConsistGeometry.Layout&&!AuthoredRailVisual.BankReady()){
                lanStatus="Для сетевого мира V11 требуется полный набор моделей поездов.";return false;
            }
            var d=new LanWorldData{Seed=state.seed,Map=state.mapVersion,Terrain=state.terrainVersion,Shop=state.shopVersion,
                Bridge=state.bridgeStyleVersion,Urban=state.urbanStyleVersion,Layout=state.worldLayoutVersion,
                Clock=clock,Shifts=state.shifts,ReclamationProgress=ReclamationMask(),Start=continuousHostStart,NoStarterBase=state.noStarterBase};
            PopulateExpandedScpProgress(d);d.StorageDepotProgress=StorageDepotMask();
            foreach(var k in collected)if(k!=null&&k.StartsWith("forage/",StringComparison.Ordinal)&&k.Length<=80)d.Taken.Add(k);
            if(d.Taken.Count>8192){lanStatus="Этот мир превышает лимит общего журнала сбора";return false;}
            var s=NewLan();if(state.worldLayoutVersion>=6)s.ImportUrbanDoors(state.openBranchDoors);if(via!=null)s.Nick=OnlineNick;if(!s.Host(d,state.role,port,Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-lan-host-only")>=0,via)){lanStatus=s.Status;s.Dispose();return false;}
            lan=s;SetLanBackground();lanStatus=s.Status;lanApplied.Clear();RefreshLanPickups();UpdateLanPose();return true;
        }
        internal bool LanJoin(string address,int port=27817){
            if(started || lan!=null){lanStatus="Войдите из главного меню";return false;}
            string endpoint=(address??"").Trim()+":"+port;
            if(endpoint!=lastEndpoint)joinTicket="";
            var s=NewLan();
            if(!s.Join((address??"").Trim(),port,endpoint==lastEndpoint?joinTicket:"")){lanStatus=s.Status;s.Dispose();return false;}
            lastEndpoint=endpoint;lan=s;SetLanBackground();lanStatus=s.Status;lanApplied.Clear();return true;
        }
        internal bool LanSendText(string text)=>lan!=null&&lan.SendText(text);
        internal bool LanSendVoice(byte[] frame)=>lan!=null&&lan.SendVoice(frame,VoiceMimicConsent);
        internal void LanStop(){bool leave=lanGuestWorld;EndLan("Соединение закрыто");if(leave&&started)BackToTitle(false);}
        void SetLanBackground(){if(!lanBackgroundSet){lanWasBackground=Application.runInBackground;lanBackgroundSet=true;}Application.runInBackground=true;}
        void EndLan(string why){
            ClearOnlineRoom();
            if(lanBackgroundSet){Application.runInBackground=lanWasBackground;lanBackgroundSet=false;}
            if(lan!=null&&!lan.Hosting&&lan.Active)joinTicket=lan.Ticket;
            ClearRemoteCarSounds();lan?.Dispose();lan=null;lanGuestWorld=false;lanStatus=why;StopLanVoice();
            foreach(var b in lanBodies.Values)if(b){b.SetActive(false);Destroy(b);}
            lanBodies.Clear();lanBodyLooks.Clear();lanPickups.Clear();lanApplied.Clear();lanSpaceOf=null;
        }
        void UpdateLanPose(){if(started&&lan!=null){lan.LocalCarAudio=LocalCarSound();lan.LocalFactionUnavailable=!FactionAvatarAvailable;lan.SetPose(PlayerPosition,yaw,LanLocalArea,LanLocalSpace);}}
        void TickLanNetwork(){
            TickOnline();
            if(lan==null)return;
            if((lan.Hosting||lanGuestWorld)&&!started){EndLan("Мир закрыт");return;}
            if(lan.Hosting){lan.World.Clock=clock;lan.World.Shifts=state.shifts;lan.World.ReclamationProgress=ReclamationMask();}
            UpdateLanPose();lan.Tick();
            if(!lan.Active&&!lan.Connecting){
                var why=lan.Status;bool leave=lanGuestWorld;EndLan(why);if(leave&&started){BackToTitle(false);Notice(why);}return;
            }
            if(!lan.Active)return;
            if(!lan.Hosting&&!lanGuestWorld){
                var p=LanFind(lan.Self);if(p==null)return;
                if(lan.World.Layout>=RailConsistGeometry.Layout&&!AuthoredRailVisual.BankReady()){
                    EndLan("Для сетевого мира V11 требуется полный набор моделей поездов.");return;
                }
                lanGuestWorld=true;joinTicket=lan.Ticket;activeWorldSlot=pendingWorldSlot=0;activeWorldKey=null;
                if(!Begin(lan.World.Seed,p.Origin,true,true)){EndLan("Не удалось открыть гостевой мир");return;}
                // Begin already picked and validated the guest position with loaded cars.
                // A second probe and warp could diverge from the advertised initial pose.
                RefreshLanPickups();Open(null);UpdateLanPose();
            }
            if(!started)return;
            if(!lan.Hosting){
                bool wasNight=Night;float oldClock=clock;int oldShift=state.shifts;
                clock=lan.World.Clock;state.shifts=lan.World.Shifts;RefreshGuestReclamation();RefreshGuestExpandedScp();RefreshGuestStorageDepot();
                // Ordinary snapshots come every 100 ms. A discontinuous same-shift seek is
                // presentation, not simulated elapsed time: don't replay the nightly anomaly.
                // Compare circularly so a normal wrap/new shift still uses the normal lifecycle.
                float seekDelta=Mathf.Repeat(clock-oldClock+ShiftLength*.5f,ShiftLength)-ShiftLength*.5f;
                bool seek=oldShift==state.shifts&&Mathf.Abs(seekDelta)>2f;
                if(seek){
                    if(wasNight!=Night)relayDown=Night;
                    lastNight=Night;
                }else if(wasNight&&!Night){relayDown=false;lastNight=false;}
                state.factionWar=lan.FactionSnapshot; // A guest starts empty; only the host owns this world's war.
                if(lanApplied.Count!=lan.World.Taken.Count){foreach(var k in lan.World.Taken)if(lanApplied.Add(k)){collected.Add(k);HideLanGather(k);}}
            }
            UpdateLanBodies();UpdateRemoteCarSounds();
        }
        LanPeer LanFind(int id){foreach(var p in LanRoster)if(p.Id==id)return p;return null;}
        ExpeditionSave GuestWorldState(int seed,int role){
            var n=lan.World;return new ExpeditionSave{seed=seed,role=role,dFace=lan.Face,dSkin=lan.Skin,dHair=lan.Hair,mapVersion=n.Map,terrainVersion=n.Terrain,shopVersion=n.Shop,
                bridgeStyleVersion=n.Bridge,urbanStyleVersion=n.Urban,worldLayoutVersion=n.Layout,railArtVersion=n.Layout>=RailConsistGeometry.Layout?1:0,noStarterBase=n.NoStarterBase,skills=new bool[Skills.Length],
                found=new List<string>(n.Taken),factionWar=lan.FactionSnapshot};
        }
        void UpdateLanBodies(){
            var peers=LanRoster;var mine=LanLocalSpace;
            foreach(var p in peers){
                if(p.Id==LanSelfId)continue;
                bool visible=p.Area==LanLocalArea && p.Space==mine && (p.Position-PlayerPosition).sqrMagnitude<550*550;
                int look=LookKey(p.Face,p.Skin,p.Hair);
                lanBodies.TryGetValue(p.Id,out var b);
                if(b&&(!lanBodyLooks.TryGetValue(p.Id,out int oldLook)||oldLook!=look)){b.SetActive(false);Destroy(b);b=null;}
                if(!b){
                    if(!visible)continue;
                    b=ExpeditionSurvivorVisual.Build(art,transform,p.Face,p.Skin,p.Hair);
                    if(b.GetComponentInChildren<Animator>(true))b.AddComponent<ExpeditionRemoteGait>();
                    foreach(var r in b.GetComponentsInChildren<Renderer>(true))r.gameObject.layer=0;
                    b.name="LAN · "+p.Label+" · SCP-"+RoleName(p.Origin);
                    b.transform.SetPositionAndRotation(p.Position,Quaternion.Euler(0,p.Yaw,0));lanBodies[p.Id]=b;lanBodyLooks[p.Id]=look;
                }
                if(b.activeSelf!=visible)b.SetActive(visible);if(!visible)continue;
                var t=b.transform;float f=1-Mathf.Exp(-16*Mathf.Min(.15f,Time.unscaledDeltaTime));
                t.position=(t.position-p.Position).sqrMagnitude>16*16?p.Position:Vector3.Lerp(t.position,p.Position,f);
                t.rotation=Quaternion.Slerp(t.rotation,Quaternion.Euler(0,p.Yaw,0),f);
            }
            lanGone.Clear();foreach(var kv in lanBodies)if(LanFind(kv.Key)==null)lanGone.Add(kv.Key);
            foreach(var id in lanGone){var b=lanBodies[id];if(b){b.SetActive(false);Destroy(b);}lanBodies.Remove(id);lanBodyLooks.Remove(id);}
        }
        void RefreshLanPickups(){
            lanPickups.Clear();if(!generated)return;
            foreach(var a in generated.GetComponentsInChildren<Interaction>())TrackLanGather(a);
        }
        void TrackLanGather(Interaction a){
            if(lan==null||a==null||a.Kind!=ActionKind.Gather||string.IsNullOrEmpty(a.Key)||!a.Key.StartsWith("forage/",StringComparison.Ordinal))return;
            if(lanPickups.Count>=1200){var gone=new List<string>();foreach(var kv in lanPickups)if(!kv.Value)gone.Add(kv.Key);foreach(var k in gone)lanPickups.Remove(k);}
            lanPickups[a.Key]=a;
        }
        bool RequestLanGather(Interaction a){
            if(!LanActive || a.Key==null || !a.Key.StartsWith("forage/",StringComparison.Ordinal))return false;
            if(!CanReceiveAll(a.Item,1)){Notice("В рюкзаке нет места");return true;}
            if(!collected.Contains(a.Key)&&Time.unscaledTime>=lanReuseAt){lanReuseAt=Time.unscaledTime+.15f;UpdateLanPose();lan.Claim(a.Key);}
            return true;
        }
        int ValidateLanGather(LanPeer peer,string key){
            if(world==null||!started||collected.Contains(key)||peer.Area!=0||peer.Space!="0")return -1;
            if(lanPickups.TryGetValue(key,out var real)&&real && real.gameObject.activeInHierarchy){
                return (real.transform.position-peer.Position).sqrMagnitude<=6*6?Supplies.Slot(real.Item):-1;
            }
            // Outside the host's streaming bubble, replay the authoritative coordinate/seed rolls.
            // A request carries only a stable key, never an item type, amount or claimed pickup position.
            var v=key.Split('/');if(v.Length!=5||v[0]!="forage"||!int.TryParse(v[1],out int x)||!int.TryParse(v[2],out int z)||
                !int.TryParse(v[4],out int n)||n<0||n>5||Math.Abs((long)x)>20000||Math.Abs((long)z)>20000)return -1;
            if(key!="forage/"+WorldLayout.Key(x,z)+"/"+v[3]+"/"+n)return -1;
            float dx=0,dz=0;int item;
            if(v[3]=="start"&&x==0&&z==0&&n<4){
                float[] xs={23.2f,24.76f,23.15f,25.22f},zs={13.55f,13.86f,15.46f,15.64f};
                dx=xs[n];dz=zs[n];item=n==0||n==3?Supplies.Stone:Supplies.Stick;
            }else if(v[3]=="camp"){
                if(!world.NaturalStockPoint(new Vector2Int(x,z),n,out var natural,out item))return -1;
                return (natural-peer.Position).sqrMagnitude<6*6?item:-1;
            }else if(v[3]=="mushroom"){
                if(!world.NaturalMushroomPoint(new Vector2Int(x,z),n,out var mushroom,out _))return -1;
                return (mushroom-peer.Position).sqrMagnitude<6*6?Supplies.Mushroom:-1;
            }else if(v[3]=="wild"){
                var r=new System.Random((int)WorldLayout.Hash(state.seed,x,z,2441));for(int i=0;i<=n;i++){dx=2+(float)r.NextDouble()*44;dz=2+(float)r.NextDouble()*44;r.Next(360);}
                item=(n%2)==0?Supplies.Stone:Supplies.Stick;
            }else return -1;
            var pos=new Vector3(x*48f+dx,0,z*48f+dz);if((new Vector2(pos.x-peer.Position.x,pos.z-peer.Position.z)).sqrMagnitude>5*5)return -1;
            if(v[3]=="wild"&&world.Sketch!=null&&(world.Sketch.Water(FlatPoint(pos))>-.3f||world.Sketch.Road(FlatPoint(pos))>-.3f||world.SketchOccupied(FlatPoint(pos))))return -1;
            pos.y=world.Height(pos.x,pos.z);return (pos-peer.Position).sqrMagnitude<6*6?item:-1;
        }
        void HideLanGather(string key){if(lanPickups.TryGetValue(key,out var a)&&a){var parent=a.transform.parent.gameObject;parent.SetActive(false);Destroy(parent);}lanPickups.Remove(key);}
        void ApplyLanGather(int winner,string key,int item){
            collected.Add(key);lanApplied.Add(key);HideLanGather(key);
            if(winner==LanSelfId){Receive(Supplies.Id[item],1);Sound("page",.34f);target=holding=null;}
        }
    }
}
