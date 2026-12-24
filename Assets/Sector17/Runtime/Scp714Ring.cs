using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ScpInteractiveSave
    {
        // One physical ring is claimed once per world, regardless of inventory/drop state.
        public bool ring714Claimed;
    }

    internal static class Scp714Art
    {
        internal static void Build(IndustrialArt a,Transform t)
        {
            // Original low-poly nephrite ring, with no borrowed model/texture.
            var jade=a.Paint("#537F61",.29f,.08f,Stock.Enamel);
            var dark=a.Paint("#28513D",.33f,.03f,Stock.Enamel);
            const int segments=20; const float r=.145f;
            for(int i=0;i<segments;i++)
            {
                float angle=i*Mathf.PI*2/segments;
                var p=new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,0);
                var part=a.Box(t,"Nephrite facet",p,new Vector3(.052f,.055f,.074f),i%5==0?dark:jade);
                part.transform.localRotation=Quaternion.Euler(0,0,angle*Mathf.Rad2Deg);
            }
        }
    }

    internal sealed partial class SectorGame
    {
        // The effect lasts for the player's continuous hold; injury is reduced, not prevented.
        // Any interruption starts a new seven-second cooldown and requires another key press.
        internal const float Ring714Cooldown=7f, Ring714HeavyAfter=2f;
        bool ring714Held;
        float ring714Since,ring714Ready;
        bool Ring714Eligible=>started && state!=null && health>0 && !Frozen && Application.isFocused &&
            !LanTyping && !lanOtherTextFocus && !driving && !passengerRiding && !metroRiding && !noclipActive &&
            HeldSupply==Supplies.Scp714;
        internal bool Ring714Active=>ring714Held && Ring714Eligible && GameKeys.Held(KeyCode.E);
        internal static float Ring714MoveRule(float elapsed,bool active)=>active?(elapsed<Ring714HeavyAfter?.5f:.25f):1f;
        internal static float Ring714DamageRule(float amount,bool active)=>amount>0 && active ? 1f:amount;
        internal float Ring714MoveFactor=>Ring714MoveRule(Time.time-ring714Since,Ring714Active);
        internal float Ring714Damage(float amount)=>Ring714DamageRule(amount,Ring714Active);

        // Called before any damage or movement each frame, including menu/loss.
        void Tick714Safety()
        {
            if(!started||state==null){Reset714Session();return;}
            if(ring714Held&&!Ring714Active)Stop714();
        }
        // Called after the hotbar has processed slot changes in this frame.
        void Tick714Input()
        {
            Tick714Safety();
            if(ring714Held||!Ring714Eligible||!GameKeys.Down(KeyCode.E))return;
            if(Time.time<ring714Ready)
            {
                Notice("SCP-714 · восстановление "+Mathf.CeilToInt(ring714Ready-Time.time)+" с");
                return;
            }
            ring714Held=true;ring714Since=Time.time;
            // Dash, roll and jump momentum cannot circumvent the movement drawback.
            rollClock=dashClock=0;ResetFootMotion();
        }
        void Stop714()
        {
            if(!ring714Held)return;
            ring714Held=false;ring714Ready=Time.time+Ring714Cooldown;
            ring714Since=0;ResetFootMotion();
        }
        void Reset714Session(){ring714Held=false;ring714Since=ring714Ready=0;}

        internal bool Claim1499Ring()
        {
            var d=InteractiveScpState;
            if(d==null||d.ring714Claimed||!wearing1499||location!=Location.Anomaly1499||!InteractiveScpAuthority)return false;
            int slot=Supplies.Scp714;
            if(!CanReceiveAll("scp714",1)){Notice("SCP-714 · освободите одно место в рюкзаке");return false;}
            RangedCatalog.EnsureStorage(state);
            int old=state.pack[slot];
            var previousKnown=state.known;
            string previousLast=state.lastArchive;
            bool newMask=known.Add("1499"),newRing=known.Add("714");
            state.known=new System.Collections.Generic.List<string>(known);
            state.lastArchive="714";
            if(Receive("scp714")!=1)
            {
                if(newMask)known.Remove("1499");if(newRing)known.Remove("714");
                state.known=previousKnown;state.lastArchive=previousLast;
                return false;
            }
            d.ring714Claimed=true;
            if(!SaveInteractiveScp())
            {
                state.pack[slot]=old;d.ring714Claimed=false;
                if(newMask)known.Remove("1499");if(newRing)known.Remove("714");
                state.known=previousKnown;state.lastArchive=previousLast;
                SyncPackSlots();Notice("Не удалось сохранить награду. Попробуйте снова.");
                return false;
            }
            SyncPackSlots();Notice("SCP-714 получен. Досье 1499 и 714 открыты; кольцо → пояс → удерживать "+GameKeys.Label(KeyCode.E));
            return true;
        }

        void Draw714Hud(float left,float top)
        {
            if(HeldSupply!=Supplies.Scp714&&!Ring714Active&&Time.time>=ring714Ready)return;
            float x=left+22,y=top+97,w=280;
            Fill(new Rect(x,y,w,63),new Color(.026f,.048f,.041f,.93f));
            Fill(new Rect(x,y,4,63),Ring714Active?Moss:Signal);
            Label(x+12,y+1,w-20,22,"SCP-714  /  НЕФРИТ",visorText,Moss);
            bool active=Ring714Active,cooling=Time.time<ring714Ready;
            float elapsed=active?Mathf.Max(0,Time.time-ring714Since):0;
            float remain=Mathf.Max(0,ring714Ready-Time.time);
            string status=active?"1 HP · скорость "+(Ring714MoveFactor>.3f?"×0,5":"×0,25")+" · "+elapsed.ToString("0.0")+" с":
                cooling?"ВОССТАНОВЛЕНИЕ · "+remain.ToString("0.0")+" с":"УДЕРЖИВАТЬ ["+GameKeys.Label(KeyCode.E)+"]";
            Label(x+12,y+25,w-20,21,status,small,active?Moss:Signal);
            Meter(x+12,y+51,w-24,5,active?Mathf.Clamp01(elapsed/Ring714HeavyAfter):cooling?1-remain/Ring714Cooldown:1,active?Moss:Signal);
        }
    }
}
