using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const int StorePhotoSeed=910173;
        bool storePhotoMode,storePhotoShowPrompt;

        IEnumerator CaptureStorePhotos()
        {
            // Use the ordinary New Expedition rules and generation, without reading or writing checkpoints.
            storePhotoMode=verifying=SaveDisk.TestMode=true;
            verifySketchWorld=true;
            verifyTerrainVersion=3;
            verifyShopVersion=verifyBridgeStyleVersion=verifyUrbanStyleVersion=verifyWorldLayoutVersion=1;
            Application.runInBackground=true;
            AudioListener.volume=0;
            Begin(StorePhotoSeed,AntiMemory,newWorld:true,respawn:true);
            Open(Panel.Pause);
            clock=ShiftLength*.32f;
            lastNight=relayDown=false;
            flashOn=false;
            noticeUntil=0;

            SketchShopPlot plot=default;
            foreach(var shop in world.CityShops)if(world.IsAnomalousShop(shop.Key)){plot=shop;break;}
            if(string.IsNullOrEmpty(plot.Key)){
                Debug.LogError("Sector 17 store photos: expedition contains no hidden entrance.");Application.Quit(2);yield break;
            }
            world.LoadAround(plot.Front,true);
            Physics.SyncTransforms();
            var door=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Enter && i.Code=="retail" && i.Key==plot.Key);
            if(door==null){
                Debug.LogError("Sector 17 store photos: genuine storefront did not stream.");Application.Quit(2);yield break;
            }
            Debug.Log("Sector 17 SCP-3008 photos: seed "+StorePhotoSeed+", latest new-expedition layout; taking pictures through the actual storefront.");
            Transform facade=door.transform.parent;
            var subject=facade.TransformPoint(new Vector3(0,1.55f,-2.36f));
            var camera=StoreFacadePhotoPoint(facade,plot,subject);
            PoseStorePhoto(camera,subject);
            yield return CaptureFrame("scp3008-exterior");

            // Capture the same physical door at interaction distance, with only its real prompt.
            var close=plot.Front+facade.right*.36f;
            close.y=world.DriveGround(close.x,close.z)+.12f;
            PoseStorePhoto(close,door.transform.position);
            target=FindInteraction();
            if(target!=door){PoseStorePhoto(plot.Front,door.transform.position);target=FindInteraction();}
            storePhotoShowPrompt=target==door;
            yield return CaptureFrame("scp3008-door");

            // Verify that the door actually enters SCP-3008; do not capture its interior.
            if(!ShopPressFrom(plot.Front,door) || location!=Location.Store || interior==null){
                Debug.LogError("Sector 17 store photos: normal interaction did not open SCP-3008.");Application.Quit(2);yield break;
            }
            Application.Quit(0);
        }

        Vector3 StoreFacadePhotoPoint(Transform facade,SketchShopPlot plot,Vector3 subject)
        {
            Vector3 fallback=plot.Front-facade.forward*2.7f;
            fallback.y=world.DriveGround(fallback.x,fallback.z)+.10f;
            var options=new[]{
                new Vector2(-4.5f,-10.65f),new Vector2(4.5f,-10.65f),new Vector2(-3.3f,-11.15f),new Vector2(3.3f,-11.15f),
                new Vector2(-.8f,-9.6f),new Vector2(.8f,-9.6f),new Vector2(0,-8.7f)};
            foreach(var candidate in options){
                var p=facade.TransformPoint(new Vector3(candidate.x,0,candidate.y));
                p.y=world.DriveGround(p.x,p.z)+.10f;
                if(Mathf.Abs(p.y-facade.position.y)>1.65f)continue;
                if(world.Sketch.Water(FlatPoint(p))>-.45f)continue;
                var at=p+Vector3.up*1.65f;
                if(!Physics.Linecast(at,subject,out var hit,NoclipGroundMask,QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(facade))
                    return p;
            }
            return fallback;
        }

        void PoseStorePhoto(Vector3 feet,Vector3 lookAt)
        {
            var head=feet+Vector3.up*1.64f;
            var forward=lookAt-head;
            Teleport(feet,Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg);
            eye.transform.localPosition=Vector3.up*1.64f;
            pitch=-Mathf.Atan2(forward.y,new Vector2(forward.x,forward.z).magnitude)*Mathf.Rad2Deg;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
            UpdateAmbience();
            monitor.Helmet=false;
            viewArms.gameObject.SetActive(false);
        }
    }

}
