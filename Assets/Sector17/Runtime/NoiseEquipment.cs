using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    [Serializable]internal sealed class NoiseCondition
    {
        public int serial;
        public float wear;
        internal uint Identity{
            get{if(serial==0){serial=BitConverter.ToInt32(Guid.NewGuid().ToByteArray(),0);if(serial==0)serial=1;}return unchecked((uint)serial);}
        }
    }
    [Serializable]internal sealed class StoredNoiseGear{public int locker,item;public NoiseCondition condition;}
    [Serializable]internal sealed class NoiseWorldRecord{public string key;public float wear;}
    internal sealed class SoundDamageArt:MonoBehaviour
    {
        internal GameObject first,last;
        internal void SetWear(float wear){if(first)first.SetActive(wear>=.33f);if(last)last.SetActive(wear>=.67f);}
    }
    internal sealed class NoiseScenery:MonoBehaviour
    {
        internal SectorGame Owner;internal string Key;internal SoundDamageArt Visual;
        void OnDestroy(){if(Owner)Owner.UnregisterNoiseScenery(this);}
    }
    internal static class NoiseProps
    {
        internal static byte Kind(int item)=>item==Supplies.FieldMask?(byte)1:item==Supplies.Respirator?(byte)2:item==Supplies.GlassFlask?(byte)3:(byte)0;
        internal static int Item(byte k)=>k==1?Supplies.FieldMask:k==2?Supplies.Respirator:k==3?Supplies.GlassFlask:-1;
        internal static bool Wearable(int id)=>id==Supplies.FieldMask || id==Supplies.Respirator;
        internal static SoundDamageArt Build(IndustrialArt a,Transform t,byte kind){
            var shell=a.Paint(kind==2?"#424F48":"#53635F",.55f);
            var glass=a.Paint(kind==3?"#8AB8B3":"#7D9D9F",.16f);
            var lines=a.Paint("#D8EBE6",.3f);
            float dx,y,z;
            if(kind==3){
                a.Facet(t,"Стеклянный корпус",new Vector3(0,.082f,0),new Vector3(.123f,.154f,.098f),glass);
                a.Facet(t,"Горлышко",new Vector3(0,.167f,0),new Vector3(.045f,.055f,.045f),glass);
                a.Facet(t,"Пробка",new Vector3(0,.2f,0),new Vector3(.053f,.023f,.053f),a.Rubber);
                dx=.027f;y=.092f;z=-.05f;
            }else{
                a.Facet(t,"Корпус",new Vector3(0,.09f,0),new Vector3(.22f,.211f,.104f),shell);
                a.Box(t,"Линза",new Vector3(0,.126f,-.049f),new Vector3(.169f,.065f,.018f),glass);
                a.Box(t,"Лямка",new Vector3(0,.105f,.068f),new Vector3(.181f,.022f,.018f),a.Rubber);
                int count=kind==2?2:1;
                for(int i=0;i<count;i++)a.Facet(t,"Кассета",new Vector3(count==1?0:(i==0?-.069f:.069f),.044f,-.047f),
                    new Vector3(kind==2?.077f:.043f,.062f,.07f),kind==2?a.Metal:a.Rubber);
                dx=.042f;y=.13f;z=-.06f;
            }
            var v=t.gameObject.AddComponent<SoundDamageArt>();
            var c1=IndustrialArt.Group(t,"Первая трещина",Vector3.zero);var c2=IndustrialArt.Group(t,"Сколы",Vector3.zero);
            Vector3 k=new Vector3(-dx*.15f,y,z);
            a.Pipe(c1,k+new Vector3(-dx,.024f,0),k,.0036f,lines);
            a.Pipe(c1,k,k+new Vector3(dx*.42f,-.02f,0),.003f,lines);
            a.Pipe(c2,k,k+new Vector3(dx*.98f,.016f,0),.0036f,lines);
            a.Pipe(c2,k+new Vector3(dx*.98f,.016f,0),k+new Vector3(dx*1.3f,-.018f,0),.003f,lines);
            v.first=c1.gameObject;v.last=c2.gameObject;v.SetWear(0);return v;
        }
    }
    internal sealed partial class SectorGame
    {
        readonly Dictionary<string,NoiseScenery> noiseScenery=new Dictionary<string,NoiseScenery>(StringComparer.Ordinal);
        internal bool RouteInventoryClose(bool tabDown){
            if(!tabDown || !started || panel!=Panel.Inventory)return false;
            lanInputFrame=Time.frameCount;CancelPackDrag();Open(null);return true;
        }
        int menuEscapeFrame=-1;
        bool RouteMenuEscape(bool pressed){
            if(!pressed)return false;
            if(menuEscapeFrame==Time.frameCount)return true;
            if(!lanChatOpen && (!panel.HasValue || panel==Panel.Main))return false;
            menuEscapeFrame=lanInputFrame=Time.frameCount;
            if(lanChatOpen){CloseLanEditor();return true;}
            switch(panel.Value){
                case Panel.Lan:ExitLanPanel();break;
                case Panel.Settings:SaveSettings();break;
                case Panel.Intake:CancelWorldIntake();break;
                case Panel.WorldSlotArchive:OpenWorldSlots();break;
                case Panel.WorldSlots:Open(Panel.Main);break;
                case Panel.Archive:Open(!started || archiveFromTitle?Panel.Main:Panel.Tablet);break;
                case Panel.RangedWorkbench:Open(Panel.Workbench);break;
                case Panel.Lost:BackToTitle();break; // Never resume a dead character.
                default:Open(started?(Panel?)null:Panel.Main);break;
            }
            return true;
        }
        NoiseCondition PackCondition(int item,bool create){
            byte k=NoiseProps.Kind(item);
            if(k==0||state==null||state.pack==null||item>=state.pack.Length||state.pack[item]<=0)return null;
            if(state.noiseKit==null || state.noiseKit.Length!=3)Array.Resize(ref state.noiseKit,3);
            var a=state.noiseKit[k-1];if(a==null && create)state.noiseKit[k-1]=a=new NoiseCondition();
            return a;
        }
        void PutCondition(int item,NoiseCondition condition){
            byte k=NoiseProps.Kind(item);if(k==0||state==null)return;
            if(state.noiseKit==null||state.noiseKit.Length!=3)Array.Resize(ref state.noiseKit,3);
            state.noiseKit[k-1]=condition;
        }
        NoiseCondition TakeCondition(int item){
            var a=PackCondition(item,true);if(a==null)return null;
            PutCondition(item,null);if(state.noiseWornItem==item)state.noiseWornItem=0;return a;
        }
        void LockerNoiseTransfer(int item,bool deposit){
            if(NoiseProps.Kind(item)==0)return;
            var list=state.noiseLocker??(state.noiseLocker=new List<StoredNoiseGear>());
            if(deposit)list.Add(new StoredNoiseGear{locker=lockerSlot,item=item,condition=TakeCondition(item)});
            else{
                int i=list.FindLastIndex(a=>a!=null&&a.locker==lockerSlot&&a.item==item);
                PutCondition(item,i<0?new NoiseCondition():list[i].condition);
                if(i>=0)list.RemoveAt(i);
            }
        }
        bool ToggleNoiseWear(int item){
            if(!NoiseProps.Wearable(item)||PackCondition(item,true)==null)return false;
            bool on=state.noiseWornItem!=item;state.noiseWornItem=on?item:0;
            RefreshHeldItem();Notice((on?"Надето: ":"Снято: ")+Supplies.Name[item]);Sound("page",.24f);return true;
        }
        void UseInventoryGear(int item){if(!ToggleNoiseWear(item))UseSupply(item);}
        byte CurrentNoiseGear(bool held){
            if(state==null)return 0;int id=held?HeldSupply:state.noiseWornItem;
            if(held && id==state.noiseWornItem)return 0;
            return PackCondition(id,true)!=null?NoiseProps.Kind(id):(byte)0;
        }
        uint NoiseGearIdentity(bool held){
            int id=NoiseProps.Item(CurrentNoiseGear(held));return PackCondition(id,true)?.Identity??0u;
        }
        float CurrentNoiseWear(bool held){
            int id=NoiseProps.Item(CurrentNoiseGear(held));return Mathf.Clamp01(PackCondition(id,false)?.wear??0f);
        }
        static int NoiseStage(float d)=>d>=1?3:d>=.67f?2:d>=.33f?1:0;
        void ApplyGearNoise(bool held,byte kind,float wear,bool broken){
            if(kind==0||kind!=CurrentNoiseGear(held)||float.IsNaN(wear)||float.IsInfinity(wear))return;
            int item=NoiseProps.Item(kind);var a=PackCondition(item,true);if(a==null)return;
            int before=NoiseStage(a.wear);a.wear=Mathf.Max(a.wear,broken?1:Mathf.Clamp01(wear));
            if(a.wear>=1){
                TakeCondition(item);state.pack[item]=Mathf.Max(0,state.pack[item]-1);SyncPackSlots();RefreshHeldItem();
                Notice(Supplies.Name[item]+": разбито");Sound("clang",.3f);
            }else if(NoiseStage(a.wear)>before){RefreshNoiseHeldArt(item);Notice(Supplies.Name[item]+": "+(a.wear>=.67f?"глубокие трещины":"появилась трещина"));Sound("clang",.18f);}
        }
        void RefreshNoiseHeldArt(int item){
            if(NoiseProps.Kind(item)==0 || item>=heldObjects.Length || !heldObjects[item])return;
            var art=heldObjects[item].GetComponentInChildren<SoundDamageArt>(true);
            if(art)art.SetWear(PackCondition(item,false)?.wear??0);
        }
        string NoiseDescription(int item){
            byte k=NoiseProps.Kind(item);if(k==0)return ItemDescription(item);
            var a=PackCondition(item,false);float wear=a?.wear??0;
            string desc=k==3?"Хрупкая колба. Незащищена в руке и на земле.":k==2?"Усиленный респиратор: выдерживает более громкий звук.":"Маска с тонкой линзой: долгий громкий звук повреждает её.";
            return desc+" "+(state.noiseWornItem==item?"Надето. ":"")+"Целостность: "+Mathf.RoundToInt((1-wear)*100)+"%.";
        }
        void DrawNoiseMaskOverlay(){
            if(!started||state==null||panel.HasValue)return;
            int item=state.noiseWornItem;float wear=CurrentNoiseWear(false);if(!NoiseProps.Wearable(item)||wear<.33f)return;
            var old=GUI.matrix;var c=new Color(.74f,.85f,.82f,.42f);
            void Line(float x,float y,float len,float angle){GUIUtility.RotateAroundPivot(angle,new Vector2(x,y));Fill(new Rect(x,y,len,1.9f),c);GUI.matrix=old;}
            Line(88,97,46,24);Line(130,116,29,-7);Line(130,116,22,57);
            if(wear>=.67f){Line(158,112,38,31);Line(1128,144,61,-33);Line(1137,139,28,21);}
        }

        static string GroundNoiseKey(DroppedItemRecord d)=>"drop/"+d.id;
        NoiseWorldRecord FindNoiseProp(string key)=>state?.noiseSceneryWear?.Find(p=>p!=null&&p.key==key);
        static void EnsureNoiseCells(HouseCrateRecord crate){
            if(crate.noiseContents==null||crate.noiseContents.Length!=HouseCrateSlots)Array.Resize(ref crate.noiseContents,HouseCrateSlots);
        }
        static void AddNoiseCrateLoot(HouseCrateRecord crate,string key,int seed){
            // A separate roll; pre-existing loot order and visited boxes never change.
            int roll=(int)(unchecked((uint)seed)%12u);if(roll>=5 || string.IsNullOrEmpty(key))return;
            int at=Array.IndexOf(crate.slots,0);if(at<0)return;
            crate.slots[at]=(roll<2?Supplies.FieldMask:roll==2?Supplies.Respirator:Supplies.GlassFlask)+1;crate.counts[at]=1;
        }
        void RegisterNoiseScenery(Transform parent,string crateKey,int seed){
            if(parent==null||state==null||string.IsNullOrEmpty(crateKey)||(seed&3)!=0)return;
            string key="glass/"+crateKey;if(key.Length>92)return;
            var mark=IndustrialArt.Group(parent,"Лабораторная колба",new Vector3(.32f,.647f,.08f));
            var v=mark.gameObject.AddComponent<NoiseScenery>();v.Owner=this;v.Key=key;
            v.Visual=NoiseProps.Build(art,mark,3);noiseScenery[key]=v;
            float damage=FindNoiseProp(key)?.wear??0;v.Visual.SetWear(damage);
            if(damage>=1)mark.gameObject.SetActive(false);
        }
        internal void UnregisterNoiseScenery(NoiseScenery p){if(p!=null&&p.Key!=null&&noiseScenery.TryGetValue(p.Key,out var v)&&v==p)noiseScenery.Remove(p.Key);}
        void VisitFragileNoiseTargets(Action<string,Vector3,byte> visit){
            if(visit==null||!started||state==null)return;
            foreach(var pair in noiseScenery){
                var p=pair.Value;if(p&&p.gameObject.activeInHierarchy)visit(pair.Key,p.transform.position+Vector3.up*.08f,3);
            }
            var a=state.droppedItems;if(a==null)return;
            for(int i=a.Count-1;i>=0;i--){
                if(i>=a.Count)continue;var d=a[i];if(d==null||d.id==null)continue;byte k=NoiseProps.Kind(d.item);
                if(k!=0&&d.area==DropAreaKey&&dropViews.TryGetValue(d.id,out var v)&&v&&v.gameObject.activeInHierarchy)
                    visit(GroundNoiseKey(d),v.transform.position,k);
            }
        }
        float FragileNoiseWear(string key){
            if(string.IsNullOrEmpty(key)||state==null)return 0;
            if(key.StartsWith("glass/",StringComparison.Ordinal))return FindNoiseProp(key)?.wear??0;
            if(!key.StartsWith("drop/",StringComparison.Ordinal))return 0;
            string id=key.Substring(5);var row=state.droppedItems?.Find(x=>x!=null&&x.id==id);return row?.soundCondition?.wear??0;
        }
        void ApplyFragileNoise(string key,float wear,bool broken){
            if(key==null||key.Length>92||state==null||float.IsNaN(wear)||float.IsInfinity(wear))return;
            float damage=broken?1:Mathf.Clamp01(wear);
            if(key.StartsWith("glass/",StringComparison.Ordinal)){
                var v=FindNoiseProp(key);if(v==null){
                    if(!noiseScenery.ContainsKey(key))return;
                    var a=state.noiseSceneryWear??(state.noiseSceneryWear=new List<NoiseWorldRecord>());
                    v=new NoiseWorldRecord{key=key};a.Add(v);
                }
                v.wear=Mathf.Max(v.wear,damage);
                if(noiseScenery.TryGetValue(key,out var disp)&&disp){disp.Visual.SetWear(v.wear);if(v.wear>=1)disp.gameObject.SetActive(false);}
                return;
            }
            if(!key.StartsWith("drop/",StringComparison.Ordinal))return;
            string id=key.Substring(5);var drops=state.droppedItems;var d=drops?.Find(x=>x!=null&&x.id==id);
            if(d==null||NoiseProps.Kind(d.item)==0)return;
            var cond=d.soundCondition??(d.soundCondition=new NoiseCondition());int before=NoiseStage(cond.wear);
            cond.wear=Mathf.Max(cond.wear,damage);
            if(cond.wear>=1){drops.Remove(d);RefreshDroppedItems(true);}
            else if(NoiseStage(cond.wear)>before && dropViews.TryGetValue(id,out var iv)&&iv)SetDropNoiseArt(iv,cond.wear);
        }
        static void SetDropNoiseArt(Interaction use,float wear){
            if(!use||!use.transform.parent)return;
            var a=use.transform.parent.GetComponentInChildren<SoundDamageArt>(true);if(a)a.SetWear(wear);
        }
    }
}
