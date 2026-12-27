using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        Transform heldSocket;
        readonly GameObject[] heldObjects=new GameObject[Supplies.Id.Length];
        int shownHeld=-1;
        WeaponViewmodel activeView;

        int StockedBeltItem(int position)
        {
            if(state==null || state.pack==null || state.packBelt==null || position<0 || position>=state.packBelt.Length)return -1;
            int id=state.packBelt[position]-1;
            return id>=0 && id<Supplies.Id.Length && id<state.pack.Length && state.pack[id]>0 ? id : -1;
        }
        int HeldSupply => state==null ? -1 : StockedBeltItem(state.activeBeltSlot);

        void UpdateFlashlightPower()
        {
            if(HeldSupply!=Supplies.Flashlight || battery<=0) flashOn=false;
            if(flash!=null){flash.enabled=flashOn;flash.range=ClockworkTorchRange;}
        }

        void TickFlashlight(float dt)
        {
            UpdateFlashlightPower();
            if(!flashOn) return;
            battery=Mathf.Max(0,battery-dt*(Indoor ? .31f : .20f)*ClockworkTorchDrain);
            if(battery<=0) UpdateFlashlightPower();
        }

        void AttachFlashlightBeam(Transform body)
        {
            flash=IndustrialArt.Group(body,"Лампа фонаря",new Vector3(0,0,.255f)).gameObject.AddComponent<Light>();
            flash.type=LightType.Spot; flash.range=ClockworkTorchRange; flash.spotAngle=63; flash.innerSpotAngle=27;
            HdrpWorldLighting.InitPunctual(flash); flash.color=new Color(1f,.823f,.625f); flash.intensity=HdrpWorldLighting.Candela(5.7f);
            flash.shadowBias=.018f; flash.shadowNormalBias=.18f;
            monitor.Torch=flash;
            flash.renderMode=LightRenderMode.ForcePixel; flash.shadows=LightShadows.Hard;
            flash.cullingMask &= ~(1<<11); flash.enabled=false;
        }

        void RefreshHeldItem()
        {
            if(heldSocket==null || !started || state==null)return;
            int id=HeldSupply;
            UpdateFlashlightPower();
            if(id==shownHeld){if(id>=0 && NoiseProps.Wearable(id) && heldObjects[id])heldObjects[id].SetActive(state.noiseWornItem!=id);return;}
            if(shownHeld>=0 && heldObjects[shownHeld]!=null)heldObjects[shownHeld].SetActive(false);
            shownHeld=id;
            activeView=null;
            if(id<0){FitGlove(id);return;}
            bool create=heldObjects[id]==null;
            if(create)
            {
                var t=IndustrialArt.Group(heldSocket,"В руке · "+Supplies.Name[id],Vector3.zero);
                // Furniture is carried as a folded plan so it never blocks the placement silhouette.
                if(id==Supplies.Workbench || id==Supplies.Stove) CreateBenchPlan(t);
                else if(!WeaponViewmodel.TryMount(art,t,id)) InventoryStudio.CreateItem(art,t,id);
                if(id==Supplies.Flashlight) AttachFlashlightBeam(t);
                // Include dormant variants (e.g. cracks that become visible after wear).
                ViewLayer(t);
                foreach(var collider in t.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
                heldObjects[id]=t.gameObject;
            }
            if(heldObjects[id].TryGetComponent<FieldWeaponRig>(out var rig))activeView=rig.View;
            if(activeView)appliedGrip=int.MinValue;
            FitGlove(id);
            if(create)SeatHeldProp(heldObjects[id].transform,id);
            heldObjects[id].SetActive(!NoiseProps.Wearable(id)||state.noiseWornItem!=id);
            RefreshNoiseHeldArt(id);
        }

        void CycleBelt(int delta)
        {
            if(state==null || delta==0)return;
            SelectBelt((state.activeBeltSlot+(delta%BeltCount)+BeltCount)%BeltCount);
        }
        void UseHeldSupply()
        {
            int id=HeldSupply;
            if(id<0){Notice("В руке ничего нет");return;}
            if(id==Supplies.Flashlight){ToggleFlashlight();return;}
            UseInventoryGear(id);
            RefreshHeldItem();
        }
        void ReadHotbarInput(bool allowUse=true)
        {
            float wheel=Input.mouseScrollDelta.y;
            if(Mathf.Abs(wheel)>.01f)CycleBelt(wheel>0 ? -1 : 1);
            for(int i=0;i<BeltCount;i++)
            {
                if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)) ||
                    Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1+i))){SelectBelt(i);break;}
            }
            if(!allowUse)return;
            // Pickup is handled once by the normal interaction ray; the light has its own action.
            if((HeldSupply!=Supplies.Workbench && GameKeys.Down(KeyCode.X)) ||
               (GameKeys.Down(KeyCode.E) && HeldSupply==Supplies.Flashlight))Strike();
        }

        static void MarkHotbarSlot(Rect r)
        {
            Color rim=new Color(.91f,.85f,.62f,.98f);
            Fill(new Rect(r.x,r.y,r.width,2),rim);
            Fill(new Rect(r.x,r.y+2,2,r.height-4),rim);
            Fill(new Rect(r.xMax-2,r.y+2,2,r.height-4),rim);
            Fill(new Rect(r.x,r.yMax-3,r.width,3),rim);
        }

        readonly GUIContent hotbarMeasure=new GUIContent();
        static readonly string[] hotbarSlotLabels=BuildHotbarSlotLabels();
        static string[] BuildHotbarSlotLabels()
        {
            var values=new string[BeltCount];
            for(int i=0;i<values.Length;i++)values[i]=(i+1).ToString();
            return values;
        }
        void DrawGameplayHotbar(float bottom)
        {
            if(!started || panel.HasValue || state==null)return;
            PackFonts();
            float y=bottom-BeltPitch-14;
            for(int i=0;i<BeltCount;i++)
            {
                Rect r=new Rect(BeltX+i*BeltPitch,y,BeltPitch-2,BeltPitch-2);
                bool active=i==state.activeBeltSlot;
                Fill(r,active ? new Color(.26f,.26f,.19f,.86f) : new Color(.17f,.18f,.15f,.69f));
                if(active)MarkHotbarSlot(r);
                int id=StockedBeltItem(i);
                if(id>=0 && packIcons!=null && packIcons[id]!=null)
                {
                    bool stack=CanStackOnGround(id);
                    DrawIcon(packIcons[id],r.center+new Vector2(0,-1),stack?38:48,Color.white);
                    if(stack)PackText(new Rect(r.x+1,r.yMax-17,r.width-5,14),"×"+state.pack[id],packAmount);
                }
                PackText(new Rect(r.x+4,r.y+2,14,13),hotbarSlotLabels[i],packTiny,active?UiWhite:PackHotbarMuted);
            }
            int carried=HeldSupply;
            string name=carried==Supplies.Workbench ? (Indoor ? "Верстак I · выйдите в Зону" : "ЛКМ / Q · поставить    ПКМ · повернуть") : carried<0 ? "Кулаки" : Supplies.Name[carried];
            hotbarMeasure.text=name;
            float tw=packName.CalcSize(hotbarMeasure).x;
            Fill(new Rect(640-tw*.5f-9,y-27,tw+18,24),new Color(.06f,.065f,.052f,.62f));
            PackText(new Rect(640-tw*.5f,y-27,tw+3,24),name,packName);
        }
        static readonly Color PackHotbarMuted=new Color(.84f,.85f,.75f,.91f);
    }
}
