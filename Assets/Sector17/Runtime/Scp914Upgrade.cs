using System;
using UnityEngine;

namespace Sector17
{
    // Append-only recipe IDs; existing checkpoints with recipe914==0 retain paid legacy exchanges.
    internal sealed class ClockworkRecipe
    {
        internal readonly int Mode,Count,Tier;
        internal readonly string Name,Output;
        internal readonly string[] Input;
        internal readonly int[] Amount;
        internal readonly int Effect; // 0: existing inventory item, 1: flashlight, 2: visor scanner, 3: department credential
        internal ClockworkRecipe(int mode,string name,string output,int count,int effect,int tier,string[] input,int[] amount)
        {Mode=mode;Name=name;Output=output;Count=count;Effect=effect;Tier=tier;Input=input;Amount=amount;}
    }

    internal sealed partial class ScpInteractiveSave
    {
        internal void Normalize914()
        {
            tool914Flash=Mathf.Clamp(tool914Flash,0,2);tool914Scan=Mathf.Clamp(tool914Scan,0,2);
            foreach(var r in machines914){
                r.serial914=Mathf.Clamp(r.serial914,0,int.MaxValue-1);
                if(r.recipe914==0){r.target914=0;r.failed914=false;continue;}
                var spec=SectorGame.ClockworkRecipeAt(r.recipe914);
                // Unknown/corrupt records cannot award a different recipe's legacy result.
                if(spec==null || spec.Mode!=r.mode || (r.phase>0 && spec.Effect==3 && (r.target914<0||r.target914>=4))){
                    r.recipe914=r.phase=0;r.target914=0;r.failed914=false;
                }
                if(r.phase!=2 || r.mode!=4)r.failed914=false;
            }
        }
    }

    internal sealed partial class SectorGame
    {
        // Absolute upgrade limits; recorded per expedition's equipment profile, not a transferable item ID.
        int ClockworkFlash=>Mathf.Clamp(state?.scpInteractive?.tool914Flash??0,0,2);
        int ClockworkScanner=>Mathf.Clamp(state?.scpInteractive?.tool914Scan??0,0,2);
        float ClockworkTorchRange=>ClockworkFlash==2?36:ClockworkFlash==1?30:23;
        float ClockworkTorchReach=>ClockworkFlash==2?20:ClockworkFlash==1?16:13;
        float ClockworkTorchDrain=>ClockworkFlash==2?.65f:ClockworkFlash==1?.82f:1f;
        int ClockworkScanCost=>ClockworkScanner==2?10:ClockworkScanner==1?12:16;
        float ClockworkScanSeconds=>ClockworkScanner==2?8.5f:ClockworkScanner==1?7f:5.5f;
        float ClockworkScanRange=>ClockworkScanner==2?40:ClockworkScanner==1?32:25;

