using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Detailed, existing Radtown modular rooms/facades, not a primitive shell.
    // Called only for layout V6; earlier city and annex generators remain unmodified.
    internal static class BranchBuildingMaterialization
    {
        internal static RadtownBuildingResult Build(Transform parent,UrbanLot lot,IndustrialArt art)
        {
            RadtownArchetype a;
            RadtownBuildingKind kind;
            RadtownFootprint shape=RadtownFootprint.Rectangle;
            string wall="CrackedConcrete",metal="RustSteel",wood="WeatheredPlanks";
            bool large=lot.Size.x>=14&&lot.Size.y>=14;
            switch(lot.Kind){
                case UrbanBuildingKind.PanelTower:a=RadtownArchetype.Residential9;kind=RadtownBuildingKind.Residential;break;
                case UrbanBuildingKind.Apartment:a=RadtownArchetype.Residential5;kind=RadtownBuildingKind.Residential;shape=large?RadtownFootprint.L:shape;break;
                case UrbanBuildingKind.RowHouse:a=RadtownArchetype.Residential5;kind=RadtownBuildingKind.Residential;wall="OldBrick";break;
                case UrbanBuildingKind.Office:a=RadtownArchetype.Administration;kind=RadtownBuildingKind.Administrative;break;
                case UrbanBuildingKind.School:a=RadtownArchetype.Administration;kind=RadtownBuildingKind.Administrative;shape=large?RadtownFootprint.U:shape;wall="OldBrick";break;
                case UrbanBuildingKind.Clinic:a=RadtownArchetype.Administration;kind=RadtownBuildingKind.Administrative;wall="DampConcreteMoss";shape=large?RadtownFootprint.L:shape;break;
                case UrbanBuildingKind.Retail:a=RadtownArchetype.Administration;kind=RadtownBuildingKind.Administrative;wall="OldBrick";break;
                case UrbanBuildingKind.Workshop:a=RadtownArchetype.Factory;kind=RadtownBuildingKind.Industrial;metal="CorrugatedRust";break;
                case UrbanBuildingKind.Garage:a=RadtownArchetype.Railway;kind=RadtownBuildingKind.Depot;metal="CorrugatedRust";break;
                default:a=RadtownArchetype.Military;kind=RadtownBuildingKind.Military;wall="DampConcreteMoss";break;
            }
            // Use existing licensed photographed HDRP/Lit assets on module slots.
            // Clouded glass retains the authored Radtown transparent shader.
            var fallback=RadtownMaterialGenerator.GetMaterials();
            var palette=new[]{art.ArchitecturePaint(wall,fallback[0]), art.ArchitecturePaint(metal,fallback[1]),
                art.ArchitecturePaint(wood,fallback[2]),fallback[3]};
            var s=new RadtownBuildingSettings{Seed=lot.Style,Width=lot.Size.x-.4f,Depth=lot.Size.y-.4f,
                Floors=lot.Floors,Decay=.28f+((uint)lot.Style%100)*.005f,Shape=shape,Kind=kind,
                Archetype=a,ExactDoorways=true,GroundFloorLoot=true};
            var result=RadtownBuildingGenerator.Build(parent,s,palette);
            // V6 only: the production F ray uses layer 8 for solid occluders.
            // Preserve all specialized layers and trigger/interaction objects.
            foreach(var solid in result.Root.GetComponentsInChildren<MeshCollider>(true))
                if(solid.enabled&&!solid.isTrigger&&solid.sharedMesh&&solid.gameObject.layer==0)
                    solid.gameObject.layer=8;
            return result;
        }

        internal static List<RadtownLootSocket> LootSelection(RadtownBuildingResult result)
        {
            // Reserve one accessible point per distinct floor, then choose spread-out
            // levels (ground, middle and upper). Never spawn a crate inside a door sweep.
            var floors=new SortedDictionary<int,RadtownLootSocket>();
            foreach(var s in result.LootSockets){
                if(!s.Marker)continue;
                int floor=Mathf.FloorToInt(s.Marker.localPosition.y/result.FloorHeight);
                bool clear=true;
                foreach(var door in result.Doorways){
                    if(Mathf.Abs(s.Marker.localPosition.y-door.Position.y)>1.45f)continue;
                    var hinge=door.Position+Quaternion.Euler(0,door.Yaw,0)*new Vector3(-BranchDoorMesh.LeafW*.5f,0,0);
                    var d=s.Marker.localPosition-hinge;d.y=0;
                    if(d.sqrMagnitude<1.56f*1.56f){clear=false;break;}
                }
                if(clear&&!floors.ContainsKey(floor))floors.Add(floor,s);
            }
            var ordered=new List<RadtownLootSocket>(floors.Values);
            if(ordered.Count<=3)return ordered;
            return new List<RadtownLootSocket>{ordered[0],ordered[ordered.Count/2],ordered[ordered.Count-1]};
        }

        internal static List<BranchDoorLeaf> AttachDoors(RadtownBuildingResult result,SectorGame game,string key,IndustrialArt art,UrbanBuildingKind kind)
        {
            bool wood=kind==UrbanBuildingKind.RowHouse||kind==UrbanBuildingKind.Apartment||kind==UrbanBuildingKind.Clinic||kind==UrbanBuildingKind.School;
            var fallback=RadtownMaterialGenerator.GetMaterials();
            var finish=art.ArchitecturePaint(wood?"WeatheredPlanks":"CorrugatedRust",fallback[wood?2:1]);
            var hardware=art.ArchitecturePaint("RustSteel",fallback[1]);
            var list=new List<BranchDoorLeaf>(result.Doorways.Count);
            foreach(var door in result.Doorways){
                if(door.Width<1.195f||door.Height<2.195f)continue; // never obstruct a narrower accidental hole
                list.Add(BranchDoorLeaf.Create(result.Root,door,game,key+"/"+door.Id,finish,hardware,wood));
            }
            return list;
        }
    }

    internal sealed partial class ZoneWorld
    {
        void BuildBranchLot(Transform building,UrbanLot lot)
        {
            var result=BranchBuildingMaterialization.Build(building,lot,art);
            string key="urban-house/"+lot.City+"/"+lot.Id;
            building.gameObject.AddComponent<RadtownWorldMarker>().StableKey=key;
            BranchBuildingMaterialization.AttachDoors(result,game,key,art,lot.Kind);
            if(lot.Crate){
                var sockets=BranchBuildingMaterialization.LootSelection(result);
                for(int i=0;i<sockets.Count;i++){
                    var socket=sockets[i];
                    var loc=building.InverseTransformPoint(socket.Marker.position);
                    game.PlaceHouseCrate(building,loc,key+"/"+socket.Id,lot.Style^83217^i);
                }
            }
        }
    }
}
