using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string LootTestTag="house loot: ";

        bool LootAim(Interaction chest,Vector3 feet)
        {
            var toward=chest.transform.position-feet;
            Teleport(feet,Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg);
            toward=chest.transform.position-eye.transform.position;
            pitch=-Mathf.Atan2(toward.y,Mathf.Sqrt(toward.x*toward.x+toward.z*toward.z))*Mathf.Rad2Deg;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
            return FindInteraction()==chest;
        }

        bool LootStandingRay(Interaction chest,out Vector3 feet)
        {
            var p=chest.transform.position;
            foreach(float distance in new[]{1.24f,1.60f,1.98f,2.35f,.86f})
            for(int i=0;i<16;i++)
            {
                var dir=Quaternion.Euler(0,22.5f*i,0)*Vector3.forward;
                var origin=p+dir*distance+Vector3.up*.27f;
                if(!Physics.Raycast(origin,Vector3.down,out var hit,1.95f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                    hit.normal.y<.8f || hit.collider is CharacterController || p.y-hit.point.y<.25f || p.y-hit.point.y>1.3f)continue;
                var pos=hit.point+Vector3.up*.075f;
                if(Physics.CheckCapsule(pos+Vector3.up*.32f,pos+Vector3.up*1.43f,.29f,1<<8,QueryTriggerInteraction.Ignore))continue;
                if(LootAim(chest,pos)){feet=pos;return true;}
            }
            feet=default;
            return false;
        }

        bool LootActivate(Interaction chest,Vector3 feet)
        {
            if(chest==null || !LootAim(chest,feet))return false;
            var hit=FindInteraction();
            AdvanceInteraction(hit,true,true,.02f);
            if(hit.Hold>0 && holding==hit)AdvanceInteraction(hit,false,true,4+hit.Hold);
            return panel==Panel.Inventory && activeHouseCrate!=null && activeHouseCrate.key==chest.Key;
        }

        Interaction LootFindCrate(string key)=>Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>
            i.gameObject.activeInHierarchy && i.Kind==ActionKind.HouseCrate && i.Key==key);

        static void SetLootCell(HouseCrateRecord crate,int i,int id,int count)
        {crate.slots[i]=count>0?id+1:0;crate.counts[i]=count;}

        long[] LootTotals(HouseCrateRecord crate)
        {
            var totals=new long[state.pack.Length];
            for(int item=0;item<totals.Length;item++)totals[item]=state.pack[item];
            for(int i=0;i<crate.slots.Length;i++)if(crate.slots[i]>0)totals[crate.slots[i]-1]+=crate.counts[i];
            return totals;
        }
        static bool LootEqual<T>(T[] a,T[] b)
        {
            if(a==null || b==null || a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)if(!EqualityComparer<T>.Default.Equals(a[i],b[i]))return false;
            return true;
        }

        bool LootUniquePlayerPlacements()
        {
            for(int id=0;id<state.pack.Length;id++)
            {
                int matching=0;
                foreach(int value in state.packLayout)if(value==id+1)matching++;
                foreach(int value in state.packBelt)if(value==id+1)matching++;
                if(matching!=(state.pack[id]>0?1:0))return false;
            }
            return true;
        }

        void LootResetForTransfer(HouseCrateRecord crate)
        {
            Array.Clear(state.pack,0,state.pack.Length);
            Array.Clear(state.packLayout,0,state.packLayout.Length);
            Array.Clear(state.packBelt,0,state.packBelt.Length);
            if(crate!=null)
            {
                Array.Clear(crate.slots,0,crate.slots.Length);
                Array.Clear(crate.counts,0,crate.counts.Length);
            }
            SyncPackSlots();
        }

        IEnumerator VerifyHouseLoot()
        {
            string tag=LootTestTag;
            if(world==null || world.TerrainVersion<3 || world.UrbanPlan==null)
            {Check(false,tag+"diagnostics run in the current procedural-city generator");yield break;}

            Interaction chest=null;Vector3 feet=default;Vector3 block=default;
            foreach(var house in world.UrbanPlan.Buildings)
            {
                if(!house.Crate)continue;
                var p=house.Center;
                block=new Vector3(p.x,world.Height(p.x,p.y),p.y);
                world.LoadAround(block,true);Physics.SyncTransforms();
                var attempt=LootFindCrate("house-crate/urban-house/"+house.City+"/"+house.Id);
                if(attempt!=null && LootStandingRay(attempt,out feet))
                {chest=attempt;break;}
            }
            Check(chest!=null,tag+"a seeded city house streams a usable chest with a clear E-ray from standing space");
            if(chest==null)yield break;

            var crateKey=chest.Key;
            var cratePosition=chest.transform.position;
            clock=ShiftLength*.35f;noticeUntil=0;UpdateAmbience();
            yield return CaptureFrame("sketch-loot-crate");
            Check(LootActivate(chest,feet),tag+"production E input opens the chest alongside the backpack");
            if(activeHouseCrate==null)yield break;

            var crate=activeHouseCrate;
            int[] initialSlots=(int[])crate.slots.Clone(), initialCounts=(int[])crate.counts.Clone();
            int[] initialPack=(int[])state.pack.Clone(), initialBag=(int[])state.packLayout.Clone(), initialBelt=(int[])state.packBelt.Clone();
            int initialSelection=state.activeBeltSlot;
            Check(crate.slots.Length==HouseCrateSlots && crate.counts.Length==HouseCrateSlots &&
                Array.Exists(crate.counts,count=>count>0),tag+"a new chest grants deterministic nonempty starter loot across a twelve-slot grid");
            bool separate=true;
            for(int i=0;i<HouseCrateSlots;i++)
            {
                var rc=HouseCrateRect(i);
                separate &= rc.width>30 && rc.height>30 && rc.xMin>0 && rc.yMin>0 && rc.xMax<1280 && rc.yMax<720;
                for(int j=0;j<i;j++)separate &= !rc.Overlaps(HouseCrateRect(j));
                for(int j=0;j<PackColumns*Rows;j++)separate &= !rc.Overlaps(PackRect(false,j));
                for(int j=0;j<BeltCount;j++)separate &= !rc.Overlaps(PackRect(true,j));
            }
            Check(separate,tag+"rendered crate slots do not overlap each other, the backpack or its active belt");
            yield return CaptureFrame("sketch-loot-inventory");

            LootResetForTransfer(crate);
            int stone=Supplies.Stone, wood=Supplies.Wood;
            SetLootCell(crate,0,stone,7);
            var expected=LootTotals(crate);
            var point=HouseCrateRect(0).center;
            var other=new Event {type=EventType.KeyDown,keyCode=KeyCode.J,character='j',mousePosition=point};
            bool ignored=!RouteHouseQuickKey(other) && other.type==EventType.KeyDown && crate.counts[0]==7;
            var hotkey=new Event {type=EventType.KeyDown,keyCode=KeyCode.H,character='h',mousePosition=point};
            bool handled=RouteHouseQuickKey(hotkey) && hotkey.type==EventType.Used;
            Check(ignored && handled && state.pack[stone]==7 && crate.counts[0]==0 &&
                Array.IndexOf(state.packLayout,stone+1)>=0 && LootEqual(expected,LootTotals(crate)) &&
                LootUniquePlayerPlacements(),tag+"the real H routing moves hovered loot to the backpack exactly once and leaves other keys alone");

            SetLootCell(crate,1,wood,4);
            var heldTotals=LootTotals(crate);
            SweepQuickPack(HouseCrateRect(1).center);
            SweepQuickPack(HouseCrateRect(1).center);
            Check(state.pack[wood]==4 && crate.counts[1]==0 && LootEqual(heldTotals,LootTotals(crate)) &&
                LootUniquePlayerPlacements(),tag+"holding H and sweeping across a second slot collects once without auto-repeat duplication");
            RouteHouseQuickKey(new Event {type=EventType.KeyUp,keyCode=KeyCode.H,mousePosition=point});
            SetLootCell(crate,3,wood,3);
            var localized=new Event {type=EventType.KeyDown,keyCode=KeyCode.None,character='р',mousePosition=HouseCrateRect(3).center};
            Check(RouteHouseQuickKey(localized) && localized.type==EventType.Used && crate.counts[3]==0 && state.pack[wood]==7,
                tag+"Russian character routing activates the same H transfer without changing the OS layout");
            RouteHouseQuickKey(new Event {type=EventType.KeyUp,keyCode=KeyCode.H});

            int stoneBag=Array.IndexOf(state.packLayout,stone+1);
            if(stoneBag<0){Check(false,tag+"cannot continue transfer checks without a player slot");Open(null);yield break;}
            SetLootCell(crate,2,stone,5);
            expected=LootTotals(crate);
            Check(QuickPackAt(HouseCrateRect(2).center)==5 && state.pack[stone]==12 && crate.counts[2]==0 &&
                LootEqual(expected,LootTotals(crate)) && LootUniquePlayerPlacements(),
                tag+"H over a matching stack merges without duplicate player slots");
            SetLootCell(crate,1,stone,6);
            expected=LootTotals(crate);
            Check(QuickPackAt(PackRect(false,stoneBag).center)==12 && crate.counts[1]==18 && state.pack[stone]==0 &&
                LootEqual(expected,LootTotals(crate)) && LootUniquePlayerPlacements(),
                tag+"H over a backpack slot deposits into the existing crate stack before using another slot");

            LootResetForTransfer(crate);
            for(int i=0;i<HouseCrateSlots;i++)SetLootCell(crate,i,i+1,CrateStackLimit(i+1));
            SetLootCell(crate,0,stone,CrateStackLimit(stone)-2);
            state.pack[stone]=7;state.packBelt[0]=stone+1;SelectBelt(0);SyncPackSlots();
            expected=LootTotals(crate);
            int partial=QuickPackAt(PackRect(true,0).center);
            int blocked=QuickPackAt(PackRect(true,0).center);
            Check(partial==2 && blocked==0 && state.pack[stone]==5 && crate.counts[0]==CrateStackLimit(stone) &&
                state.packBelt[0]==stone+1 && LootEqual(expected,LootTotals(crate)) && LootUniquePlayerPlacements(),
                tag+"a full crate transfers only compatible headroom and refuses excess without loss or duplication");
            state.pack[wood]=3;SyncPackSlots();
            int woodBag=Array.IndexOf(state.packLayout,wood+1);
            expected=LootTotals(crate);
            Check(woodBag>=0 && QuickPackAt(PackRect(false,woodBag).center)==0 &&
                LootEqual(expected,LootTotals(crate)),tag+"incompatible full crate keeps everything in the source slot");

            LootResetForTransfer(crate);
            SetLootCell(crate,0,stone,4);
            state.pack[stone]=int.MaxValue-1;SyncPackSlots();
            expected=LootTotals(crate);
            int safe=QuickPackAt(HouseCrateRect(0).center);
            Check(safe>=0 && safe<=1 && state.pack[stone]>=int.MaxValue-1 &&
                crate.counts[0]>=3 && LootEqual(expected,LootTotals(crate)) && LootUniquePlayerPlacements(),
                tag+"a huge existing stack preserves exact totals without integer overflow");

            Open(null);
            Check(activeHouseCrate==null,tag+"closing inventory detaches the active chest rather than allowing remote transfers");
            Open(Panel.Inventory);
            LootResetForTransfer(null);
            state.pack[Supplies.Hatchet]=1;state.packLayout[0]=Supplies.Hatchet+1;SyncPackSlots();SelectBelt(0);
            Check(QuickPackAt(PackRect(false,0).center)>0 && state.packBelt[0]==Supplies.Hatchet+1 && HeldSupply==Supplies.Hatchet &&
                state.pack[Supplies.Hatchet]==1 && LootUniquePlayerPlacements(),tag+"H in ordinary inventory moves equipment to the belt and into the player's hand");
            Check(QuickPackAt(PackRect(true,0).center)>0 && state.packBelt[0]==0 && HeldSupply==-1 &&
                state.pack[Supplies.Hatchet]==1 && LootUniquePlayerPlacements(),tag+"H returns active belt equipment to the backpack without copying it");
            for(int i=0;i<BeltCount;i++){state.pack[i]=1;state.packBelt[i]=i+1;}
            SyncPackSlots();
            int axeBag=Array.IndexOf(state.packLayout,Supplies.Hatchet+1);
            Check(axeBag>=0 && QuickPackAt(PackRect(false,axeBag).center)==0 &&
                state.pack[Supplies.Hatchet]==1 && LootUniquePlayerPlacements(),tag+"ordinary H preserves the source item when the belt is full");

            state.pack=initialPack;state.packLayout=initialBag;state.packBelt=initialBelt;SelectBelt(initialSelection);SyncPackSlots();
            Array.Copy(initialSlots,crate.slots,initialSlots.Length);
            Array.Copy(initialCounts,crate.counts,initialCounts.Length);
            Open(null);
            if(!LootActivate(chest,feet)){Check(false,tag+"reopening after transfer tests");yield break;}
            int earnedSlot=Array.FindIndex(crate.counts,qty=>qty>0);
            if(earnedSlot<0){Check(false,tag+"expect real loot before checkpoint");Open(null);yield break;}
            int earned=crate.slots[earnedSlot]-1;
            int stockBefore=state.pack[earned];
            int qtyMoved=QuickPackAt(HouseCrateRect(earnedSlot).center);
            int[] finalSlots=(int[])crate.slots.Clone(),finalCounts=(int[])crate.counts.Clone();
            Check(qtyMoved>0 && state.pack[earned]==stockBefore+qtyMoved,tag+"a normal generated stack is taken before reload");
            Open(null);
            world.LoadAround(world.Base,true);Physics.SyncTransforms();
            bool unloaded=LootFindCrate(crateKey)==null;
            world.LoadAround(block,true);Physics.SyncTransforms();
            var streamed=LootFindCrate(crateKey);
            bool streamOpen=LootActivate(streamed,feet);
            Check(unloaded && streamOpen && LootEqual(finalSlots,activeHouseCrate.slots) && LootEqual(finalCounts,activeHouseCrate.counts),
                tag+"leaving and streaming the house again does not refill or duplicate a looted crate");
            Open(null);
            int seed=state.seed;
            bool saved=SaveDisk.Write(state);
            Begin(seed,-1,respawn:true);
            world.LoadAround(block,true);Physics.SyncTransforms();
            var restored=LootFindCrate(crateKey);
            bool reopen=LootActivate(restored,feet);
            Check(saved && state.terrainVersion>=3 && reopen && Vector3.Distance(restored.transform.position,cratePosition)<.05f &&
                state.pack[earned]==stockBefore+qtyMoved && LootEqual(finalSlots,activeHouseCrate.slots) && LootEqual(finalCounts,activeHouseCrate.counts) &&
                LootUniquePlayerPlacements(),tag+"Continue preserves crate location, depleted contents and exact backpack quantities");
            Open(null);

            const int historicalSeed=83624109;
            var historical=new ExpeditionSave {seed=historicalSeed,role=AntiMemory,mapVersion=1,terrainVersion=2,
                shopVersion=1,skills=new bool[Skills.Length],houseCrates=null};
            historical.pack[Supplies.Hatchet]=1;
            bool compatibilitySave=SaveDisk.Write(historical);
            Begin(historicalSeed,-1,respawn:true);
            Open(Panel.Inventory);
            int historicalHatchet=Array.IndexOf(state.packLayout,Supplies.Hatchet+1);
            Check(compatibilitySave && world.TerrainVersion==2 && world.UrbanPlan==null && activeHouseCrate==null &&
                state.pack[Supplies.Hatchet]==1 && historicalHatchet>=0 &&
                QuickPackAt(PackRect(false,historicalHatchet).center)>0 && LootUniquePlayerPlacements(),
                tag+"legacy checkpoints without crate records still load the old world and use new ordinary H transfer");
            Open(null);
            Begin(seed,-1,respawn:true);
        }
    }
}
