using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    [Serializable]
    internal sealed class HouseCrateRecord
    {
        public string key;
        public int[] slots, counts;
        public NoiseCondition[] noiseContents;
    }

    internal sealed partial class SectorGame
    {
        internal const int HouseCrateSlots=12;
        HouseCrateRecord activeHouseCrate;

        internal Interaction PlaceHouseCrate(Transform parent,Vector3 localPos,string key,int lootSeed,float yaw=0)
        {
            var crate=IndustrialArt.Group(parent,"Деревянный ящик",localPos);
            crate.localRotation=Quaternion.Euler(0,yaw,0);
            var cedar=art.Paint("#655342");
            var edge=art.Paint("#3C3930");
            var body=art.Box(crate,"Корпус",new Vector3(0,.27f,0),new Vector3(1.02f,.54f,.66f),cedar,true);
            for(int i=0;i<4;i++){
                float x=(i-1.5f)*.24f;
                art.Box(crate,"Доска крышки",new Vector3(x,.575f,0),new Vector3(.233f,.083f,.71f),art.Timber);
            }
            for(int i=-1;i<=1;i+=2){
                art.Box(crate,"Бандаж",new Vector3(i*.377f,.631f,0),new Vector3(.115f,.028f,.74f),edge);
                art.Box(crate,"Усиление угла",new Vector3(i*.387f,.294f,-.345f),new Vector3(.123f,.54f,.05f),edge);
                art.Box(crate,"Крепёж",new Vector3(i*.386f,.48f,-.374f),new Vector3(.043f,.044f,.017f),art.Metal);
            }
            art.Box(crate,"Защёлка",new Vector3(0,.458f,-.352f),new Vector3(.114f,.15f,.063f),art.Metal);
            RegisterNoiseScenery(crate,key,lootSeed);
            return Attach(crate,new Vector3(0,.55f,0),"Открыть ящик",ActionKind.HouseCrate,"house-crate/"+key,"","",lootSeed,body.GetComponent<Collider>());
        }

        static readonly int[] HouseLoot={5,2,6,Supplies.Stone,Supplies.Stick,Supplies.Wood,1,6,5};
        HouseCrateRecord HouseCrateContents(string key,int lootSeed,string supply=null)
        {
            if(state.houseCrates==null)state.houseCrates=new List<HouseCrateRecord>();
            foreach(var crate in state.houseCrates)
                if(crate!=null && crate.key==key){
                    if(crate.slots==null || crate.slots.Length!=HouseCrateSlots)Array.Resize(ref crate.slots,HouseCrateSlots);
                    if(crate.counts==null || crate.counts.Length!=HouseCrateSlots)Array.Resize(ref crate.counts,HouseCrateSlots);
                    for(int i=0;i<HouseCrateSlots;i++)if(crate.slots[i]<=0 || crate.slots[i]>Supplies.Id.Length || crate.counts[i]<=0)
                        crate.slots[i]=crate.counts[i]=0;
                    return crate;
                }

            var fresh=new HouseCrateRecord{key=key,slots=new int[HouseCrateSlots],counts=new int[HouseCrateSlots]};
            var random=new System.Random(lootSeed);
            if(supply!=null)
            {
                int id=Supplies.Slot(supply);
                if(id>=0 && !collected.Contains(key))
                {
                    fresh.slots[0]=id+1;
                    fresh.counts[0]=supply=="scrap"?3:1;
                    if(random.Next(3)==0)
                    {
                        fresh.slots[1]=Supplies.Slot(supply=="bandage"?"scrap":"bandage")+1;
                        fresh.counts[1]=1;
                    }
                }
                if(!collected.Contains(key))AddNoiseCrateLoot(fresh,key,lootSeed);
                state.houseCrates.Add(fresh);
                return fresh;
            }
            // Roll once on first opening. An empty visited box stays empty, including after reload.
            int rolls=random.Next(2,5);
            for(int i=0;i<rolls;i++){
                int cell=random.Next(HouseCrateSlots);
                while(fresh.slots[cell]!=0)cell=(cell+1)%HouseCrateSlots;
                int item=HouseLoot[random.Next(HouseLoot.Length)];
                fresh.slots[cell]=item+1;
                fresh.counts[cell]=random.Next(1,item==1?3:(item>=Supplies.Stone || item==6?8:4));
            }
            if(world!=null && world.WorldLayoutVersion>=1){
                int Free()
                {
                    int i=random.Next(HouseCrateSlots);
                    while(fresh.slots[i]!=0)i=(i+1)%HouseCrateSlots;
                    return i;
                }
                var weapon=RangedCatalog.PickForLoot(random);
                if(weapon.Item>=RangedCatalog.FirstWeapon)
                {
                    int at=Free();fresh.slots[at]=weapon.Ammo+1;fresh.counts[at]=RangedCatalog.RoundsPerPickup(weapon.Ammo);
                    if(random.Next(100)<38){
                        at=Free();fresh.slots[at]=weapon.Item+1;fresh.counts[at]=1;
                    }
                }
            }
            AddNoiseCrateLoot(fresh,key,lootSeed);
            state.houseCrates.Add(fresh);return fresh;
        }

        string crateCaption;

        void OpenSupplyCrate(Interaction action)
        {
            activeHouseCrate=HouseCrateContents(action.Key,WorldLayout.TextSeed(state.seed+"/"+action.Key),action.Item);
            crateCaption=action.Key.EndsWith("/tools",StringComparison.Ordinal)?"ИНСТРУМЕНТЫ":location==Location.Laboratory?"РЕЗЕРВ  /  B1":location==Location.Wing?"РЕЗЕРВ  /  B2":"ПОЛЕВОЙ ЯЩИК";
            RustCrateOpened(action);
            Open(Panel.Inventory);
        }

        void OpenHouseCrate(Interaction action)
        {
            if(state==null || action==null || string.IsNullOrEmpty(action.Key))return;
            crateCaption="ДЕРЕВЯННЫЙ ЯЩИК";
            activeHouseCrate=HouseCrateContents(action.Key,action.Variant);
            RustCrateOpened(action);
            Open(Panel.Inventory);
        }

        internal static int CrateStackLimit(int item)
        {
            if(Supplies.Unique(item))return 1;
            if(RangedCatalog.IsAmmo(item))return RangedCatalog.AmmoCapacity(item);
            return item==6 || item==Supplies.Stone || item==Supplies.Stick || item==Supplies.Wood?100:20;
        }

        int DepositHouseStack(bool belt,int playerSlot,int only=-1)
        {
            var crate=activeHouseCrate;
            if(crate==null || only < -1 || only>=HouseCrateSlots)return 0;
            SyncPackSlots();
            var layout=belt?state.packBelt:state.packLayout;
            if(playerSlot<0 || playerSlot>=layout.Length || layout[playerSlot]==0)return 0;
            int encoded=layout[playerSlot], id=encoded-1, left=state.pack[id], before=left;
            if(!CanUnloadForStorage(id))return 0;
            void Put(int cell){
                if(crate.slots[cell]!=0 && crate.slots[cell]!=encoded)return;
                int count=crate.slots[cell]==0?0:crate.counts[cell];
                int add=Math.Min(left,Math.Max(0,CrateStackLimit(id)-count));
                if(add==0)return;
                if(NoiseProps.Kind(id)!=0){EnsureNoiseCells(crate);crate.noiseContents[cell]=TakeCondition(id);}
                crate.slots[cell]=encoded;crate.counts[cell]=count+add;left-=add;
            }
            if(only>=0)Put(only);
            else{
                for(int i=0;i<HouseCrateSlots && left>0;i++)if(crate.slots[i]==encoded)Put(i);
                for(int i=0;i<HouseCrateSlots && left>0;i++)if(crate.slots[i]==0)Put(i);
            }
            if(left==before)return 0;
            if(left==0)CommitUnloadForStorage(id);
            state.pack[id]=left;
            if(left==0)layout[playerSlot]=0;
            if(belt)RefreshHeldItem();
            return before-left;
        }

        int TakeHouseStack(int crateSlot,bool targetBelt=false,int target=-1)
        {
            var crate=activeHouseCrate;
            if(crate==null || crateSlot<0 || crateSlot>=HouseCrateSlots || crate.slots[crateSlot]==0)return 0;
            SyncPackSlots();
            int encoded=crate.slots[crateSlot],id=encoded-1;
            var preferred=targetBelt?state.packBelt:state.packLayout;
            if(target < -1 || target>=preferred.Length)return 0;
            bool explicitTarget=target>=0;
            if(explicitTarget && preferred[target]!=0 && preferred[target]!=encoded)return 0;
            bool alreadyStocked=Array.IndexOf(state.packLayout,encoded)>=0 || Array.IndexOf(state.packBelt,encoded)>=0;
            if(!explicitTarget)target=Array.IndexOf(preferred,0);
            if(!alreadyStocked && target<0)return 0;
            int moved=Math.Min(crate.counts[crateSlot],PackAcceptable(id));
            if(moved<=0)return 0;

            if(!alreadyStocked)preferred[target]=encoded;
            state.pack[id]+=moved;
            if(NoiseProps.Kind(id)!=0){EnsureNoiseCells(crate);PutCondition(id,crate.noiseContents[crateSlot]??new NoiseCondition());crate.noiseContents[crateSlot]=null;}
            crate.counts[crateSlot]-=moved;
            if(crate.counts[crateSlot]==0)crate.slots[crateSlot]=0;
            if(!string.IsNullOrEmpty(crate.key) && !crate.key.StartsWith("house-crate/",StringComparison.Ordinal))
                collected.Add(crate.key);
            if(targetBelt)RefreshHeldItem();
            return moved;
        }

        int MoveInHouseCrate(int from,int to)
        {
            var crate=activeHouseCrate;
            if(crate==null || from<0 || from>=HouseCrateSlots || to<0 || to>=HouseCrateSlots || from==to || crate.slots[from]==0)return 0;
            int encoded=crate.slots[from], count=crate.counts[from];
            if(crate.slots[to]==encoded){
                int moved=Math.Min(count,Math.Max(0,CrateStackLimit(encoded-1)-crate.counts[to]));
                if(moved==0)return 0;
                crate.counts[to]+=moved;crate.counts[from]-=moved;
                if(crate.counts[from]==0)crate.slots[from]=0;
                return moved;
            }
            if(crate.noiseContents!=null){EnsureNoiseCells(crate);var old=crate.noiseContents[from];crate.noiseContents[from]=crate.noiseContents[to];crate.noiseContents[to]=old;}
            crate.slots[from]=crate.slots[to];crate.counts[from]=crate.counts[to];
            crate.slots[to]=encoded;crate.counts[to]=count;
            return count;
        }

        static Rect HouseCrateRect(int i)=>new Rect(RecipesX+(i%6)*Pitch,264+(i/6)*Pitch,Pitch-2,Pitch-2);
        int HitHouseCrate(Vector2 point)
        {
            if(activeHouseCrate==null)return -1;
            for(int i=0;i<HouseCrateSlots;i++)if(HouseCrateRect(i).Contains(point))return i;
            return -1;
        }

        int PackHoverKey(Vector2 point)
        {
            int crate=HitHouseCrate(point);
            if(crate>=0)return BagCapacity+BeltCount+crate;
            int belt=HitPack(point,true);
            if(belt>=0)return BagCapacity+belt;
            return HitPack(point,false);
        }

        int QuickPackAt(Vector2 position)
        {
            if(panel!=Panel.Inventory || state==null)return 0;
            int box=HitHouseCrate(position);
            if(box>=0)return TakeHouseStack(box);
            int i=HitPack(position,true);bool belt=i>=0;
            if(!belt)i=HitPack(position,false);
            if(i<0)return 0;
            if(activeHouseCrate!=null)return DepositHouseStack(belt,i);
            SyncPackSlots();
            var from=belt?state.packBelt:state.packLayout;
            var to=belt?state.packLayout:state.packBelt;
            if(from[i]==0)return 0;
            int dst=Array.IndexOf(to,0);
            if(dst<0)return 0;
            int n=state.pack[from[i]-1];
            MoveInPack(belt,i,!belt,dst);
            return n;
        }

        void DrawHouseCrate()
        {
            var crate=activeHouseCrate;
            if(crate==null)return;
            Fill(new Rect(RecipesX-10,220,368,181),new Color(.033f,.083f,.074f,.94f));
            var caption=new Rect(RecipesX,227,346,28);
            PackText(caption,crateCaption??"ЯЩИК",packName);
            Fill(new Rect(RecipesX,254,346,2),new Color(.60f,.62f,.49f,.65f));
            int hover=HitHouseCrate(Event.current.mousePosition);
            for(int i=0;i<HouseCrateSlots;i++){
                Rect r=HouseCrateRect(i);
                Fill(r,i==hover?new Color(.67f,.83f,.63f,.56f):new Color(.31f,.58f,.47f,.33f));
                if(crate.slots[i]==0 || (isDragging && dragCrate && dragCell==i))continue;
                int id=crate.slots[i]-1;
                DrawIcon(packIcons[id],r.center+new Vector2(0,-2),49,Color.white);
                PackText(new Rect(r.x+1,r.yMax-19,r.width-5,16),"×"+crate.counts[i],packAmount);
            }
            string hint=hover>=0 && crate.slots[hover]>0?Supplies.Name[crate.slots[hover]-1]+$"   ·   [{GameKeys.Label(KeyCode.H)}] забрать":$"[{GameKeys.Label(KeyCode.H)}] забрать   •   Перетащить в рюкзак";
            PackText(new Rect(RecipesX,380,346,21),hint,packTiny);
        }
    }
}
