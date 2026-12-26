using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        Texture2D[] packIcons;
        Texture2D packOperative;
        GUIStyle packName, packTiny, packAmount, packInfo;
        int detailId=-1, dragCell=-1, dragItem=-1;
        bool dragBelt, dragCrate, isDragging;
        int lastQuickCell=-1;
        Vector2 dragOrigin;
        const int PackColumns=6, Rows=4, BeltCount=PackColumns;
        const int BaseBagSlots=Rows*PackColumns, BackpackSlots=4;
        bool backpackOpen;
        bool BackpackEquipped=>state!=null && state.backpackEquipped && state.pack!=null &&
            state.pack.Length>Supplies.Backpack && state.pack[Supplies.Backpack]>0;
        int BagCapacity=>BaseBagSlots+(BackpackEquipped?BackpackSlots:0);
        static readonly Rect GearSlot=new Rect(100,553,56,56);
        // The belt is the bottom row of the inventory, aligned with the gameplay HUD.
        const float BagX=466, BagY=404, Pitch=58, BeltPitch=Pitch, BeltX=BagX, BeltY=BagY+Rows*Pitch, RecipesX=823, RecipesY=449;

        readonly struct FieldRecipe
        {
            internal readonly int Result, Cost, Yield, Ingredient, Extra, ExtraCost;
            internal FieldRecipe(int result,int cost,int quantity,int ingredient=6,int extra=-1,int extraCost=0)
            { Result=result; Cost=cost; Yield=quantity; Ingredient=ingredient; Extra=extra; ExtraCost=extraCost; }
        }
        static readonly FieldRecipe[] QuickRecipes={new FieldRecipe(2,1,2),new FieldRecipe(1,2,1),
            new FieldRecipe(Supplies.Hatchet,2,1,Supplies.Stone,Supplies.Stick,2),
            new FieldRecipe(Supplies.Workbench,20,1,Supplies.Wood,6,4),
            new FieldRecipe(Supplies.BoneKnife,1,1,Supplies.Bone,Supplies.Stick,1),
            new FieldRecipe(Supplies.Stove,8,1,6,Supplies.Stone,4),
            new FieldRecipe(Supplies.Backpack,3,1,Supplies.Leather,Supplies.Stick,2),
            new FieldRecipe(Supplies.StoneKnife,1,1,Supplies.Stone,Supplies.Stick,1),
            new FieldRecipe(Supplies.Campfire,1,1,Supplies.Wood,Supplies.Stone,2)};
        // These five recipes already exist at the workbench. Here they are reference cards, not free crafting.
        static readonly int[] RecipeItems={2,1,Supplies.Hatchet,Supplies.Workbench,Supplies.BoneKnife,Supplies.Stove,Supplies.Backpack,Supplies.StoneKnife,Supplies.Campfire,0,3,4,9,11,Supplies.CookedMushroom};
        static readonly string[] RecipeNotes={"1 деталь → 2 бинта","2 детали → 1 батарея", "2 камня + 2 палки → топор", "20 древесины + 4 детали",
            "1 кость + 1 палка → нож","8 деталей + 4 камня","3 кожи + 2 палки","1 камень + 1 палка","1 древесина + 2 камня",
            "Верстак · 2 бинта и деталь","Верстак · бинт и образец","Верстак · образец и деталь",
            "Верстак · образец и душа","Верстак · 3 детали и образец","Горящий костёр · сырой гриб в руке + взаимодействие, 9 с"};

        void EnsurePackArt()
        {
            int key=LookKey(state.dFace,state.dSkin,state.dHair);
            // The Null test intentionally has no photographed pixels, but normal icon arrays,
            // inventory layout and pack state still initialize via the original code below.
            if(photoLook==key && packIcons!=null && (packOperative!=null || InventoryStudio.HeadlessContinuousLanVisuals)) return;
            // Publish only a complete generation. If a render request fails, do not
            // permanently cache an array of empty slots or discard the last good portrait.
            var pending=packIcons==null ? new Texture2D[Supplies.Id.Length] : null;
            Texture2D portrait;
            try {portrait=InventoryStudio.Photograph(art,state.dFace,state.dSkin,state.dHair,pending);}
            catch {
                if(pending!=null)foreach(var image in pending)if(image)Destroy(image);
                throw;
            }
            if(packOperative)Destroy(packOperative);
            packOperative=portrait;
            if(pending!=null)packIcons=pending;
            photoLook=key;
        }

        void PrepPack()
        {
            EnsurePackArt();
            SyncPackSlots();
            detailId=lastQuickCell=-1;dropKeyHeld=false;backpackOpen=false;CancelPackDrag();
        }

        // Quantities live in state.pack. The two grids share one placement per stocked item.
        readonly bool[] placedSupply=new bool[Supplies.Id.Length];

        void SyncPackSlots()
        {
            RangedCatalog.EnsureStorage(state);
            int capacity=BagCapacity;
            var oldLayout=state.packLayout;
            var oldBelt=state.packBelt;
            if(oldLayout==null || oldLayout.Length!=capacity) state.packLayout=RustInventoryLayout.ResizeBag(oldLayout,BackpackEquipped);
            if(oldBelt==null || oldBelt.Length!=BeltCount) System.Array.Resize(ref state.packBelt,BeltCount);
            int items=Mathf.Min(state.pack.Length,Supplies.Id.Length);
            if(oldBelt==null && oldLayout==null)
            {
                // Initial equipment only. A future pickup must not inherit an empty template binding.
                for(int i=0;i<3 && i<items;i++) if(state.pack[i]>0) state.packBelt[i]=i+1;
            }
            state.activeBeltSlot=Mathf.Clamp(state.activeBeltSlot,0,BeltCount-1);
            System.Array.Clear(placedSupply,0,placedSupply.Length);
            // Old saves showed shortcuts AND their bag stacks. Keep the equipped occurrence.
            bool Keep(int encoded)
            {
                if(encoded<=0 || encoded>items) return false;
                int id=encoded-1;
                if(state.pack[id]<=0 || placedSupply[id] || (BackpackEquipped && id==Supplies.Backpack)) return false;
                placedSupply[id]=true; return true;
            }
            for(int i=0;i<BeltCount;i++) if(!Keep(state.packBelt[i])) state.packBelt[i]=0;
            for(int i=0;i<capacity;i++) if(!Keep(state.packLayout[i])) state.packLayout[i]=0;
            int dst=0,beltDst=0;
            void PlaceMissing(int encoded)
            {
                if(!Keep(encoded)) return;
                while(dst<capacity && state.packLayout[dst]!=0) dst++;
                if(dst<capacity) state.packLayout[dst++]=encoded;
                else {
                    while(beltDst<BeltCount && state.packBelt[beltDst]!=0)beltDst++;
                    if(beltDst<BeltCount)state.packBelt[beltDst++]=encoded;
                }
            }
            if(oldLayout!=null) for(int i=capacity;i<oldLayout.Length;i++) PlaceMissing(oldLayout[i]);
            if(oldBelt!=null) for(int i=BeltCount;i<oldBelt.Length;i++) PlaceMissing(oldBelt[i]);
            for(int id=0;id<items;id++) PlaceMissing(id+1);
        }

        void MoveInPack(bool fromBelt,int src,bool toBelt,int dst)
        {
            SyncPackSlots();
            var a=fromBelt ? state.packBelt : state.packLayout;
            var b=toBelt ? state.packBelt : state.packLayout;
            if(src<0 || src>=a.Length || dst<0 || dst>=b.Length || a[src]==0) return;
            if(fromBelt==toBelt && src==dst) return;
            int previous=b[dst]; b[dst]=a[src]; a[src]=previous;
            if(fromBelt || toBelt) RefreshHeldItem();
        }

        void SelectBelt(int index)
        {
            if(state==null || index<0 || index>=BeltCount) return;
            if(state.activeBeltSlot!=index) { ResetStrike(); ClearTreeMark(); }
            state.activeBeltSlot=index; RefreshHeldItem();
        }

        void ToggleInventory()
        {
            if(panel==Panel.Inventory) Open(null);
            else Open(Panel.Inventory);
        }
        bool CanQuickCraft(FieldRecipe r)
        {
            if(!creativeMode && (state.pack[r.Ingredient]<r.Cost || (r.Extra>=0 && state.pack[r.Extra]<r.ExtraCost)))return false;
            int released=creativeMode?0:(state.pack[r.Ingredient]==r.Cost?1:0)+(r.Extra>=0 && state.pack[r.Extra]==r.ExtraCost?1:0);
            return PackAcceptable(r.Result,released)>=r.Yield;
        }
        bool QuickCraft(FieldRecipe r)
        {
            if(panel!=Panel.Inventory || !CanQuickCraft(r)) return false;
            if (!creativeMode)
            {
                state.pack[r.Ingredient]-=r.Cost;
                if(r.Extra>=0) state.pack[r.Extra]-=r.ExtraCost;
            }
            Receive(Supplies.Id[r.Result],r.Yield); SyncPackSlots();
            if((r.Result==Supplies.Hatchet || Supplies.Placeable(r.Result) || Supplies.Knife(r.Result)) && System.Array.IndexOf(state.packBelt,r.Result+1)<0)
            {
                int free=System.Array.IndexOf(state.packBelt,0);
                int source=System.Array.IndexOf(state.packLayout,r.Result+1);
                if(free>=0 && source>=0)
                {
                    MoveInPack(false,source,true,free);
                    Notice(Supplies.Name[r.Result]+" · слот "+(free+1));
                }
                else Notice(Supplies.Name[r.Result]+" · перетащите на пояс");
            }
            Sound("page",.45f);return true;
        }
        static bool UsableInPack(int id)=> id>=0 && (id<=5 || id==9 || id==10 || id==Supplies.Berries || id==Supplies.CookedMeat || id==Supplies.Roast || Supplies.IsMushroom(id) || NoiseProps.Wearable(id));
        void DropPackArt()
        {
            if(packOperative!=null) Destroy(packOperative);
            if(packIcons!=null) foreach(var tex in packIcons) if(tex!=null) Destroy(tex);
            if(rustPack)Destroy(rustPack.gameObject);if(rustItemStudio)Destroy(rustItemStudio.gameObject);
            DisposePackPreview();
        }
        void PackFonts()
        {
            if(packName!=null)return;
            packName=new GUIStyle(header){fontSize=18,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft,padding=new RectOffset()};
            packTiny=new GUIStyle(text){fontSize=12,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft,padding=new RectOffset()};
            packAmount=new GUIStyle(packTiny){alignment=TextAnchor.LowerRight,fontSize=13};
            packInfo=new GUIStyle(text){fontSize=15,wordWrap=true,alignment=TextAnchor.MiddleLeft,padding=new RectOffset()};
            packName.normal.textColor=packTiny.normal.textColor=packAmount.normal.textColor=packInfo.normal.textColor=Color.white;
        }

        static readonly Color UiWhite=new Color(.94f,.94f,.88f);
        void PackText(Rect rect,string content,GUIStyle style,Color? tint=null)
        {
            if(string.IsNullOrEmpty(content))return;
            var h=rect;h.x+=1;h.y+=1;
            Label(h.x,h.y,h.width,h.height,content,style,new Color(.05f,.06f,.045f,.85f));
            Label(rect.x,rect.y,rect.width,rect.height,content,style,tint??UiWhite);
        }
        static Rect PackRect(bool belt,int i)=>belt
            ? new Rect(BeltX+i*BeltPitch,BeltY,BeltPitch-2,BeltPitch-2)
            : i<BaseBagSlots?new Rect(BagX+(i%PackColumns)*Pitch,BagY+(i/PackColumns)*Pitch,Pitch-2,Pitch-2)
            : new Rect(166+(i-BaseBagSlots)*Pitch,553,Pitch-2,Pitch-2);
        static Rect RecipeRect(int i)=>new Rect(RecipesX+(i%8)*43,RecipesY+(i/8)*56,41,54);
        int HitPack(Vector2 point,bool belt)
        {
            int max=belt?BeltCount:backpackOpen?BagCapacity:BaseBagSlots;
            for(int i=0;i<max;i++) if(PackRect(belt,i).Contains(point)) return i;
            return -1;
        }
        bool RouteHouseQuickKey(Event e)
        {
            if(panel!=Panel.Inventory || e==null || !GameKeys.Matches(KeyCode.H,e))return false;
            if(e.type==EventType.KeyUp){lastQuickCell=-1;return false;}
            if(e.type!=EventType.KeyDown)return false;
            SweepQuickPack(e.mousePosition);
            e.Use();
            return true;
        }

        void SweepQuickPack(Vector2 point)
        {
            int hover=PackHoverKey(point);
            if(hover!=lastQuickCell && dragCell<0 && hover>=0 && QuickPackAt(point)>0)
            {
                detailId=-1;
                Sound("page",.25f);
            }
            lastQuickCell=hover;
        }

        void CancelPackDrag()
        {
            dragCell=dragItem=-1;dragBelt=dragCrate=isDragging=false;
        }

        void OnApplicationFocus(bool focused)
        {
            if(!focused){CancelPackDrag();SuspendNoiseCapture();}
        }

        // Coordinates are already in the scaled IMGUI canvas, including ultrawide margins.
        // Slot gutters and other panels cancel an outside drop, even if a slot did not hit.
        bool PackWorldDropZone(Vector2 p)
        {
            if(uiScale<=0 || !new Rect(-uiPadX/uiScale,-uiPadY/uiScale,Screen.width/uiScale,Screen.height/uiScale).Contains(p))return false;
            if(new Rect(76,29,1114,58).Contains(p) || new Rect(76,97,354,535).Contains(p) || new Rect(RecipesX-2,219,368,488).Contains(p))return false;
            if(new Rect(BagX-10,BagY-43,PackColumns*Pitch+5,(Rows+1)*Pitch+52).Contains(p) ||
               new Rect(98,551,302,61).Contains(p) ||
               new Rect(RecipesX-4,418,349,143).Contains(p) ||
               new Rect(86,78,284,474).Contains(p) || new Rect(376,103,240,26).Contains(p) ||
               new Rect(86,647,378,56).Contains(p) || new Rect(1149,641,118,66).Contains(p))return false;
            if(activeHouseCrate!=null && new Rect(RecipesX-10,220,368,181).Contains(p))return false;
            if(activeHouseCrate==null && new Rect(RecipesX-3,315,351,85).Contains(p))return false;
            if(detailId>=0 && new Rect(BagX,BagY-181,344,137).Contains(p))return false;
            return true;
        }

        void PackInput(Event e)
        {
            if(panel!=Panel.Inventory || e==null)return;
            var mouse=e.mousePosition;
            if(GearSlot.Contains(mouse) && e.type==EventType.MouseDown)
            {
                if(e.button==0)
                {
                    if(!BackpackEquipped && state.pack[Supplies.Backpack]>0)EquipBackpack();
                    else if(BackpackEquipped)backpackOpen=!backpackOpen;
                }
                if(e.button==1 && BackpackEquipped)UnequipBackpack();
                e.Use();return;
            }
            if(RouteHouseQuickKey(e) || RoutePackDropKey(e))return;
            if(e.type==EventType.Repaint)
            {
                if(GameKeys.Held(KeyCode.H))SweepQuickPack(mouse);
                else lastQuickCell=-1;
                if(!GameKeys.Held(KeyCode.Q))dropKeyHeld=false;
            }
            int crate=HitHouseCrate(mouse),bag=HitPack(mouse,false),belt=HitPack(mouse,true);
            bool onBelt=belt>=0,onCrate=crate>=0; int cell=onCrate?crate:onBelt?belt:bag;
            if(e.type==EventType.MouseDown && cell>=0)
            {
                int id=(onCrate?activeHouseCrate.slots:onBelt?state.packBelt:state.packLayout)[cell]-1;
                if(id>=0 && id<Supplies.Id.Length && (onCrate || state.pack[id]>0))
                {
                    if(e.button==0){dragCell=cell;dragItem=id;dragBelt=onBelt;dragCrate=onCrate;dragOrigin=mouse;isDragging=false;}
                    else if(e.button==1 && !onCrate && UsableInPack(id)){UseInventoryGear(id);SyncPackSlots();}
                } else { detailId=-1; if(onBelt && e.button==0)SelectBelt(cell); }
                e.Use();return;
            }
            if(e.type==EventType.MouseDrag && e.button==0 && dragCell>=0)
            {if((mouse-dragOrigin).sqrMagnitude>25)isDragging=true;e.Use();return;}
            if(e.type==EventType.MouseUp && e.button==0 && dragCell>=0)
            {
                var source=dragCrate?activeHouseCrate?.slots:dragBelt?state.packBelt:state.packLayout;
                int id=source!=null && dragCell<source.Length?source[dragCell]-1:-1;
                if(id<0 || id!=dragItem){CancelPackDrag();e.Use();return;}
                if(isDragging && !dragCrate && id==Supplies.Backpack && GearSlot.Contains(mouse))EquipBackpack();
                else if(isDragging && cell>=0)
                {
                    int moved=0;
                    if(dragCrate) moved=onCrate?MoveInHouseCrate(dragCell,cell):TakeHouseStack(dragCell,onBelt,cell);
                    else if(onCrate)moved=DepositHouseStack(dragBelt,dragCell,cell);
                    else MoveInPack(dragBelt,dragCell,onBelt,cell);
                    if(moved>0)Sound("page",.25f);
                    detailId=-1;
                }
                else if(isDragging && !dragCrate && PackWorldDropZone(mouse))DropFromPack(dragBelt,dragCell,true);
                else if(!isDragging && !dragCrate && id>=0){if(dragBelt)SelectBelt(dragCell);detailId=detailId==id?-1:id;}
                CancelPackDrag();e.Use();return;
            }
        }

        void EquipBackpack()
        {
            state.backpackEquipped=true;backpackOpen=true;detailId=-1;
            SyncPackSlots();RefreshHeldItem();Sound("page",.34f);
        }

        void UnequipBackpack()
        {
            for(int i=BaseBagSlots;i<state.packLayout.Length;i++)
                if(state.packLayout[i]!=0){Notice("Освободите четыре ячейки рюкзака перед снятием");return;}
            if(System.Array.IndexOf(state.packLayout,0,0,BaseBagSlots)<0 && System.Array.IndexOf(state.packBelt,0)<0)
            {Notice("Нет места для снятого рюкзака");return;}
            state.backpackEquipped=false;backpackOpen=false;
            SyncPackSlots();RefreshHeldItem();Sound("page",.34f);
        }
        void PackSlot(bool belt,int cell)
        {
            Rect r=PackRect(belt,cell); int id=(belt?state.packBelt:state.packLayout)[cell]-1;
            bool present=id>=0 && id<Supplies.Id.Length && id<state.pack.Length && state.pack[id]>0;
            bool over=r.Contains(Event.current.mousePosition);
            Fill(r,over?new Color(.72f,.73f,.64f,.48f):new Color(.60f,.61f,.54f,.29f));
            if(present && detailId==id && !belt) Fill(r,new Color(.82f,.83f,.73f,.16f));
            if(belt && cell==state.activeBeltSlot) MarkHotbarSlot(r);
            if(belt)PackText(new Rect(r.x+3,r.y+1,19,14),(cell+1).ToString(),packTiny,new Color(.92f,.93f,.83f,.90f));
            if(!present || (isDragging && !dragCrate && dragBelt==belt && dragCell==cell))return;
            bool stack=CanStackOnGround(id);
            DrawIcon(packIcons[id],r.center+new Vector2(0,-2),stack&&belt?41:52,Color.white);
            if(stack)PackText(new Rect(r.x+1,r.yMax-19,r.width-5,16),"×"+state.pack[id],packAmount);
        }

        void DetailCard()
        {
            if(detailId<0 || detailId>=Supplies.Id.Length || state.pack[detailId]<=0)return;
            var r=new Rect(BagX,BagY-181,344,137);
            Fill(r,new Color(.10f,.108f,.091f,.86f));
            DrawIcon(packIcons[detailId],new Vector2(r.x+33,r.y+41),52,Color.white);
            PackText(new Rect(r.x+68,r.y+8,254,26),Supplies.Name[detailId].ToUpperInvariant(),packName);
            PackText(new Rect(r.x+68,r.y+37,258,58),NoiseDescription(detailId),packInfo);
            var use=new Rect(r.x+68,r.y+99,151,27);
            if(UsableInPack(detailId))
            {
                Fill(use,new Color(.40f,.48f,.27f,.90f));PackText(new Rect(use.x+12,use.y,use.width-16,27),"ИСПОЛЬЗОВАТЬ",packTiny);
                if(GUI.Button(use,GUIContent.none,GUIStyle.none)){UseInventoryGear(detailId);SyncPackSlots();if(state.pack[detailId]<=0)detailId=-1;}
            }
            var back=new Rect(r.xMax-84,r.y+99,75,27);Fill(back,new Color(.47f,.47f,.40f,.39f));
            PackText(new Rect(back.x+10,back.y,62,27),"СКРЫТЬ",packTiny);
            if(GUI.Button(back,GUIContent.none,GUIStyle.none))detailId=-1;
        }

        void RustVital(float y,float now,float max,Color col,string glyph,string caption)
        {
            var r=new Rect(1149,y,118,20);
            Fill(r,new Color(.10f,.11f,.09f,.78f));
            Fill(new Rect(r.x,r.y,r.width*Mathf.Clamp01(now/max),r.height),col);
            PackText(new Rect(r.x+5,r.y,20,20),glyph,packTiny);
            PackText(new Rect(r.x+27,r.y,69,20),Mathf.CeilToInt(now).ToString(),packTiny);
            if(r.Contains(Event.current.mousePosition))PackText(new Rect(981,y-1,161,22),caption,packAmount);
        }

        void LegacyFieldInventoryScreen()
        {
            PackFonts(); SyncPackSlots(); PackInput(Event.current);
            Fill(new Rect(-uiPadX/uiScale,-uiPadY/uiScale,Screen.width/uiScale,Screen.height/uiScale),new Color(.10f,.105f,.080f,.26f));
            DrawPackPreview(new Rect(86,78,284,470));
            Fill(GearSlot,new Color(.58f,.59f,.48f,.32f));
            if(BackpackEquipped)DrawIcon(packIcons[Supplies.Backpack],GearSlot.center,49,Color.white);
            else PackText(new Rect(GearSlot.x+5,GearSlot.y+15,53,22),"СПИНА",packTiny);
            if(backpackOpen && BackpackEquipped)
                for(int i=BaseBagSlots;i<BagCapacity;i++)PackSlot(false,i);
            PackText(new Rect(376,103,240,26),"Класс D  /  "+RoleName(state.role),packName);
            PackText(new Rect(BagX,BagY-29,320,26),"ИНВЕНТАРЬ",packName);
            for(int i=0;i<Rows*PackColumns;i++) PackSlot(false,i);
            for(int i=0;i<BeltCount;i++) PackSlot(true,i);
            DrawHouseCrate();
            DrawRangedFieldRecipes();

            PackText(new Rect(RecipesX,418,342,26),creativeMode ? "КРАФТ · БЕЗ ЗАТРАТ" : "БЫСТРЫЙ КРАФТ",packName);
            int focus=-1;
            for(int i=0;i<RecipeItems.Length;i++)
            {
                var r=RecipeRect(i); bool field=i<QuickRecipes.Length; bool ready=field && CanQuickCraft(QuickRecipes[i]); bool hover=r.Contains(Event.current.mousePosition);
                if(hover){focus=i;Fill(r,new Color(.58f,.59f,.52f,.30f));}
                DrawIcon(packIcons[RecipeItems[i]],r.center,39,ready?Color.white:new Color(.89f,.88f,.81f,.82f));
                if(field && ready) PackText(new Rect(r.x+2,r.y-1,18,18),"★",packTiny,new Color(.89f,.77f,.31f));
                if(!field) Fill(new Rect(r.xMax-10,r.yMax-6,5,3),new Color(.68f,.65f,.51f,.74f));
                if(field && ready && GUI.Button(r,GUIContent.none,GUIStyle.none)) QuickCraft(QuickRecipes[i]);
            }
            if(focus>=0)
            {
                var tip=new Rect(RecipesX,570,308,63);Fill(tip,new Color(.10f,.11f,.09f,.84f));
                PackText(new Rect(tip.x+9,tip.y+4,291,23),Supplies.Name[RecipeItems[focus]].ToUpperInvariant(),packName);
                PackText(new Rect(tip.x+9,tip.y+29,291,30),creativeMode && focus<QuickRecipes.Length ? "Креатив · материалы не нужны" : RecipeNotes[focus],packInfo);
            }
            RustVital(641,health,MaxHealth,new Color(.45f,.65f,.24f,.90f),"+","Здоровье");
            RustVital(664,energy,MaxEnergy,new Color(.26f,.55f,.73f,.90f),"ϟ","Энергия");
            RustVital(687,stamina,MaxStamina,new Color(.80f,.51f,.24f,.90f),"▲","Выносливость");
            DetailCard();
            if(detailId<0 && !isDragging)
            {
                var pos=Event.current.mousePosition;
                int bagHit=HitPack(pos,false),beltHit=HitPack(pos,true);
                int pointed=bagHit>=0 ? state.packLayout[bagHit]-1 : beltHit>=0 ? state.packBelt[beltHit]-1 : -1;
                if(pointed>=0 && pointed<Supplies.Id.Length && state.pack[pointed]>0)
                {
                    float tipWidth=222;
                    var hint=new Rect(Mathf.Clamp(pos.x+14,6,1274-tipWidth),Mathf.Clamp(pos.y-62,5,645),tipWidth,57);
                    Fill(hint,new Color(.12f,.125f,.107f,.90f));
                    PackText(new Rect(hint.x+8,hint.y+2,208,23),Supplies.Name[pointed],packName);
                    PackText(new Rect(hint.x+8,hint.y+27,209,22),UsableInPack(pointed) ? "ЛКМ  Осмотр   ПКМ  Применить" : "ЛКМ  Осмотр   •   Перетащить",packTiny);
                }
            }
            PackText(new Rect(BagX,689,348,24),activeHouseCrate!=null?$"[{GameKeys.Label(KeyCode.H)}] УБРАТЬ В ЯЩИК  •  УДЕРЖИВАЙТЕ И ВЕДИТЕ":$"[{GameKeys.Label(KeyCode.H)}] ПЕРЕМЕСТИТЬ: РЮКЗАК ↔ ПОЯС",packTiny);
            PackText(new Rect(86,648,374,24),"ПЕРЕТАЩИТЕ НА СВОБОДНЫЙ ФОН, ЧТОБЫ ВЫБРОСИТЬ",packTiny);
            PackText(new Rect(241,675,221,26),"Q  БРОСИТЬ  •  SHIFT+Q  ВСЁ",packTiny);
            var footer=new Rect(86,675,146,26);Fill(footer,new Color(.42f,.43f,.36f,.42f));
            PackText(new Rect(footer.x+8,footer.y,134,25),activeHouseCrate!=null?"TAB   ЗАКРЫТЬ ЯЩИК":"TAB   ЗАКРЫТЬ",packTiny);
            if(GUI.Button(footer,GUIContent.none,GUIStyle.none))Open(null);
            if(isDragging && dragCell>=0)
            {
                int id=dragItem;var cursor=Event.current.mousePosition;
                if(id>=0 && id<packIcons.Length)
                {
                    bool floor=!dragCrate && PackWorldDropZone(cursor);
                    if(floor)
                    {
                        var hint=new Rect(Mathf.Clamp(cursor.x-92,3,1090),Mathf.Clamp(cursor.y+25,2,692),184,24);
                        Fill(hint,new Color(.16f,.12f,.09f,.94f));
                        var tint=new Color(1f,.77f,.46f);
                        string action=CanMoveDrops?"Отпустить: на пол ×"+(CanStackOnGround(id)?state.pack[id]:1):"Сейчас бросить нельзя";
                        PackText(new Rect(hint.x+8,hint.y,170,24),action,packTiny,tint);
                    }
                    DrawIcon(packIcons[id],cursor,48,Color.white);
                }
            }
        }
    }
}