        static readonly string[] R914Names={"ROUGH / ОЧ. ГРУБО","COARSE / ГРУБО","1:1 / ОБМЕН","FINE / ТОЧНО","VERY FINE / ОЧ. ТОЧНО"};
        // The five old recipes are retained only for materials already locked in pre-update checkpoints.
        static readonly string[] R914Input={"cell","kit","food","scrap","sample"};
        static readonly string[] R914Output={"scrap","bandage","bandage","cell","soul"};
        static readonly int[] R914InCount={1,1,1,3,2},R914OutCount={3,2,1,1,1};
        static readonly ClockworkRecipe[] ClockworkRecipes={
            new ClockworkRecipe(0,"Батарея → детали","scrap",1,0,0,new[]{"cell"},new[]{1}),
            new ClockworkRecipe(1,"Аптечка → бинт","bandage",1,0,0,new[]{"kit"},new[]{1}),
            new ClockworkRecipe(2,"Рацион → бинт","bandage",1,0,0,new[]{"food"},new[]{1}),
            new ClockworkRecipe(3,"Батарея ×2","cell",2,0,0,new[]{"cell","scrap"},new[]{1,1}),
            new ClockworkRecipe(3,"Калибровка фонаря I",null,0,1,1,new[]{"cell","scrap","sample"},new[]{1,4,1}),
            new ClockworkRecipe(3,"Калибровка сканера I",null,0,2,1,new[]{"cell","scrap","sample"},new[]{2,4,1}),
            new ClockworkRecipe(3,"Перекодировать пропуск",null,0,3,1,new[]{"cell","scrap","sample"},new[]{1,4,2}),
            new ClockworkRecipe(4,"Батарея ×3","cell",3,0,0,new[]{"cell","scrap","sample"},new[]{1,1,1}),
            new ClockworkRecipe(4,"Калибровка фонаря II",null,0,1,2,new[]{"cell","scrap","sample"},new[]{2,6,2}),
            new ClockworkRecipe(4,"Калибровка сканера II",null,0,2,2,new[]{"cell","scrap","sample"},new[]{2,8,2}),
        };
        internal static ClockworkRecipe ClockworkRecipeAt(int id)=>id>0&&id<=ClockworkRecipes.Length?ClockworkRecipes[id-1]:null;
        static int FirstClockworkRecipe(int mode){for(int i=0;i<ClockworkRecipes.Length;i++)if(ClockworkRecipes[i].Mode==mode)return i+1;return 0;}
        static ClockworkRecipe LegacyClockworkRecipe(int mode)=>new ClockworkRecipe(mode,"Старый оплаченный цикл",R914Output[mode],R914OutCount[mode],0,0,new[]{R914Input[mode]},new[]{R914InCount[mode]});
        static ClockworkRecipe ClockworkCurrent(Scp914Record r)=>r.recipe914==0&&r.phase>0?LegacyClockworkRecipe(r.mode):ClockworkRecipeAt(r.recipe914==0?FirstClockworkRecipe(r.mode):r.recipe914);
        int NextClockworkClearance(){if(state?.clearance==null)return -1;bool any=false;foreach(bool available in state.clearance)any|=available;if(!any)return -1;for(int i=0;i<state.clearance.Length;i++)if(!state.clearance[i])return i;return -1;}
        bool ClockworkEffectPending(int effect,Scp914Record except)
        {
            if(effect==0)return false;
            foreach(var other in InteractiveScpState.machines914){if(other!=except&&other.phase>0&&ClockworkRecipeAt(other.recipe914)?.Effect==effect)return true;}
            return false;
        }
        bool ClockworkReady(ClockworkRecipe spec,Scp914Record record,out int target,out string reason)
        {
            target=0;reason="";
            if(spec==null||state?.pack==null){reason="Рецепт недоступен";return false;}
            if(ClockworkEffectPending(spec.Effect,record)){reason="Уже есть ожидающий цикл этого улучшения";return false;}
            if(spec.Effect==1 && (ClockworkFlash!=spec.Tier-1 || state.pack[Supplies.Flashlight]<1)){reason="Нужен фонарь в рюкзаке и предыдущая ступень";return false;}
            if(spec.Effect==2 && ClockworkScanner!=spec.Tier-1){reason="Нужна предыдущая ступень сканера";return false;}
            if(spec.Effect==3 && (target=NextClockworkClearance())<0){reason="Нужен хотя бы один допуск и свободный отдел";return false;}
            for(int i=0;i<spec.Input.Length;i++){
                int slot=Supplies.Slot(spec.Input[i]);if(slot<0||slot>=state.pack.Length||state.pack[slot]<spec.Amount[i]){reason="Недостаточно входных материалов";return false;}
            }
            return true;
        }
        static bool ClockworkRiskFailure(int seed,string key,int serial)
        {
            unchecked{uint h=(uint)seed^2166136261u;foreach(char c in key??"")h=(h^c)*16777619u;h=(h^(uint)serial)*16777619u;h^=h>>16;h*=0x7feb352du;h^=h>>15;return h%100u<25u;}
        }
        sealed class ClockworkSnapshot
        {
            readonly int[] pack,layout,belt;readonly bool[] clearance;readonly int flash,scan,phase,recipe,target,serial,mode,active;readonly bool failed;
            internal ClockworkSnapshot(ExpeditionSave s,Scp914Record r)
            {pack=(int[])s.pack.Clone();layout=s.packLayout==null?null:(int[])s.packLayout.Clone();belt=s.packBelt==null?null:(int[])s.packBelt.Clone();clearance=(bool[])s.clearance.Clone();flash=s.scpInteractive.tool914Flash;scan=s.scpInteractive.tool914Scan;phase=r.phase;recipe=r.recipe914;target=r.target914;serial=r.serial914;mode=r.mode;failed=r.failed914;active=s.activeBeltSlot;}
            internal void Restore(ExpeditionSave s,Scp914Record r)
            {s.pack=pack;s.packLayout=layout;s.packBelt=belt;s.clearance=clearance;s.scpInteractive.tool914Flash=flash;s.scpInteractive.tool914Scan=scan;r.phase=phase;r.recipe914=recipe;r.target914=target;r.serial914=serial;r.mode=mode;r.failed914=failed;s.activeBeltSlot=active;}
        }
        bool Set914Mode(Interaction use,int mode)
        {
            if(mode<0||mode>=R914Names.Length||!Valid914(use,out _,out var r,true)||r.phase!=0)return false;
            var old=new ClockworkSnapshot(state,r);r.mode=mode;r.recipe914=FirstClockworkRecipe(mode);
            if(SaveInteractiveScp())return true;old.Restore(state,r);return false;
        }
        bool Set914Recipe(Interaction use,int id)
        {
            if(!Valid914(use,out _,out var r,true)||r.phase!=0||ClockworkRecipeAt(id)?.Mode!=r.mode)return false;
            int old=r.recipe914;r.recipe914=id;if(SaveInteractiveScp())return true;r.recipe914=old;return false;
        }
        bool Insert914(Interaction use)
        {
            if(!Valid914(use,out var s,out var r,true)||r.phase!=0)return false;
            var spec=ClockworkCurrent(r);
            if(!ClockworkReady(spec,r,out int target,out string reason)){Notice("SCP-914: "+reason);return false;}
            var old=new ClockworkSnapshot(state,r);
            if(r.recipe914==0)r.recipe914=FirstClockworkRecipe(r.mode);
            for(int i=0;i<spec.Input.Length;i++)if(!Spend(spec.Input[i],spec.Amount[i])){old.Restore(state,r);return false;}
            r.serial914=r.serial914==int.MaxValue-1?1:r.serial914+1;r.target914=target;r.failed914=false;r.phase=1;
            if(!SaveInteractiveScp()){old.Restore(state,r);return false;}
            SyncPackSlots();RefreshHeldItem();interior.Refresh914(s);Notice("SCP-914: вход заперт. Материалы сохранены.");return true;
        }
        bool Cancel914(Interaction use)
        {
            if(!Valid914(use,out var s,out var r,true)||r.phase!=1)return false;
            var old=new ClockworkSnapshot(state,r);var spec=ClockworkCurrent(r);
            for(int i=0;i<spec.Input.Length;i++)if(Receive(spec.Input[i],spec.Amount[i])!=spec.Amount[i]){old.Restore(state,r);Notice("Нет места для возврата всего входа.");return false;}
            r.phase=0;r.failed914=false;r.target914=0;
            if(!SaveInteractiveScp()){old.Restore(state,r);return false;}
            SyncPackSlots();RefreshHeldItem();interior.Refresh914(s);Notice("SCP-914: вход возвращён.");return true;
        }
        bool Process914(Interaction use)
        {
            if(!Valid914(use,out var s,out var r,true)||r.phase!=1)return false;
            if(relayDown||blackout>0){Notice("SCP-914: восстановите питание комплекса.");return false;}
            var old=new ClockworkSnapshot(state,r);
            r.failed914=r.recipe914>0&&r.mode==4&&ClockworkRiskFailure(state.seed,r.key,r.serial914);
            r.phase=2;if(!SaveInteractiveScp()){old.Restore(state,r);return false;}
            interior.Refresh914(s);Sound("relay",.55f);
            Notice(r.failed914?"SCP-914: нестабильный цикл. Материалы разрушены.":"SCP-914: обработка завершена. Заберите выход.");return true;
        }
        bool Collect914(Interaction use)
        {
            if(!Valid914(use,out var s,out var r,true)||r.phase!=2)return false;
            var old=new ClockworkSnapshot(state,r);var spec=ClockworkCurrent(r);
            bool failed=r.failed914;
            if(!failed){
                if(spec.Effect==0){if(!CanReceiveAll(spec.Output,spec.Count)||Receive(spec.Output,spec.Count)!=spec.Count){old.Restore(state,r);Notice("Нет места: результат остаётся в отсеке.");return false;}}
                else if(spec.Effect==1){if(state.pack[Supplies.Flashlight]<1){Notice("Для установки нужен фонарь в рюкзаке.");return false;}state.scpInteractive.tool914Flash=Mathf.Max(ClockworkFlash,spec.Tier);}
                else if(spec.Effect==2)state.scpInteractive.tool914Scan=Mathf.Max(ClockworkScanner,spec.Tier);
                else if(spec.Effect==3){
                    int grant=r.target914;
                    if(grant<0||grant>=state.clearance.Length){Notice("Сбой записи допуска.");return false;}
                    if(state.clearance[grant])grant=NextClockworkClearance();
                    if(grant<0){
                        // The ordinary archive completed all departments while processing; return the entire payment.
                        for(int i=0;i<spec.Input.Length;i++)if(Receive(spec.Input[i],spec.Amount[i])!=spec.Amount[i]){old.Restore(state,r);Notice("Освободите место для возврата входа.");return false;}
                    }else state.clearance[grant]=true;
                }
            }
            r.phase=0;r.failed914=false;r.target914=0;
            if(!SaveInteractiveScp()){old.Restore(state,r);return false;}
            SyncPackSlots();RefreshHeldItem();UpdateFlashlightPower();interior.Refresh914(s);Notice(failed?"SCP-914: неудачный цикл очищен.":"SCP-914: результат получен.");return true;
        }
        string ClockworkOutputText(ClockworkRecipe spec,int target)
        {
            if(spec.Effect==0)return Supplies.Name[Supplies.Slot(spec.Output)]+" ×"+spec.Count;
            if(spec.Effect==1)return spec.Tier==1?"Фонарь I · 30 м · расход 82%":"Фонарь II · 36 м · расход 65%";
            if(spec.Effect==2)return spec.Tier==1?"Сканер I · 32 м / 12 эн. / 7 с":"Сканер II · 40 м / 10 эн. / 8,5 с";
            return target>=0&&target<Interior.Departments.Length?"Допуск: "+Interior.Departments[target]:"Нет доступного нового отдела";
        }
        bool Draw914Panel()
        {
            if(!Valid914(machine,out _,out var stored,false))return false;
            var r=stored??new Scp914Record();var spec=ClockworkCurrent(r);if(spec==null)return false;int id=r.recipe914==0?FirstClockworkRecipe(r.mode):r.recipe914;
            var amber=new Color(.98f,.67f,.28f);var plate=new Color(.10f,.12f,.11f,.98f);
            Fill(new Rect(119,174,1033,380),plate);Fill(new Rect(119,174,1033,3),amber);
            Label(138,180,990,32,"SCP-914 / КОНТУР ОБРАБОТКИ   ·   "+(relayDown||blackout>0?"НЕТ ПИТАНИЯ":"СЕТЬ АКТИВНА"),header,amber);
            for(int i=0;i<R914Names.Length;i++){
                float x=138+i*198;
                if(Button(x,222,194,39,R914Names[i],r.mode==i)&&r.phase==0){Set914Mode(machine,i);return true;}
            }
            Label(138,273,490,26,"ПРОГРАММА / ВХОДНЫЕ МАТЕРИАЛЫ",small,Moss);
            int row=0;
            for(int i=0;i<ClockworkRecipes.Length;i++)if(ClockworkRecipes[i].Mode==r.mode){
                if(Button(138,307+row*39,478,36,ClockworkRecipes[i].Name,id==i+1)&&r.phase==0){Set914Recipe(machine,i+1);return true;}row++;
            }
            Fill(new Rect(635,273,494,257),new Color(.035f,.05f,.043f,.98f));Fill(new Rect(635,273,4,257),amber);
            int target=r.phase==0?NextClockworkClearance():r.target914;
            Label(650,280,463,28,spec.Name,text,amber);
            for(int n=0;n<spec.Input.Length;n++){
                int slot=Supplies.Slot(spec.Input[n]);int have=slot>=0&&state.pack!=null&&slot<state.pack.Length?state.pack[slot]:0;
                Label(650,313+n*24,463,24,Supplies.Name[slot]+" ×"+spec.Amount[n]+(r.phase==0?"   ["+have+"]":"   / ЗАПЕРТО"),small,r.phase==0&&have<spec.Amount[n]?Signal:Muted);
            }
            Label(650,392,463,28,r.failed914?"ВЫХОД: ЦИКЛ НЕСТАБИЛЕН":"ВЫХОД: "+ClockworkOutputText(spec,target),text,r.failed914?Signal:Moss);
            if(r.mode==4&&(r.recipe914!=0||r.phase==0))Label(650,421,463,22,"РИСК: 25% — вход утрачивается без результата",small,Signal);
            if(r.phase==0){
                if(!ClockworkReady(spec,r,out _,out var why))Label(650,447,460,26,why,small,Signal);
                if(Button(650,476,463,43,"ЗАГРУЗИТЬ ВХОД"))Insert914(machine);
            }else if(r.phase==1){
                Label(650,447,460,24,"ВХОД ЗАПЕРТ · СОХРАНЕНО",small,Moss);
                if(Button(650,476,226,43,"ЗАПУСТИТЬ"))Process914(machine);
                if(Button(885,476,228,43,"ВОЗВРАТ ВХОДА"))Cancel914(machine);
            }else{
                Label(650,447,460,24,"ВЫХОД ГОТОВ · СОХРАНЕНО",small,r.failed914?Signal:Moss);
                if(Button(650,476,463,43,r.failed914?"ОЧИСТИТЬ ОТСЕК":"ЗАБРАТЬ РЕЗУЛЬТАТ"))Collect914(machine);
            }
            return true;
        }
    }

