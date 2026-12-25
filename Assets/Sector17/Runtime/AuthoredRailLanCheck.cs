using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string RailLanTag="RA084_";
        IEnumerator VerifyAuthoredRailLan(bool host)
        {
            if(!SaveDisk.TestMode||!verifying||lan!=null){Check(false,"084 LAN isolated QA only");yield break;}
            int port=0;foreach(var arg in Environment.GetCommandLineArgs())
                if(arg.StartsWith("-sector17-lan-port=",StringComparison.Ordinal))int.TryParse(arg.Substring(19),out port);
            if(port<1024||port>65535){Check(false,"084 LAN explicit loopback port required");yield break;}
            const int seed=781433;
            string oldDir=SaveDisk.SlotTestDirectory,isolated=Path.Combine(Application.temporaryCachePath,"PlayerCheck","RailLAN-"+Guid.NewGuid().ToString("N"));
            SaveDisk.SlotTestDirectory=isolated;bool oldCreative=creativeMode;
            LanPeer Remote()=>LanRoster.FirstOrDefault(x=>x.Id!=LanSelfId);
            bool Chat(string m)=>lanLines.Exists(x=>x.Body==RailLanTag+m);
            bool A(bool ok,string label){Check(ok,"084 LAN: "+label);return ok;}
            IEnumerator Wait(Func<bool> done,float seconds=40){double end=Time.realtimeSinceStartupAsDouble+seconds;while(!done()&&Time.realtimeSinceStartupAsDouble<end&&LanActive)yield return null;}
            IEnumerator JoinWait(Func<bool> done,float seconds=130){double end=Time.realtimeSinceStartupAsDouble+seconds;while(!done()&&Time.realtimeSinceStartupAsDouble<end)yield return null;}
            double sentAt=-10;
            IEnumerator Send(string m){
                while(Time.realtimeSinceStartupAsDouble-sentAt<.60)yield return null;sentAt=Time.realtimeSinceStartupAsDouble;
                bool sent=LanSendText(RailLanTag+m);Debug.Log($"084 LAN send={m}:{sent}");if(!sent)A(false,"send "+m);
            }
            try{
                if(host){
                    verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                    verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=RailConsistGeometry.Layout;verifyNoStarterBase=true;
                    bool initialized=OpenWildFixture(1,seed)&&state.worldLayoutVersion==11&&state.railArtVersion==1&&AuthoredRailBankCheck()&&world.RailTraffic.AuthoredStock;
                    if(initialized)yield return Rail084AwaitInitialPose();
                    if(!A(initialized&&AuthoredRailGeometry(),"real solo new layout11 authored stock already materialized"))yield break;
                    var rail=world.RailTraffic;string fingerprint=AuthoredRailFingerprint();
                    creativeMode=true;if(!A(LanHost(port)&&ReferenceEquals(rail,world.RailTraffic)&&rail.AuthoredStock&&AuthoredRailRequested&&fingerprint==AuthoredRailFingerprint(),
                        "opening LAN mid-world preserves real authored geometry, dispatcher and timetable contract"))yield break;
                    Debug.Log($"Sector17 AUTHORED RAIL LAN host ready {port} fingerprint={fingerprint}");
                    yield return Wait(()=>Remote()!=null,120);
                    if(!A(Remote()!=null,"actual peer roster"))yield break;
                    int id=Remote().Id,role=Remote().Origin;
                    yield return Send("GEOM_"+fingerprint);yield return Wait(()=>Chat("GEOM_OK_"+fingerprint),85);
                    if(!A(Chat("GEOM_OK_"+fingerprint)&&rail.AuthoredStock,"actual guest confirmed identical route/stops/model/body/coupler fingerprint"))yield break;
                    int station=-1;
                    // Independent legacy timetable phases are deliberately not asserted
                    // as network-synchronized. Each client exercises identical actual stock.
                    for(int i=0;i<rail.StationCount&&station<0;i++){
                        bool ok=false;yield return AuthoredRailBoardAt(i,(b,side)=>ok=b,false);
                        if(ok)station=i;
                    }
                    if(!A(station>=0,"host actual authored passenger boarding/seat/deck exit"))yield break;
                    yield return Send("BOARD_"+station);
                    bool PeerAtDeck()=>Remote()!=null&&Remote().Area==0&&Remote().Space=="0"&&lan.CarPoseFresh(Remote())&&
                        Vector3.Distance(Remote().Position,PlayerPosition)<7f;
                    yield return Wait(()=>Chat("AT_STATION")&&PeerAtDeck(),85);
                    if(!A(Chat("AT_STATION")&&PeerAtDeck(),"host independently sees approved fresh guest arrival on same real station"))yield break;
                    yield return Send("BOARD_CAN_PRESS");yield return Wait(()=>Chat("BOARD_OK")&&PeerAtDeck(),85);
                    if(!A(Chat("BOARD_OK")&&PeerAtDeck()&&rail.AuthoredStock&&fingerprint==AuthoredRailFingerprint(),
                        "guest actual same model passenger board/seat/deck exit; host sees real exterior pose near platform"))yield break;
                    yield return Send("BOARD_ACK");yield return Wait(()=>LanRoster.Count==1,55);
                    if(!A(LanRoster.Count==1&&rail.AuthoredStock,"clean guest leave keeps host authored dispatcher"))yield break;
                    yield return Wait(()=>Chat("REJOIN_"+fingerprint)&&Remote()!=null&&Remote().Id==id&&Remote().Origin==role,120);
                    if(!A(Chat("REJOIN_"+fingerprint)&&Remote()!=null&&Remote().Id==id&&Remote().Origin==role&&rail.AuthoredStock,
                        "actual rejoin identity and identical authored geometry"))yield break;
                    yield return Send("FINAL_ACK");yield return Wait(()=>LanRoster.Count==1,50);
                }else{
                    var fixture=SlotFixtureSave(seed,47);fixture.worldLayoutVersion=10;fixture.mapVersion=1;fixture.terrainVersion=4;
                    fixture.shopVersion=fixture.bridgeStyleVersion=1;fixture.urbanStyleVersion=4;fixture.noStarterBase=true;
                    if(!A(SaveDisk.CreateSlot(3,fixture)&&SaveDisk.Write(fixture)&&MakeSurvivalLanSoloFogSentinel(seed),"prior same-seed V10 slot/legacy/solo map journal"))yield break;
                    var baseline=SurvivalLanFiles(isolated);string endpoint="127.0.0.1:"+port.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if(!A(baseline.Count>=5&&baseline.ContainsKey("/expedition-"+seed+".json")&&baseline.ContainsKey("/world-slots-v1/slot-03/checkpoint.json")&&baseline.ContainsKey("/field-maps/solo-"+seed+".bin"),"prior exact save SHA baseline"))yield break;
                    bool joined=LanJoin("127.0.0.1",port);yield return JoinWait(()=>started&&LanActive&&lanGuestWorld);
                    if(joined&&started&&LanActive)yield return Rail084AwaitInitialPose();
                    if(!A(joined&&started&&LanActive&&state.worldLayoutVersion==11&&state.railArtVersion==1&&AuthoredRailRequested&&world.RailTraffic.AuthoredStock&&AuthoredRailGeometry(),
                        "actual negotiated layout11 guest uses authored stock, not legacy"))yield break;
                    string fingerprint=AuthoredRailFingerprint();int id=LanSelfId,role=state.role;
                    yield return Wait(()=>Chat("GEOM_"+fingerprint),55);
                    if(!A(Chat("GEOM_"+fingerprint),"actual host fingerprint equals guest real model geometry and routes"))yield break;
                    yield return Send("GEOM_OK_"+fingerprint);
                    int station=-1;double end=Time.realtimeSinceStartupAsDouble+90;
                    while(station<0&&Time.realtimeSinceStartupAsDouble<end&&LanActive){
                        foreach(var line in lanLines)if(line.Body.StartsWith(RailLanTag+"BOARD_",StringComparison.Ordinal)&&
                            int.TryParse(line.Body.Substring((RailLanTag+"BOARD_").Length),out int n))station=n;
                        if(station<0)yield return null;
                    }
                    // Actual host-authorized cross-map TP occurs first. The test only
                    // phase-aligns each local timetable for the already loaded station.
                    bool requested=station>=0&&Remote()!=null&&lan.RequestSelfTeleport(Remote().Id);
                    yield return Wait(()=>requested&&Remote()!=null&&Vector3.Distance(PlayerPosition,Remote().Position)<4f,60);
                    if(!A(requested&&Remote()!=null&&Vector3.Distance(PlayerPosition,Remote().Position)<4f,
                        "actual approved guest TP to host at real station"))yield break;
                    UpdateLanPose();yield return Send("AT_STATION");yield return Wait(()=>Chat("BOARD_CAN_PRESS"),70);
                    bool boarded=false;
                    if(Chat("BOARD_CAN_PRESS"))yield return AuthoredRailBoardAt(station,(b,side)=>boarded=b,false);
                    UpdateLanPose();
                    if(!A(boarded,"guest actual same selected model boards, seats and exits at actual deck"))yield break;
                    yield return Send("BOARD_OK");yield return Wait(()=>Chat("BOARD_ACK"),50);
                    A(Chat("BOARD_ACK")&&!WriteCurrentCheckpoint()&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"084 explicit denied"),"guest cannot write prior saves");
                    verifying=false;LanStop();verifying=true;
                    A(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"084 clean leave"),"clean leave preserves every prior save byte");
                    joined=LanJoin("127.0.0.1",port);yield return JoinWait(()=>started&&LanActive&&lanGuestWorld);
                    if(!A(joined&&started&&LanActive&&LanSelfId==id&&state.role==role&&world.RailTraffic.AuthoredStock&&
                        AuthoredRailFingerprint()==fingerprint,"actual late rejoin same authored geometry and role"))yield break;
                    yield return Send("REJOIN_"+fingerprint);yield return Wait(()=>Chat("FINAL_ACK"),55);
                    bool ack=Chat("FINAL_ACK");verifying=false;LanStop();verifying=true;
                    A(ack&&!started&&!LanActive,"final pair handshake and clean leave");
                    A(SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"084 final leave"),"all prior local save bytes preserved");
                }
            }finally{verifying=true;if(lan!=null)LanStop();if(started)BackToTitle();creativeMode=oldCreative;SaveDisk.SlotTestDirectory=oldDir;}
        }
    }
}
