using TMPro;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        RustInventoryCanvas rustPack;
        RustInventoryTurntable rustItemStudio;
        internal bool RustInventoryVisible=>panel==Panel.Inventory && state!=null && !storePhotoMode && !lanChatOpen;
        static readonly Color32 InvInk=new Color32(22,24,26,247),InvTile=new Color32(44,48,52,255),
            InvHot=new Color32(62,67,72,255),InvRed=new Color32(205,65,43,255),InvLight=new Color32(238,237,228,255),
            InvMuted=new Color32(177,181,178,255),InvGold=new Color32(218,175,96,255),InvGreen=new Color32(154,190,126,255);
        static Rect IR(float x,float y,float w,float h)=>new Rect(x,y,w,h);
        static readonly Rect RPortrait=IR(102,122,258,397), RFace=IR(363,482,46,46),
            RItem=IR(BagX+5,BagY-172,115,115),RFooter=IR(86,675,146,26);
        static readonly string[] BagNames=InventoryKeys("Bag",28),BeltNames=InventoryKeys("Belt",6),
            CrateNames=InventoryKeys("Crate",12),FieldNames=InventoryKeys("Field",12),RecipeNames=InventoryKeys("Quick",15);
        static string[] InventoryKeys(string prefix,int n){var a=new string[n];for(int i=0;i<n;i++)a[i]=prefix+i;return a;}
        bool InvDetail=>detailId>=0 && detailId<Supplies.Id.Length && state.pack[detailId]>0;
        int rustPackHover=-1;
        int RustPackTarget(Vector2 p)
        {
            if(GearSlot.Contains(p))return 80;
            if(RFace.Contains(p) && NoiseProps.Wearable(state.noiseWornItem))return 81;
            if(RFooter.Contains(p))return 82;
            int bag=HitPack(p,false);if(bag>=0)return bag;
            int belt=HitPack(p,true);if(belt>=0)return 32+belt;
            int crate=HitHouseCrate(p);if(crate>=0)return 40+crate;
            for(int i=0;i<RecipeItems.Length;i++)if(RecipeRect(i).Contains(p))return 60+i;
            return -1;
        }
        void RustInventoryActions(Event e)
        {
            if(e.type!=EventType.Repaint)DrawPackPreview(RPortrait);
            if(InvDetail){
                if(e.type==EventType.MouseDrag && e.button==0 && RItem.Contains(e.mousePosition) && rustItemStudio){
                    rustItemStudio.Turn(e.delta.x);e.Use();
                }
                if(UsableInPack(detailId) && GUI.Button(IR(BagX+121,BagY-77,129,27),GUIContent.none,GUIStyle.none)){
                    UseInventoryGear(detailId);SyncPackSlots();if(state.pack[detailId]<=0)detailId=-1;
                }
                if(GUI.Button(IR(BagX+258,BagY-77,81,27),GUIContent.none,GUIStyle.none))detailId=-1;
            }
            if(RFace.Contains(e.mousePosition) && e.type==EventType.MouseDown && e.button==1 && NoiseProps.Wearable(state.noiseWornItem)){
                ToggleNoiseWear(state.noiseWornItem);e.Use();
            }
            if(activeHouseCrate==null){
                int c=0;
                foreach(var recipe in ArmsRecipes){if(!recipe.Field)continue;
                    var r=IR(RecipesX+c++*58,346,56,52);
                    if(CanCraftRanged(recipe) && GUI.Button(r,GUIContent.none,GUIStyle.none))CraftRanged(recipe);
                }
            }
            for(int i=0;i<QuickRecipes.Length;i++)
                if(CanQuickCraft(QuickRecipes[i]) && GUI.Button(RecipeRect(i),GUIContent.none,GUIStyle.none))QuickCraft(QuickRecipes[i]);
            if(GUI.Button(RFooter,GUIContent.none,GUIStyle.none))Open(null);
        }
        void FieldInventoryScreen()
        {
            // Missing font/shader on a constrained renderer cannot make the backpack unusable.
            if(!RustUITheme.Typeface){if(rustPack)rustPack.Hide();LegacyFieldInventoryScreen();return;}
            PackFonts();SyncPackSlots();var e=Event.current;int hover=RustPackTarget(e.mousePosition);
            if(e.type==EventType.Repaint && hover!=rustPackHover){
                rustPackHover=hover;if(hover>=0)RustUITheme.PlayFeedback(sounds,true);
            }
            if(e.type==EventType.MouseDown && e.button<=1 && hover>=0)RustUITheme.PlayFeedback(sounds,false);
            PackInput(e);RustInventoryActions(e);
            if(!RustInventoryVisible){if(rustPack)rustPack.Hide();return;}
        }

        // Populate the retained canvas before Unity renders the overlay.
        // Repaint is too late on the opening frame, leaving only the blurred world.
        void RenderPackCanvas()
        {
            if(!RustInventoryVisible || !RustUITheme.Typeface || Screen.width<=0 || Screen.height<=0)return;
            UpdateUiScale();
            SyncPackSlots();
            var pointer=Input.mousePosition;
            var mouse=new Vector2(pointer.x-uiPadX,Screen.height-pointer.y-uiPadY)/uiScale;
            if(!rustPack)rustPack=RustInventoryCanvas.Attach(this);
            var v=rustPack;v.Begin(uiScale);
            v.Box("Shade",IR(-uiPadX/uiScale,-uiPadY/uiScale,Screen.width/uiScale,Screen.height/uiScale),new Color(.025f,.03f,.034f,.63f));
            v.Box("Header",IR(76,29,1114,58),InvInk);
            v.Tex("Stock",IR(76,29,1114,58),RustUITheme.Grain,new Color(.42f,.43f,.44f,.020f),false);
            v.Box("HeaderAccent",IR(76,29,5,58),InvRed);
            v.Text("HeaderName",IR(98,33,414,49),"ИНВЕНТАРЬ",32,InvLight,true);
            v.Text("HeaderOrigin",IR(1096,45,73,27),RoleName(state.role),16,InvMuted,false,TextAlignmentOptions.MidlineRight);
            if(Time.unscaledTime<noticeUntil)v.Text("InventoryNotice",IR(474,40,600,35),notice,14,InvGold,false,TextAlignmentOptions.MidlineRight,true);

            v.Box("BodyCard",IR(76,97,354,535),InvInk);
            v.Text("BodyLabel",IR(96,102,220,25),"ПЕРСОНАЖ",14,InvMuted,true);
            v.Text("BodyIndex",IR(351,102,59,25),"01 / 03",12,InvMuted,false,TextAlignmentOptions.MidlineRight);
            v.Tex("LivePortrait",RPortrait,previewReady && previewTexture && previewTexture.IsCreated()?(Texture)previewTexture:packOperative,Color.white);
            v.Text("Turn",IR(100,509,245,21),"ЛКМ + движение: повернуть",12,InvMuted);
            v.Box("EquipRule",IR(96,536,315,1),InvHot);
            v.Text("EquipLabel",IR(100,531,145,21),"СНАРЯЖЕНИЕ",12,InvLight,true);
            v.Box("BackGear",GearSlot,GearSlot.Contains(mouse)?InvHot:InvTile);
            if(BackpackEquipped)v.Tex("WornBackpack",Inset(GearSlot,2),packIcons[Supplies.Backpack],Color.white);
            else v.Sprite("BagOutline",Inset(GearSlot,13),RustUITheme.Icon("backpack"),InvMuted);
            if(BackpackEquipped && backpackOpen)for(int i=BaseBagSlots;i<BagCapacity;i++)DrawRustPackCell(false,i,mouse);
            else v.Text("BackpackHint",IR(166,553,239,54),BackpackEquipped?"ЛКМ: открыть рюкзак\nПКМ: снять":"Рюкзак не надет",12,InvMuted,false,TextAlignmentOptions.MidlineLeft,true);
            int face=state.noiseWornItem;
            if(NoiseProps.Wearable(face)){
                v.Box("FaceGear",RFace,InvTile);v.Tex("FaceItem",Inset(RFace,2),packIcons[face],Color.white);
                if(RFace.Contains(mouse))v.Text("FaceHint",IR(102,482,251,26),Supplies.Name[face]+" · ПКМ: снять",12,InvLight);
            }
            v.Box("BagCard",IR(BagX-10,BagY-43,366,362),InvInk);
            int used=0;for(int i=0;i<state.packLayout.Length;i++)if(state.packLayout[i]!=0)used++;
            v.Text("BagTitle",IR(BagX,BagY-39,190,34),"РЮКЗАК",22,InvLight,true);
            v.Text("BagCount",IR(BagX+209,BagY-35,135,25),used+" / "+BagCapacity,15,InvMuted,false,TextAlignmentOptions.MidlineRight);
            for(int n=0;n<BaseBagSlots;n++)DrawRustPackCell(false,n,mouse);
            for(int n=0;n<BeltCount;n++)DrawRustPackCell(true,n,mouse);
            v.Text("BeltTitle",IR(BagX,691,344,23),"ПОЯС    /    1 – 6     ·     ["+GameKeys.Label(KeyCode.H)+"] ПЕРЕМЕСТИТЬ",12,InvMuted,true);

            v.Box("CraftCard",IR(RecipesX-2,219,368,418),InvInk);
            if(activeHouseCrate!=null)RenderRustCrate(mouse);
            else RenderRustField(mouse);
            v.Box("QuickRule",IR(RecipesX+3,407,342,1),InvHot);
            v.Text("QuickTitle",IR(RecipesX+4,414,342,31),creativeMode?"БЕСПЛАТНЫЙ КРАФТ":"БЫСТРЫЙ КРАФТ",20,InvLight,true);
            int focus=-1;
            for(int i=0;i<RecipeItems.Length;i++){
                var r=RecipeRect(i);bool over=r.Contains(mouse);if(over)focus=i;
                bool ready=i<QuickRecipes.Length && CanQuickCraft(QuickRecipes[i]);string k=RecipeNames[i];
                v.Box(k,r,over?InvHot:InvTile);v.Tex(k+"Art",Inset(r,3),packIcons[RecipeItems[i]],Color.white);
                if(ready)v.Box(k+"Ready",IR(r.x,r.yMax-3,r.width,3),InvGreen);
                if(!ready)v.Sprite(k+"Bench",IR(r.xMax-13,r.yMax-13,11,11),RustUITheme.Icon("lock"),InvGold);
            }
            v.Text("RecipeLabel",IR(RecipesX+5,565,343,29),focus>=0?Supplies.Name[RecipeItems[focus]]:"Выберите рецепт",18,InvLight,true);
            v.Text("RecipeNotes",IR(RecipesX+5,596,343,33),focus>=0?(creativeMode && focus<QuickRecipes.Length?"Материалы не нужны":RecipeNotes[focus]):"Зелёная полоса: можно изготовить",13,InvMuted,false,TextAlignmentOptions.MidlineLeft,true);
            v.Text("DropTip",IR(86,642,361,26),"Перетащите на свободный фон, чтобы выбросить",14,InvMuted);
            v.Box("Close",RFooter,InvTile);v.Text("CloseCaption",RFooter,"TAB  /  ЗАКРЫТЬ",13,InvLight,true,TextAlignmentOptions.Center);
            v.Text("DropKey",IR(242,674,218,28),GameKeys.Label(KeyCode.Q)+"  Бросить   ·   Shift  Весь стак",12,InvMuted);
            DrawRustVital("Health",641,health,MaxHealth,"health","ЗДОРОВЬЕ",InvGreen);
            DrawRustVital("Energy",664,energy,MaxEnergy,"energy","ЭНЕРГИЯ",InvGold);
            DrawRustVital("Stamina",687,stamina,MaxStamina,"","ВЫНОСЛИВОСТЬ",new Color32(125,170,191,255));
            RenderRustItemInspector(mouse);
            v.End();
        }
        static Rect Inset(Rect r,float n)=>new Rect(r.x+n,r.y+n,r.width-2*n,r.height-2*n);
        void DrawRustVital(string k,float y,float value,float max,string sprite,string name,Color tint){
            var v=rustPack;var r=IR(RecipesX,y,349,19);
            v.Box(k,r,InvInk);v.Box(k+"Fill",IR(r.x,r.yMax-2,r.width*Mathf.Clamp01(value/Mathf.Max(1,max)),2),tint);
            if(sprite!="")v.Sprite(k+"Icon",IR(r.x+5,y+2,14,14),RustUITheme.Icon(sprite),tint);
            v.Text(k+"Label",IR(r.x+25,y,230,18),name,11,InvMuted,true);
            v.Text(k+"Value",IR(r.xMax-76,y,69,18),Mathf.CeilToInt(value).ToString(),14,InvLight,true,TextAlignmentOptions.MidlineRight);
        }
        void DrawRustPackCell(bool belt,int index,Vector2 mouse)
        {
            var r=PackRect(belt,index);var k=belt?BeltNames[index]:BagNames[index];int id=(belt?state.packBelt:state.packLayout)[index]-1;
            rustPack.Box(k,r,r.Contains(mouse)?InvHot:belt?new Color32(52,55,57,255):InvTile);
            if(id>=0 && id<packIcons.Length && !(isDragging && !dragCrate && dragBelt==belt && dragCell==index)){
                rustPack.Tex(k+"Art",Inset(r,2),packIcons[id],Color.white);
                if(CanStackOnGround(id)){
                    float badge=Mathf.Min(r.width-4,12+8*state.pack[id].ToString().Length);
                    rustPack.Box(k+"QtyShade",IR(r.xMax-badge-2,r.yMax-19,badge,16),InvInk);
                    rustPack.Text(k+"Count",IR(r.x+3,r.yMax-19,r.width-6,16),"×"+state.pack[id],12,InvLight,true,TextAlignmentOptions.MidlineRight);
                }
            }
            if(belt)rustPack.Text(k+"Key",IR(r.x+3,r.y,16,16),(index+1).ToString(),12,InvMuted,true);
            if((belt && state.activeBeltSlot==index) || (id>=0 && detailId==id))
                rustPack.Box(k+"Accent",IR(r.x,r.yMax-3,r.width,3),InvRed);
        }
        void RenderRustCrate(Vector2 mouse)
        {
            var v=rustPack;var crate=activeHouseCrate;v.Text("CrateTitle",IR(RecipesX+4,226,344,30),crateCaption??"ЯЩИК",20,InvLight,true);
            for(int i=0;i<HouseCrateSlots;i++){
                var r=HouseCrateRect(i);var k=CrateNames[i];int id=crate.slots[i]-1;
                v.Box(k,r,r.Contains(mouse)?InvHot:InvTile);if(id<0 || (isDragging && dragCrate && dragCell==i))continue;
                v.Tex(k+"Art",Inset(r,2),packIcons[id],Color.white);
                v.Text(k+"Count",IR(r.x+2,r.yMax-18,r.width-5,16),"×"+crate.counts[i],13,InvLight,true,TextAlignmentOptions.MidlineRight);
            }
            int hover=HitHouseCrate(mouse);
            v.Text("CrateHint",IR(RecipesX+4,380,342,21),hover>=0 && crate.slots[hover]>0?Supplies.Name[crate.slots[hover]-1]:"["+GameKeys.Label(KeyCode.H)+"] Забрать   ·   Перетащить в рюкзак",12,InvMuted);
        }
        void RenderRustField(Vector2 mouse)
        {
            var v=rustPack;
            v.Text("CraftHeader",IR(RecipesX+5,227,344,35),"ИЗГОТОВЛЕНИЕ",24,InvLight,true);
            v.Text("FieldLabel",IR(RecipesX+5,314,343,26),"ПОЛЕВАЯ СБОРКА",14,InvMuted,true);
            int i=0;
            foreach(var recipe in ArmsRecipes){
                if(!recipe.Field)continue;
                var r=IR(RecipesX+i*58,346,56,52);var k=FieldNames[i++];bool ready=CanCraftRanged(recipe);bool over=r.Contains(mouse);
                v.Box(k,r,over?InvHot:InvTile);v.Tex(k+"Art",Inset(r,3),packIcons[recipe.Result],Color.white);
                if(ready)v.Box(k+"Ready",IR(r.x,r.yMax-3,r.width,3),InvGreen);
                else v.Sprite(k+"Lock",IR(r.xMax-14,r.yMax-14,12,12),RustUITheme.Icon("lock"),InvGold);
                if(over)v.Text("FieldHelp",IR(RecipesX+5,266,344,41),Supplies.Name[recipe.Result]+"   /   "+(creativeMode?"Без затрат":"Детали "+recipe.Scrap+" · Древесина "+recipe.Wood),13,InvLight,false,TextAlignmentOptions.MidlineLeft,true);
            }
        }
        void RenderRustItemInspector(Vector2 mouse)
        {
            var v=rustPack;
            if(InvDetail){
                var r=IR(BagX,BagY-181,344,137);
                v.Box("Inspector",r,InvInk);
                if(!rustItemStudio)rustItemStudio=RustInventoryTurntable.Attach(this);
                var live=rustItemStudio.Show(art,detailId);
                v.Tex("ItemPortrait",RItem,live?(Texture)live:packIcons[detailId],Color.white);
                v.Text("ItemName",IR(r.x+121,r.y+4,218,32),Supplies.Name[detailId],18,InvLight,true);
                v.Text("ItemInfo",IR(r.x+121,r.y+38,219,60),NoiseDescription(detailId),12,InvMuted,false,TextAlignmentOptions.MidlineLeft,true);
                if(UsableInPack(detailId)){
                    var u=IR(BagX+121,BagY-77,129,27);v.Box("Use",u,InvRed);v.Text("UseTitle",u,"ПРИМЕНИТЬ",12,InvLight,true,TextAlignmentOptions.Center);
                }
                var b=IR(BagX+258,BagY-77,81,27);v.Box("Hide",b,InvTile);v.Text("HideTitle",b,"СКРЫТЬ",12,InvLight,true,TextAlignmentOptions.Center);
            }else{
                if(rustItemStudio)rustItemStudio.Park();
                if(!isDragging){
                    int a=HitPack(mouse,false),b=HitPack(mouse,true);int id=a>=0?state.packLayout[a]-1:b>=0?state.packBelt[b]-1:-1;
                    if(id>=0){
                        var t=IR(Mathf.Clamp(mouse.x+14,6,1044),Mathf.Clamp(mouse.y-61,5,648),229,53);
                        v.Box("HoverTip",t,InvInk);v.Text("Pointed",IR(t.x+8,t.y+2,216,25),Supplies.Name[id],16,InvLight,true);
                        v.Text("Instructions",IR(t.x+8,t.y+27,216,20),UsableInPack(id)?"ЛКМ  Осмотр    ПКМ  Применить":"ЛКМ  Осмотр    ·    Перетащить",12,InvMuted);
                    }
                }
            }
            if(isDragging && dragItem>=0 && dragItem<packIcons.Length){
                if(!dragCrate && PackWorldDropZone(mouse)){
                    var t=IR(Mathf.Clamp(mouse.x-92,3,1090),Mathf.Clamp(mouse.y+25,2,692),184,24);
                    v.Box("DragTip",t,InvInk);v.Text("DropMsg",t,CanMoveDrops?"Отпустить: на пол ×"+(CanStackOnGround(dragItem)?state.pack[dragItem]:1):"Сейчас бросить нельзя",12,InvGold,true,TextAlignmentOptions.Center);
                }
                v.Tex("DragGhost",IR(mouse.x-24,mouse.y-24,48,48),packIcons[dragItem],Color.white);
            }
        }
    }
}