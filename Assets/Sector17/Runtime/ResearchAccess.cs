using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        ResearchBlock openedBlock;
        bool OnResearchFloor=>interior!=null&&interior.AttachedLab;
        bool FieldVisible=>!Indoor||OnResearchFloor;

        void OpenResearchBlock(ResearchBlock block)
        {
            if(Indoor||!block||driving||metroRiding||passengerRiding)return;
            if(openedBlock&&openedBlock!=block)openedBlock.Seal();
            openedBlock=block;
            if(block.Rooms==null){
                block.Rooms=new Interior(this,art,block.transform,Location.Laboratory,block.Key,
                    WorldLayout.TextSeed(state.seed+"/"+block.Key),anchor:ResearchBlock.Anchor);
                RestoreSpatialDrops(block.Rooms);
            }
            block.Rooms.Show(true);
            block.Access.gameObject.SetActive(false);
            Physics.SyncTransforms();
            Sound("relay",.58f);
        }

        // Old checkpoint drops were absolute positions in a shared off-map scene.
        // Migrate only records from the selected site and only at its old floor.
        void RestoreSpatialDrops(Interior destination)
        {
            if(state.droppedItems==null)return;
            foreach(var item in state.droppedItems)
            {
                if(item==null||item.area!=destination.ItemDropArea||Mathf.Abs(item.position.y+115)>6)continue;
                var p=item.position+Vector3.up*115;
                if(destination.AttachedLab){
                    if(p.z>=56){
                        p=Hv(-p.x,p.y+3*Interior.DeckRise,56-p.z);
                        item.yaw+=180;
                        item.arrowForward=Quaternion.Euler(0,180,0)*item.arrowForward;
                    }else if(p.z>0){
                        int n=Mathf.Clamp(Mathf.FloorToInt(p.z/14),0,3);
                        p+=Hv(0,n*Interior.DeckRise,-14*n);
                    }
                }
                item.position=destination.Structure.TransformPoint(p);
            }
        }

        void CrossResearchDoor(float dt)
        {
            if(!openedBlock||(!OnResearchFloor&&Indoor))return;
            var block=openedBlock;
            if(block.Fraction<1)block.Slide(dt);
            var p=block.transform.InverseTransformPoint(PlayerPosition);
            if(!Indoor){
                if(p.z<ResearchBlock.Threshold||p.z>ResearchBlock.Threshold+3.3f||
                   Mathf.Abs(p.x)>1.46f||p.y<-.65f||p.y>2.65f||block.Fraction<.4f||driving||noclipActive)return;
                previous.Add(new ReturnFrame{Location=Location.Zone,Position=PlayerPosition,Yaw=yaw});
                interior=block.Rooms;location=Location.Laboratory;
                target=holding=null;interactionTime=0;
                RefreshDroppedItems(true);
                Notice("B1  /  Этаж 01     [N] План   ·   Лестница в конце коридора");
            }else if(p.z<ResearchBlock.Threshold-.09f&&p.y<3f){
                LeaveResearchBlock();
            }
        }

        void LeaveResearchBlock()
        {
            if(!OnResearchFloor)return;
            if(previous.Count>0)previous.RemoveAt(previous.Count-1);
            location=Location.Zone;interior=null;
            target=holding=null;interactionTime=0;noticeUntil=0;
            RefreshDroppedItems(true);
        }
    }
}
