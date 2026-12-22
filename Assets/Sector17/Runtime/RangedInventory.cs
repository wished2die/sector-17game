using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        internal int LoadedRanged(int weapon)
        {
            if(state==null || !RangedCatalog.TryGet(weapon,out var info))return 0;
            RangedCatalog.EnsureStorage(state);
            return state.pack[weapon]>0?Mathf.Clamp(state.rangedLoaded[weapon],0,info.Capacity):0;
        }
        internal void SetLoadedRanged(int weapon,int count)
        {
            if(state==null || !RangedCatalog.TryGet(weapon,out var info))return;
            RangedCatalog.EnsureStorage(state);
            state.rangedLoaded[weapon]=state.pack[weapon]>0?Mathf.Clamp(count,0,info.Capacity):0;
        }
        internal int ConsumeRangedReserve(int ammo,int wanted)
        {
            if(state==null || !RangedCatalog.IsAmmo(ammo) || wanted<=0)return 0;
            RangedCatalog.EnsureStorage(state);
            int taken=Math.Min(state.pack[ammo],wanted);
            state.pack[ammo]-=taken;
            return taken;
        }
        int PackAcceptable(int id,int released=0)
        {
            if(state?.pack==null || id<0 || id>=state.pack.Length || id>=Supplies.Id.Length)return 0;
            int have=Math.Max(state.pack[id],0);
            if(have==0){
                int types=0;
                for(int i=0;i<state.pack.Length && i<Supplies.Id.Length;i++)
                    if(state.pack[i]>0 && !(BackpackEquipped && i==Supplies.Backpack))types++;
                if(types-released>=BagCapacity+BeltCount)return 0;
            }
            return Math.Max(0,RangedCatalog.CarriedLimit(id)-have);
        }
        bool CanReceiveAll(string code,int n)=>n>0 && PackAcceptable(Supplies.Slot(code))>=n;

        bool CanUnloadForStorage(int id)
        {
            int rounds=LoadedRanged(id);
            if(rounds==0)return true;
            if(!RangedCatalog.TryGet(id,out var weapon))return false;
            if(PackAcceptable(weapon.Ammo,released:1)>=rounds)return true;
            Notice("Сначала освободите место для боезапаса.");return false;
        }

        void CommitUnloadForStorage(int id)
        {
            if(!RangedCatalog.TryGet(id,out var weapon))return;
            int rounds=LoadedRanged(id);
            SetLoadedRanged(id,0);
            state.pack[weapon.Ammo]+=rounds;
        }

        Vector2 rangedRecipesScroll;
        readonly struct ArmsRecipe
        {
            internal readonly int Result,Scrap,Wood,Yield;
            internal readonly bool Field;
            internal ArmsRecipe(int result,int scrap,int wood,int yield,bool field)
            {Result=result;Scrap=scrap;Wood=wood;Yield=yield;Field=field;}
        }
        static readonly ArmsRecipe[] ArmsRecipes=BuildArmsRecipes();

        static ArmsRecipe[] BuildArmsRecipes()
        {
            var rows=new System.Collections.Generic.List<ArmsRecipe>();
            foreach(var weapon in RangedCatalog.All){
                bool field=weapon.Code=="bow_hunt" || weapon.Code=="pistol_scrap" || weapon.Code=="blowpipe_reed";
                if(weapon.DropTier>1 && !field)continue;
                int scrap=weapon.Family==RangedFamily.Bow || weapon.Family==RangedFamily.Blowpipe?3:12+weapon.DropTier*12+weapon.Style*2;
                int wood=field?8:6+weapon.DropTier*3;
                rows.Add(new ArmsRecipe(weapon.Item,scrap,wood,1,field));
            }
            for(int id=RangedCatalog.FirstAmmo;id<RangedCatalog.FirstWeapon;id++){
                bool field=RangedCatalog.AmmoKind(id)==RangedAmmo.Arrow || RangedCatalog.AmmoKind(id)==RangedAmmo.Dart;
                bool rare=RangedCatalog.AmmoKind(id)==RangedAmmo.Charge || RangedCatalog.AmmoKind(id)==RangedAmmo.Fuel;
                rows.Add(new ArmsRecipe(id,field?1:rare?7:4,field?3:1,RangedCatalog.RoundsPerPickup(id),field));
            }
            return rows.ToArray();
        }

        bool CanCraftRanged(ArmsRecipe recipe)
        {
            if(panel!=Panel.RangedWorkbench && (panel!=Panel.Inventory || !recipe.Field))return false;
            if(!creativeMode && (state.pack[6]<recipe.Scrap || state.pack[Supplies.Wood]<recipe.Wood))return false;
            int released=creativeMode?0:(recipe.Scrap>0 && recipe.Scrap==state.pack[6]?1:0)+
                (recipe.Wood>0 && recipe.Wood==state.pack[Supplies.Wood]?1:0);
            return PackAcceptable(recipe.Result,released)>=recipe.Yield;
        }

        bool CraftRanged(ArmsRecipe recipe)
        {
            if(!CanCraftRanged(recipe))return false;
            if(!creativeMode){state.pack[6]-=recipe.Scrap;state.pack[Supplies.Wood]-=recipe.Wood;}
            if(Receive(Supplies.Id[recipe.Result],recipe.Yield)!=recipe.Yield)return false;
            SyncPackSlots();
            Sound("page",.45f);
            return true;
        }

        void DrawRangedWorkbench()
        {
            Frame("Оружейные чертежи","ВЕРСТАК   /   ПОЛЕВАЯ СБОРКА");
            Label(120,151,1020,28,"Детали "+state.pack[6]+"    Древесина "+state.pack[Supplies.Wood]+
                "    ·    Тяжёлые модели ищите в ящиках.",small,Muted);
            rangedRecipesScroll=GUI.BeginScrollView(new Rect(119,190,1030,358),rangedRecipesScroll,new Rect(0,0,1004,ArmsRecipes.Length*50));
            for(int i=0;i<ArmsRecipes.Length;i++)
            {
                float y=i*50;var recipe=ArmsRecipes[i];
                Fill(new Rect(0,y,996,47),i%2==0?new Color(.15f,.21f,.17f,.83f):new Color(.10f,.15f,.12f,.83f));
                DrawIcon(packIcons[recipe.Result],new Vector2(26,y+23),40,Color.white);
                Label(53,y+6,508,33,Supplies.Name[recipe.Result]+(recipe.Yield>1?" ×"+recipe.Yield:""),text,Ink);
                Label(547,y+8,302,31,creativeMode?"БЕЗ ЗАТРАТ":"Детали "+recipe.Scrap+"  /  Древесина "+recipe.Wood,small,Muted);
                bool was=GUI.enabled;GUI.enabled=CanCraftRanged(recipe);
                if(Button(850,y+5,136,36,"Собрать"))CraftRanged(recipe);
                GUI.enabled=was;
            }
            GUI.EndScrollView();
            if(Button(119,566,229,45,"К верстаку"))Open(Panel.Workbench);
            Label(383,578,747,27,"Перенесите предмет на пояс и выберите его. Боезапас расходуется из рюкзака.",small,Muted);
        }

        void DrawRangedFieldRecipes()
        {
            if(activeHouseCrate!=null)return;
            PackText(new Rect(RecipesX,315,346,26),"ПОЛЕВАЯ СБОРКА",packName);
            int i=0;
            foreach(var r in ArmsRecipes){
                if(!r.Field)continue;
                var cell=new Rect(RecipesX+i++*58,346,56,52);
                bool ready=CanCraftRanged(r);
                Fill(cell,cell.Contains(Event.current.mousePosition)?new Color(.58f,.59f,.52f,.40f):new Color(.56f,.58f,.49f,.24f));
                DrawIcon(packIcons[r.Result],cell.center,46,ready?Color.white:new Color(.65f,.68f,.61f,.78f));
                if(ready && GUI.Button(cell,GUIContent.none,GUIStyle.none))CraftRanged(r);
            }
            int hover=0;
            foreach(var r in ArmsRecipes){
                if(!r.Field)continue;
                var cell=new Rect(RecipesX+hover++*58,346,56,52);
                if(!cell.Contains(Event.current.mousePosition))continue;
                var tip=new Rect(RecipesX,275,346,39);
                Fill(tip,new Color(.10f,.11f,.09f,.91f));
                PackText(new Rect(tip.x+7,tip.y,332,20),Supplies.Name[r.Result],packTiny);
                PackText(new Rect(tip.x+7,tip.y+18,332,19),creativeMode?"Креатив · материалы не нужны":"Детали "+r.Scrap+"  ·  Древесина "+r.Wood,packTiny);
            }
        }
    }
}
