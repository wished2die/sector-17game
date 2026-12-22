using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyFieldUpdate()
        {
            var oldPath=SaveDisk.SlotTestDirectory;
            int terrain=verifyTerrainVersion,urban=verifyUrbanStyleVersion,layout=verifyWorldLayoutVersion;
            bool sketch=verifySketchWorld;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","FieldUpdate-"+Guid.NewGuid().ToString("N"));
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyUrbanStyleVersion=2;verifyWorldLayoutVersion=1;
                bool open=OpenWildFixture(1,FaunaTestSeed);
                Check(open,"field update opens an isolated expedition");
                if(!open)yield break;
                yield return null;

                ResetFootMotion();
                float walk=FootMoveSpeed(false),run=FootMoveSpeed(true);
                var takeoff=FootVelocity(Vector3.forward,run,true,true,true,.025f);
                var carry=FootVelocity(Vector3.zero,walk,false,false,false,.11f);
                ResetFootMotion();
                var ordinary=FootVelocity(Vector3.forward,walk,true,true,false,.025f);
                Check(takeoff.z>run && carry.z>run*.90f && ordinary.z<takeoff.z,"running jump carries forward launch speed");

                var fence=IndustrialArt.Group(generated,"Collision fixture",PlayerPosition+Vector3.up*3+Vector3.forward*3);
                ZoneWorld.FenceBlocker(fence,Vector3.zero,new Vector3(2,1.3f,.04f));
                var beam=art.Box(fence,"Заграждение · перекладина",Vector3.up*.39f,new Vector3(2,.07f,.07f),art.Metal,true);
                Physics.SyncTransforms();
                var from=fence.position-Vector3.forward*2;
                bool obstructs=Physics.Raycast(from,Vector3.forward,out _,3,1<<8,QueryTriggerInteraction.Ignore);
                bool gap=!RangedRay(from,Vector3.forward,3,out _);
                bool steel=RangedRay(from+Vector3.up*.39f,Vector3.forward,3,out var impact)&&impact.collider.gameObject==beam;
                Check(obstructs&&gap&&steel,"player barrier blocks movement while only the fence beam catches a shot");
                Destroy(fence.gameObject);

                Receive("backpack");
                EquipBackpack();
                Check(BackpackEquipped && state.packLayout.Length==BaseBagSlots+4 &&
                    Array.IndexOf(state.packLayout,Supplies.Backpack+1)<0,"backpack equips without occupying an inventory cell");
                state.pack[Supplies.Bone]=2;SyncPackSlots();
                int slot=Array.IndexOf(state.packLayout,Supplies.Bone+1);
                if(slot>=0)MoveInPack(false,slot,false,BaseBagSlots);
                UnequipBackpack();
                Check(BackpackEquipped && state.packLayout[BaseBagSlots]==Supplies.Bone+1,"full backpack equipment slot cannot hide stored items");
                if(slot>=0)MoveInPack(false,BaseBagSlots,false,slot);
                UnequipBackpack();
                Check(!BackpackEquipped && state.packLayout.Length==BaseBagSlots,"empty backpack can return to inventory");

                state.pack[Supplies.Berries]=1;state.pack[Supplies.CookedMeat]=1;
                health=MaxHealth*.5f;stamina=0;
                UseSupply(Supplies.Berries);
                var berries=stamina;
                UseSupply(Supplies.CookedMeat);
                Check(berries>0 && stamina>berries*3 && state.pack[Supplies.CookedMeat]==0,"berries and cooked meat replenish stamina with different strengths");

                RunCommand("flyspeed 28");
                Check(Mathf.Approximately(flySpeed,28) && !noclipActive,"flyspeed configures flight without enabling it");
                flySpeed=40;
                Open(Panel.Map);
                float original=AtlasMpp;
                SetAtlasView(FlatPoint(PlayerPosition),3.64f);
                SetAtlasPin(FlatPoint(PlayerPosition)+Vector2.right*20,"Полевая метка",SiteKind.None);
                Check(atlasTargetScale<original && pinned && NavigationText=="Полевая метка","atlas supports zoom and free placement of a field marker");
                Open(null);
                yield return VerifyHuntingCamp();
            }
            finally
            {
                verifySketchWorld=sketch;verifyTerrainVersion=terrain;verifyUrbanStyleVersion=urban;verifyWorldLayoutVersion=layout;
                SaveDisk.SlotTestDirectory=oldPath;
                Open(Panel.Main);
            }
        }
    }
}
