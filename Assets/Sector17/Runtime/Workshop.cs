using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static readonly string[] Drinks =
        {
            "Вода   /   восстановить выносливость",
            "Молоко   /   снять заражение и временные эффекты",
            "Мёд   /   восстановить здоровье и выносливость",
            "Свет   /   ночное зрение на 60 секунд"
        };
        Vector2 lockerScroll;

        void Drink(int index)
        {
            if (Time.time<drinkReady || !Require("scrap",2)) return;
            drinkReady=Time.time+3;
            switch(index)
            {
                case 0:
                    stamina=MaxStamina;
                    break;
                case 1:
                    infection=adrenaline=protection=invisible=boost=nightVision=0;
                    break;
                case 2:
                    if(cardiacAt<0) health=Mathf.Min(MaxHealth,health+29);
                    stamina=Mathf.Min(MaxStamina,stamina+40);
                    break;
                case 3:
                    nightVision=60;
                    break;
            }
            Sound("drip",.66f);
            Notice(Drinks[index]);
        }

        string ActiveEffects()
        {
            string result="";
            if (adrenaline>0) result+="Адреналин   "+Mathf.CeilToInt(adrenaline)+" с\n";
            if (protection>0) result+="Защита   "+Mathf.CeilToInt(protection)+" с\n";
            if (invisible>0) result+="Маскировка   "+Mathf.CeilToInt(invisible)+" с\n";
            if (nightVision>0) result+="Ночное зрение   "+Mathf.CeilToInt(nightVision)+" с\n";
            if (Sleep966Fatigue>.02f) result+="Бессонница SCP-966   "+Mathf.CeilToInt(Sleep966Fatigue*100)+"%\n";
            return result;
        }

        void RestoreLocker()
        {
            int required=Supplies.Id.Length*5;
            if(state.storage?.Length==required) return;
            state.storage=new int[required];
            for(int i=0;i<state.locker.Length;i++) state.storage[Supplies.Id.Length*i+7]=state.locker[i];
        }

        void PrepareLocker(string key)
        {
            RestoreLocker();
            EnsurePackArt();
            lockerScroll=Vector2.zero;
            lockerSlot=0;
            if(!collected.Add(key+"/drawer"))return;
            int id=Supplies.Slot("bandage");
            if(state.storage[id]<int.MaxValue)state.storage[id]++;
        }

        void Transfer(int id,bool deposit)
        {
            int index=lockerSlot*Supplies.Id.Length+id;
            if(deposit){
                if(state.pack[id]<1 || state.storage[index]==int.MaxValue || !CanUnloadForStorage(id))return;
                CommitUnloadForStorage(id);
            }else if(state.storage[index]<1 || PackAcceptable(id)<1)return;
            if(id==Supplies.Flashlight)
            {
                SyncPackSlots();
                if(deposit)
                    state.lockerLampBelt=Array.IndexOf(state.packBelt,id+1)+1;
                else
                {
                    int prior=state.lockerLampBelt-1;
                    if(prior>=0 && prior<state.packBelt.Length && state.packBelt[prior]==0)
                        state.packBelt[prior]=id+1;
                    state.lockerLampBelt=0;
                }
            }
            LockerNoiseTransfer(id,deposit);
            int units=deposit?1:-1;
            state.pack[id]-=units;
            state.storage[index]+=units;
            SyncPackSlots();
            if(id==Supplies.Flashlight) RefreshHeldItem();
            if(id==7) state.locker[lockerSlot]=state.storage[index];
            Sound("relay",.22f);
        }

        void LockerScreen()
        {
            EnsurePackArt();
            for(int n=0;n<5;n++)
                if(Button(119+n*125,163,116,38,"Секция 0"+(n+1),n==lockerSlot))
                {
                    lockerSlot=n;
                    lockerScroll=Vector2.zero;
                }
            Label(120,211,455,28,"РЮКЗАК   /   ПОЛОЖИТЬ",small,Moss);
            Label(656,211,470,28,"СЕЙФ  0"+(lockerSlot+1)+"   /   ЗАБРАТЬ",small,Signal);
            int items=Supplies.Id.Length;
            int offset=lockerSlot*items;
            int held=0,stored=0;
            for(int i=0;i<items;i++)
            {
                if(state.pack[i]>0)held++;
                if(state.storage[offset+i]>0)stored++;
            }
            int rows=Mathf.Max(4,(Mathf.Max(held,stored)+6)/7);
            lockerScroll=GUI.BeginScrollView(new Rect(119,242,1040,292),lockerScroll,new Rect(0,0,1015,rows*71));
            string hint="ЛКМ по предмету переносит одну штуку. У каждой секции свой запас.";
            int selected=-1;
            bool deposit=false;
            for(int side=0;side<2;side++)
            {
                int index=0;
                for(int k=0;k<rows*7;k++)
                {
                    var r=new Rect(side*535+(k%7)*69,k/7*71,65,66);
                    bool hot=r.Contains(Event.current.mousePosition);
                    Fill(r,hot?Moss:Edge);
                    Fill(new Rect(r.x+1,r.y+1,63,64),hot?new Color(.11f,.22f,.19f):Dark);
                    int Count(int id)=>side==0?state.pack[id]:state.storage[offset+id];
                    while(index<items && Count(index)==0)index++;
                    if(index==items)continue;
                    DrawIcon(packIcons[index],r.center-new Vector2(0,4),53,Color.white);
                    Label(r.x+4,r.y+42,59,23,"×"+Count(index),small,side==0?Moss:Signal);
                    if(hot)hint=Supplies.Name[index]+"    /    "+(side==0?"Положить в сейф":PackAcceptable(index)>0?"Забрать в рюкзак":"Нет места");
                    if(GUI.Button(r,GUIContent.none,GUIStyle.none)){selected=index;deposit=side==0;}
                    index++;
                }
            }
            GUI.EndScrollView();
            if(selected>=0)Transfer(selected,deposit);
            Label(365,569,782,46,hint,small);
        }

        bool Manufacture(int department, int a,int count,int b,string result)
        {
            if (!state.clearance[department]) { Notice("Нужен допуск «" + Interior.Departments[department]+"»"); return false; }
            if (!creativeMode && (state.pack[a]<count || state.pack[b]<1))
            {
                Notice("Требуется · " + Supplies.Name[a] + " ×" + count + "  +  " + Supplies.Name[b]);
                return false;
            }
            int released=creativeMode?0:(state.pack[a]==count?1:0)+(a!=b && state.pack[b]==1?1:0);
            if(PackAcceptable(Supplies.Slot(result),released)<1){Notice("В рюкзаке нет места для результата.");return false;}
            if (!creativeMode)
            {
                state.pack[a]-=count;
                state.pack[b]--;
            }
            Receive(result);
            Sound("relay",.34f);
            return true;
        }

        void ResearchRecipe(float y,string item,int department,int a,int count,int b,string result)
        {
            string desc=state.clearance[department] ? (creativeMode ? "без затрат" : Supplies.Name[a]+" ×"+count+" + "+Supplies.Name[b]) :
                "Допуск «"+Interior.Departments[department]+"»";
            if (Button(120,y,571,44,item+"   /   "+desc)) Manufacture(department,a,count,b,result);
        }
    }
}
