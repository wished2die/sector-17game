#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Sector17;
using UnityEngine.SceneManagement;

public class FleetRunCheck:MonoBehaviour
{
    [MenuItem("Tools/Sector 17/Fleet/Test drives")]
    static void Check()
    {
        if(SceneManager.GetActiveScene().name!="FleetQA" || Application.isPlaying)return;
        SessionState.SetBool("FleetTest",true);EditorApplication.isPlaying=true;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch()
    {
        if(!SessionState.GetBool("FleetTest",false))return;
        SessionState.EraseBool("FleetTest");new GameObject("QA").AddComponent<FleetRunCheck>();
    }
    RustPlayerController driver;
    Vector2 axes;
    bool brake;
    void Update(){if(driver && driver.Vehicle.Driving)driver.Vehicle.Drive(axes,brake,false,false);}
    IEnumerator Start()
    {
        Application.runInBackground=true;Time.timeScale=2.5f;
        var cars=FindObjectsByType<RustVehiclePhysics>(FindObjectsSortMode.None);
        var land=new GameObject("Range").AddComponent<Terrain>();land.terrainData=new TerrainData{size=new Vector3(180,1,180)};
        land.transform.position=new Vector3(-90,-2,-90);land.enabled=false;
        var player=Instantiate(Resources.Load<GameObject>("Sector17/RustPlayer")).GetComponent<RustPlayerController>();
        driver=player;
        player.Initialize(Camera.main,land,cars[0],null,true);
        int passed=0;
        foreach(var car in cars)
        {
            var wheels=car.GetComponentsInChildren<WheelCollider>(true);
            var triangles=car.GetComponentsInChildren<MeshFilter>().Sum(m=>Enumerable.Range(0,m.sharedMesh.subMeshCount).Sum(s=>(long)m.sharedMesh.GetIndexCount(s)/3));
            bool valid=car.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).All(m=>m&&m.shader.isSupported&&!m.shader.name.Contains("Error"));
            player.Warp(car.transform.position+Vector3.right*2,0);
            bool enter=player.Vehicle.TryEnter(car);
            var audioRig=car.GetComponent<RustCarAudio>();
            float peak=0;int ground=0;
            for(int j=0;j<90;j++)
            {
                axes=j<19?Vector2.zero:Vector2.up;brake=false;
                player.Vehicle.Drive(axes,false,j==1,false);
                yield return new WaitForFixedUpdate();
                peak=Mathf.Max(peak,car.SpeedKmh);ground=Mathf.Max(ground,wheels.Count(w=>w.isGrounded));
            }
            bool hud=player.HUD.CarPanelVisible;
            bool audioOk=audioRig.EngineIdle && audioRig.EngineIdle.clip && audioRig.EngineIdle.spatialBlend>.99f;
            for(int j=0;j<190 && car.SpeedKmh>.9f;j++)
            {
                brake=true;axes=Vector2.zero;player.Vehicle.Drive(Vector2.zero,true,false,false);
                yield return new WaitForFixedUpdate();
            }
            bool lamps=car.HeadlightsOn;
            bool stops=car.GetComponentsInChildren<Light>().Any(l=>l.name.StartsWith("Brake")&&l.enabled);
            player.Vehicle.Drive(Vector2.zero,true,false,true);
            bool recovering=car.IsPushing;
            for(int j=0;j<90;j++){player.Vehicle.Drive(Vector2.zero,true,false,false);yield return new WaitForFixedUpdate();}
            bool flip=recovering&&!car.IsPushing&&car.transform.up.y>.91f;
            bool exit=player.Vehicle.TryExit();
            bool ok=stops&&flip&&enter&&exit&&valid&&lamps&&hud&&audioOk&&ground==wheels.Length&&peak>4&&triangles>=35000&&triangles<=85000;
            Debug.Log($"FLEET_TEST {car.name} pass={ok} triangles={triangles} mats={valid} stops={stops} reset={flip} enter={enter} exit={exit} lamps={lamps} audio={audioOk} HUD={hud} grounded={ground}/{wheels.Length} peak={peak:F1} end={car.SpeedKmh:F1} exhaust={car.GetComponent<RustCarVFX>().ExhaustEmitCount}");
            if(ok)passed++;
            if(!exit)break;
            yield return null;
        }
        Debug.Log($"FLEET_END {passed}/{cars.Length}");
        Time.timeScale=1;EditorApplication.isPlaying=false;
    }
}

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        [MenuItem("Tools/Sector 17/Fleet/Test expedition")]
        static void TestExpedition()
        {
            if(Application.isPlaying || SceneManager.GetActiveScene().isDirty)return;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Expedition.unity");
            SessionState.SetBool("FleetMap",true);EditorApplication.isPlaying=true;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void FleetMapCheck()
        {
            if(!SessionState.GetBool("FleetMap",false))return;
            SessionState.EraseBool("FleetMap");SaveDisk.TestMode=true;
            var game=FindFirstObjectByType<SectorGame>();
            if(game) game.StartCoroutine(game.TestLocations());
            else {Debug.LogError("Expedition unavailable");EditorApplication.isPlaying=false;}
        }
        IEnumerator TestLocations()
        {
            yield return null;
            verifying=verifySketchWorld=true;
            verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(874321,AntiMemory,newWorld:true,respawn:true);Open(null);
            yield return null;
            var fleet=generated.GetComponentsInChildren<RustVehiclePhysics>(true);
            Debug.Log("FLEET_PARKING "+fleet.Length+" "+string.Join(" ",fleet.Select(v=>v.name+" "+v.transform.position)));
            var manager=generated.GetComponentInChildren<VehicleSpawnerManager>(true);
            int passed=0;
            for(int i=0;i<7;i++)
            {
                TransportAt(world.Base);
                verifying=false;Debug.Log($"FLEET_AVAILABLE {FleetAvailable} player={PlayerPosition} base={world.Base}");manager.selected=i;manager.SpawnSelected();verifying=true;
                Physics.SyncTransforms();
                var car=world.LastSummonedCar;
                bool entered=false,left=false;
                if(car)
                {
                    foreach(var door in car.GetComponentsInChildren<Interaction>())
                    {
                        if(door.Kind!=ActionKind.Vehicle)continue;
                        var pos=door.transform.position+car.transform.right*(door.transform.localPosition.x<0?-1.27f:1.27f);
                        pos.y=world.DriveGround(pos.x,pos.z)+.15f;
                        if(!TransportAim(door,pos))continue;
                        AdvanceInteraction(FindInteraction(),true,true,.02f);
                        entered=driving&&drivenCar==car;
                        if(entered){left=ExitVehicle();break;}
                    }
                }
                Debug.Log($"FLEET_MAP {manager.vehicles[i].name} spawned={car!=null} entered={entered} exited={left}");
                if(entered&&left)passed++;
                if(driving)ExitVehicle(true);
                world.ClearSummonedCars();yield return null;
            }
            Debug.Log($"FLEET_MAP_END {passed}/7");
            EditorApplication.isPlaying=false;
        }
    }
}
#endif