    internal sealed partial class Interior
    {
        // Build within the original authored exhibit footprint, keeping old interaction key and site seed.
        void Build914Exhibit(Transform parent,Vector3 pos,string stable,Material accent)
        {
            var h=IndustrialArt.Group(parent,"SCP-914 | Clockworks",pos);h.localRotation=Quaternion.Euler(0,pos.x>0?90:-90,0);
            var brass=art.Paint("#93733A",.63f,0,Stock.Enamel);var worn=art.Paint("#51483D",.91f);var dark=art.Paint("#292D29",.86f);
            void B(string name,float x,float y,float z,float w,float ht,float d,Material m,bool solid=false)=>art.Box(h,name,new Vector3(x,y,z),new Vector3(w,ht,d),m,solid);
            B("Цоколь",0,.12f,.04f,2.60f,.24f,.91f,art.Beam,true);
            B("Центральный механизм",0,1.10f,.12f,.83f,1.76f,.72f,worn,true);
            B("Приборная панель",0,1.25f,-.29f,.68f,.91f,.13f,art.Metal);
            B("Табличка",0,1.76f,-.37f,.69f,.16f,.03f,accent);
            IndustrialArt.Sign(h,"SCP-914",new Vector3(0,1.76f,-.392f),.061f,Color.white);
            art.Round(h,new Vector3(0,1.41f,-.41f),new Vector3(.46f,.46f,.11f),brass);
            art.Round(h,new Vector3(0,1.41f,-.48f),new Vector3(.35f,.35f,.035f),dark);
            for(int i=0;i<5;i++){
                float a=(i*65+140)*Mathf.Deg2Rad;
                B("Индекс режима",.18f*Mathf.Cos(a),1.41f+.18f*Mathf.Sin(a),-.51f,.026f,.038f,.012f,art.Amber);
            }
            art.Pipe(h,new Vector3(0,1.41f,-.53f),new Vector3(.12f,1.52f,-.53f),.026f,art.Amber);
            B("Шкала",0,1.04f,-.39f,.38f,.07f,.045f,art.Rubber);
            for(int i=-2;i<=2;i++)B("Индикатор",i*.07f,1.04f,-.425f,.038f,.038f,.027f,i==0?art.Green:art.Amber);
            var s=h.gameObject.AddComponent<Scp914Station>();
            s.Control=game.Attach(h,new Vector3(0,1.25f,-.68f),"SCP-914: управление",ActionKind.Exhibit,stable,"914");
            foreach(int side in new[]{-1,1}){
                float x=side*.91f;Material signal=side<0?art.Amber:art.Green;
                B("Кабина · задняя плита",x,1.16f,.39f,.82f,1.89f,.11f,art.Metal,true);
                B("Кабина · край",x+side*.38f,1.16f,.02f,.10f,1.89f,.83f,art.Beam,true);
                B("Кабина · верх",x,2.06f,.02f,.88f,.16f,.86f,brass,true);
                B("Кабина · лоток",x,.77f,.04f,.70f,.14f,.73f,art.Beam,true);
                B("Кабина · дисплей",x,1.84f,-.42f,.63f,.18f,.055f,dark);
                IndustrialArt.Sign(h,side<0?"INTAKE / ВХОД":"OUTPUT / ВЫХОД",new Vector3(x,1.84f,-.455f),.037f,Color.white);
                art.Pipe(h,new Vector3(x,2.18f,.08f),new Vector3(side*.32f,2.18f,.08f),.105f,brass);
                art.Pipe(h,new Vector3(side*.32f,2.18f,.08f),new Vector3(side*.32f,1.91f,.08f),.105f,brass);
                var token=art.Facet(h,side<0?"Вход заперт":"Выход готов",new Vector3(x,.96f,-.14f),Vector3.one*.22f,signal).transform;
                var use=game.Attach(h,new Vector3(x,1.18f,-.67f),side<0?"SCP-914: вход":"SCP-914: выход",ActionKind.Exhibit,stable+(side<0?"/intake":"/output"),"914",variant:side<0?91:92);
                use.GetComponent<SphereCollider>().radius=.36f;
                if(side<0){s.Intake=use;s.InToken=token;}else{s.Output=use;s.OutToken=token;}
            }
            s.Control.GetComponent<SphereCollider>().radius=.36f;
            roster914Stations.Add(s);Refresh914(s);
        }
    }
}
