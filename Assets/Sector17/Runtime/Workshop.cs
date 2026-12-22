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
            return result;
        }

        void RestoreLocker()
        {
            int required=Supplies.Id.Length*5;
            if(state.storage?.Length==required) return;
            state.storage=new int[required];
            for(int i=0;i<state.locker.Length;i++) state.storage[Supplies.Id.Length*i+7]=state.locker[i];
        }

        void Transfer(int id,bool deposit)
        {
            int index=lockerSlot*Supplies.Id.Length+id;
            if(deposit){
                if(state.pack[id]<1 || state.storage[index]==int.MaxValue || !CanUnloadForStorage(id))return;
                CommitUnloadForStorage(id);
            }else if(state.storage[index]<1 || PackAcceptable(id)<1)return;
            int units=deposit?1:-1;
            state.pack[id]-=units;
            state.storage[index]+=units;
            if(id==Supplies.Flashlight) RefreshHeldItem();
            if(id==7) state.locker[lockerSlot]=state.storage[index];
            Sound("relay",.22f);
        }

        void LockerScreen()
        {
            for(int n=0;n<5;n++)
                if(Button(119+n*126,166,116,39,"Код  0"+(n+1),n==lockerSlot)) lockerSlot=n;
            Label(120,225,360,27,"Предмет",small);
            Label(493,225,145,27,"Рюкзак",small);
            Label(811,225,122,27,"Ячейка",small);
            lockerScroll=GUI.BeginScrollView(new Rect(119,255,1030,286),lockerScroll,new Rect(0,0,1000,45*Supplies.Id.Length));
            for(int row=0;row<Supplies.Id.Length;row++)
            {
                float y=row*45;
                int count=state.storage[lockerSlot*Supplies.Id.Length+row];
                Label(1,y+4,330,31,Supplies.Name[row]);
                Label(376,y+6,72,29,state.pack[row].ToString(),text,Moss);
                GUI.enabled=state.pack[row]>0;
                if(Button(461,y,152,38,"Положить")) Transfer(row,true);
                Label(702,y+6,76,29,count.ToString(),text,Signal);
                GUI.enabled=count>0 && PackAcceptable(row)>0;
                if(Button(802,y,164,38,"Забрать")) Transfer(row,false);
                GUI.enabled=true;
            }
            GUI.EndScrollView();
            Label(379,580,783,32,"Содержимое всех пяти ячеек сохраняется при регистрации на посту.",small);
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
