using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        WorldSlotInfo[] titleWorldSlots;
        int activeWorldSlot,pendingWorldSlot,archiveWorldSlot;
        string activeWorldKey,archiveWorldKey;
        string worldSlotsStatus="";

        void OpenWorldSlots()
        {
            pendingWorldSlot=archiveWorldSlot=0;
            archiveWorldKey=null;
            worldSlotsStatus="";
            titleWorldSlots=SaveDisk.WorldSlots();
            Open(Panel.WorldSlots);
        }

        bool SelectWorldSlot(int id)
        {
            if(started || id<1 || id>SaveDisk.SlotCount)return false;
            var slot=SaveDisk.ReadSlot(id);
            if(!slot.Occupied)
            {
                pendingWorldSlot=id;
                worldSlotsStatus="";
                StartIntake();
                return true;
            }
            if(slot.State==null || string.IsNullOrEmpty(slot.Key))
            {
                titleWorldSlots=SaveDisk.WorldSlots();
                worldSlotsStatus="Сохранение недоступно. Его файлы не изменены.";
                Open(Panel.WorldSlots);
                return false;
            }
            if(QueueRustSlot(id,slot.Key))return true;
            activeWorldSlot=id;activeWorldKey=slot.Key;pendingWorldSlot=0;
            if(Begin(slot.State.seed,-1))return true;
            activeWorldSlot=0;activeWorldKey=null;
            worldSlotsStatus="Не удалось открыть выбранное сохранение.";
            titleWorldSlots=SaveDisk.WorldSlots();
            Open(Panel.WorldSlots);
            return false;
        }

        bool CreateWorldInSlot(int id,int seed)
        {
            if(started || panel!=Panel.Intake || id!=pendingWorldSlot || id<1 || id>SaveDisk.SlotCount)return false;
            var initial=FreshWorldState(seed,RandomRole());
            initial.dFace=intakeFace;initial.dSkin=intakeSkin;initial.dHair=intakeHair;
            if(!SaveDisk.CreateSlot(id,initial))
            {
                pendingWorldSlot=0;
                titleWorldSlots=SaveDisk.WorldSlots();
                worldSlotsStatus="Не удалось создать мир. Занятые слоты не перезаписываются.";
                Open(Panel.WorldSlots);
                return false;
            }
            titleWorldSlots=SaveDisk.WorldSlots();
            return SelectWorldSlot(id);
        }

        void CancelWorldIntake()
        {
            if(pendingWorldSlot>0)OpenWorldSlots();
            else Open(Panel.Main);
        }

        bool RequestWorldArchive(int id)
        {
            if(started || panel!=Panel.WorldSlots || id<1 || id>SaveDisk.SlotCount)return false;
            var slot=SaveDisk.ReadSlot(id);
            if(!slot.Occupied || string.IsNullOrEmpty(slot.Key))return false;
            archiveWorldSlot=slot.Id;archiveWorldKey=slot.Key;
            Open(Panel.WorldSlotArchive);
            return true;
        }

        bool ConfirmWorldArchive()
        {
            if(started || panel!=Panel.WorldSlotArchive || archiveWorldSlot==0 || string.IsNullOrEmpty(archiveWorldKey))return false;
            bool archived=SaveDisk.ArchiveSlot(archiveWorldSlot,archiveWorldKey);
            OpenWorldSlots();
            worldSlotsStatus=archived?"Слот освобождён. Сохранение перемещено в резерв.":"Не удалось переместить сохранение. Файлы не изменены.";
            return archived;
        }

        bool WriteCurrentCheckpoint()
        {
            if(lanGuestWorld||state==null)return false;
            CaptureContinuousCheckpoint();
            return activeWorldSlot>0?SaveDisk.WriteSlot(activeWorldSlot,activeWorldKey,state):SaveDisk.Write(state);
        }

        void DrawWorldSlots()
        {
            Frame("Миры","ЭКСПЕДИЦИИ   /   ПЯТЬ СЛОТОВ");
            var list=titleWorldSlots??(titleWorldSlots=SaveDisk.WorldSlots());
            int n=0;foreach(var slot in list)if(slot.Occupied)n++;
            Label(120,149,1025,27,"Занято "+n+" из "+SaveDisk.SlotCount+" · У каждого мира свой инвентарь и прогресс.",small,Muted);
            for(int i=0;i<list.Length;i++){
                var slot=list[i];float y=191+i*74;
                Fill(new Rect(119,y,1039,64),slot.State!=null?new Color(.12f,.18f,.15f,.97f):new Color(.078f,.105f,.09f,.95f));
                Fill(new Rect(119,y,3,64),slot.State!=null?Moss:Edge);
                Label(135,y+10,156,44,"СЛОТ  "+slot.Id.ToString("00"),header,slot.State!=null?Moss:Muted);
                if(slot.State!=null){
                    Label(300,y+4,491,27,"Экспедиция "+slot.State.seed+(slot.Imported?"   ·   ИЗ ПРЕЖНИХ":""),
                        text,Ink);
                    string date=slot.UpdatedUtc==DateTime.MinValue?"":slot.UpdatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm")+"   /   ";
                    Label(300,y+32,491,22,date+(ValidRole(slot.State.role)?"Класс "+RoleName(slot.State.role):"Регистратура"),small,Muted);
                    if(Button(815,y+10,151,43,"Продолжить",true)){SelectWorldSlot(slot.Id);return;}
                }
                else if(slot.Occupied)
                    Label(300,y+13,491,32,"Сохранение недоступно",text,Signal);
                else {
                    Label(300,y+13,491,32,"Свободный слот",text,Muted);
                    if(Button(815,y+10,316,43,"Создать мир",true)){SelectWorldSlot(slot.Id);return;}
                }
                if(slot.Occupied && !string.IsNullOrEmpty(slot.Key) && Button(977,y+10,154,43,"Освободить")){
                    RequestWorldArchive(slot.Id);return;
                }
            }
            Label(121,564,1034,29,string.IsNullOrEmpty(worldSlotsStatus)?
                "Сохраняйте прогресс у зелёного терминала. Новый мир записывается сразу после регистрации.":
                worldSlotsStatus,small,string.IsNullOrEmpty(worldSlotsStatus)?Muted:Signal);
            if(Button(119,602,180,44,"Назад"))Open(Panel.Main);
        }

        void DrawWorldSlotArchive()
        {
            Frame("Освободить слот "+archiveWorldSlot+"?","ПЕРЕНОС В РЕЗЕРВ");
            Label(120,174,1024,44,"Мир исчезнет из списка, но его сохранение не будет удалено.",text,Signal);
            Label(120,235,980,53,"Текущее сохранение и его резервная копия будут перенесены в папку архива. "
                +"После этого в слоте можно создать другой мир.",body,Ink);
            if(Button(119,338,238,46,"Отмена",true)){OpenWorldSlots();return;}
            if(Button(377,338,299,46,"Перенести и освободить"))ConfirmWorldArchive();
        }
    }
}
