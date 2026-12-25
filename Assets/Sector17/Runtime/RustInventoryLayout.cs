using System;

namespace Sector17
{
    /// <summary>Migrates placement only; item counts, equipment identity and active belt never change.</summary>
    internal static class RustInventoryLayout
    {
        internal const int BaseSlots=24, ExtensionSlots=4;
        internal static int[] ResizeBag(int[] old,bool equipped)
        {
            int target=BaseSlots+(equipped?ExtensionSlots:0);
            if(old!=null && old.Length==target)return old;
            var next=new int[target];if(old==null)return next;
            if(equipped && old.Length==22)
            {
                Array.Copy(old,0,next,0,18);
                Array.Copy(old,18,next,BaseSlots,ExtensionSlots);
            }
            else Array.Copy(old,next,Math.Min(old.Length,target));
            return next;
        }
    }
}