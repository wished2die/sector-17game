using System;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Called only by isolated release verification. Never serializes or mutates a real player save.
        internal bool VerifyRustPackLayouts()
        {
            if(!verifying || !SaveDisk.TestMode || state==null)return false;
            var live=state;bool okay=true;
            try{
                foreach(var length in new[]{18,22,24,28}){
                    bool extended=length==22 || length==28;
                    var sample=new ExpeditionSave{pack=new int[Supplies.Id.Length],packLayout=new int[length],packBelt=new int[6],activeBeltSlot=4,backpackEquipped=extended};
                    sample.pack[0]=6;sample.pack[1]=7;sample.pack[2]=8;sample.pack[3]=9;
                    sample.packLayout[0]=1;sample.packLayout[17]=2;sample.packBelt[4]=3;
                    if(extended){sample.packLayout[length-4]=4;sample.pack[Supplies.Backpack]=1;}
                    else sample.packLayout[6]=4;
                    int[] qty=(int[])sample.pack.Clone();state=sample;
                    SyncPackSlots();var once=(int[])state.packLayout.Clone();SyncPackSlots();
                    okay&=state.packLayout.Length==(extended?28:24) && state.packBelt.Length==6 && state.activeBeltSlot==4 && state.packBelt[4]==3;
                    okay&=state.packLayout[0]==1 && state.packLayout[17]==2 && state.packLayout[extended?24:6]==4;
                    for(int i=0;i<qty.Length;i++){
                        if(qty[i]!=state.pack[i])okay=false;
                        int placements=0;
                        foreach(int id in state.packLayout)if(id==i+1)placements++;
                        foreach(int id in state.packBelt)if(id==i+1)placements++;
                        okay&=placements==((extended && i==Supplies.Backpack)||qty[i]==0?0:1);
                    }
                    for(int i=0;i<once.Length;i++)okay&=once[i]==state.packLayout[i];
                }
                return okay;
            }finally{state=live;SyncPackSlots();}
        }
    }
}