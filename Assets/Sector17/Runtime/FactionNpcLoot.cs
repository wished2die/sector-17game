using System;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        readonly float[] npcObservedHp=new float[8];
        FactionWarSave npcObservedWorld;
        void ResetNpcLootObservation(FactionWarSave w)
        {
            npcObservedWorld=w;
            if(w==null){Array.Clear(npcObservedHp,0,npcObservedHp.Length);return;}
            for(int i=0;i<npcObservedHp.Length;i++)npcObservedHp[i]=w.squads[i].hp;
        }
        void ObserveNpcLoot(FactionWarSave w,bool field)
        {
            if(npcObservedWorld!=w){ResetNpcLootObservation(w);return;}
            for(int i=0;i<npcObservedHp.Length;i++)
            {
                var squad=w.squads[i];float before=npcObservedHp[i];npcObservedHp[i]=squad.hp;
                if(!FactionAuthority||!field||before<=squad.hp)continue;
                for(int member=0;member<2;member++)
                {
                    var role=FactionNpcRoles.For((int)squad.side,i,member);
                    var loot=FactionNpcRoles.Loot(role);if(loot==null)continue;
                    float threshold=FactionNpcRoles.AliveThreshold(role,member);
                    if(before<=threshold||squad.hp>threshold)continue;
                    var actor=factionActors[i*2+member];
                    if(!actor||!actor.gameObject.activeInHierarchy||!actor.HasImportedVisual||
                        Vector3.SqrMagnitude(actor.Root.position-PlayerPosition)>60*60)continue;
                    // Physical loot uses the existing serialized drops and pickup system, no hidden inventory grant.
                    if(!world.FactionStepAllowed(FlatPoint(actor.Root.position)))continue;
                    int item=Supplies.Slot(loot);if(item<0)continue;
                    state.droppedItems??=new System.Collections.Generic.List<DroppedItemRecord>();
                    if(state.droppedItems.Count+ReservedArrowDrops()>=MaximumDroppedRecords)continue;
                    var id=Guid.NewGuid().ToString("N");var floor=FactionFloor(FlatPoint(actor.Root.position))+Vector3.up*.015f;
                    state.droppedItems.Add(new DroppedItemRecord{id=id,area="",item=item,count=FactionNpcRoles.LootCount(role),position=floor,yaw=actor.Root.eulerAngles.y});
                }
            }
        }
    }
}
