using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string CompactHudPref="s17.hud.compact.v1";
        bool? compactHudPreference,compactHudVerificationOverride;
        int compactHudFrames,classicHudFrames;
        CompactVitalReadout compactLastDraw;
        GUIStyle compactChipTitle,compactChipValue;
        static readonly Color CompactBack=new Color32(11,17,18,229);
        static readonly Color CompactEmpty=new Color32(43,50,53,255);
        static readonly Color CompactHealth=new Color32(99,183,92,255);
        static readonly Color CompactStamina=new Color32(87,167,197,255);
        static readonly Color CompactEnergy=new Color32(220,169,72,255);
        static readonly Color CompactReady=new Color32(190,219,196,255);
        static readonly Color CompactUnavailable=new Color32(188,155,100,255);

        readonly struct CompactVitalReadout
        {
            public readonly float Health,HealthMax,Stamina,StaminaMax,Energy,EnergyMax;
            public CompactVitalReadout(float hp,float hpMax,float stamina,float staminaMax,float energy,float energyMax)
            {Health=hp;HealthMax=hpMax;Stamina=stamina;StaminaMax=staminaMax;Energy=energy;EnergyMax=energyMax;}
        }
        readonly struct CompactSkillReadout
        {
            public readonly string Title,Status;
            public readonly bool Ready;
            public CompactSkillReadout(string title,string status,bool ready){Title=title;Status=status;Ready=ready;}
        }

        /// <summary>Presentation only: no inventory, movement, saved-world or network mutation.</summary>
        bool CompactHudEnabled=>compactHudVerificationOverride??(compactHudPreference??=PlayerPrefs.GetInt(CompactHudPref,0)==1);
        CompactVitalReadout ReadCompactVitals()=>new CompactVitalReadout(health,MaxHealth,stamina,MaxStamina,energy,MaxEnergy);
        bool CompactFootControls=>!driving&&!passengerRiding&&!metroRiding&&!noclipActive;
        static Rect CompactHudBounds(float right,float bottom,bool foot)
        {
            float height=foot?132f:88f;
            // Right field/weapon readout begins at bottom-111. Preserve the hotbar and interaction prompt at centre.
            return new Rect(right-324,bottom-116-height,312,height);
        }
        void DrawCompactHudSetting()
        {
            Label(122,454,300,32,"Интерфейс HUD");
            if(Button(426,448,488,42,CompactHudEnabled?"Компактный / Rust-стиль":"Классический / приборы",CompactHudEnabled))
            {
                compactHudPreference=!CompactHudEnabled;
                PlayerPrefs.SetInt(CompactHudPref,compactHudPreference.Value?1:0);
                PlayerPrefs.Save();
            }
            Label(426,494,660,28,"Только внешний вид; здоровье, выносливость и энергия не меняются.",small);
        }
        void DrawSelectedVitals(float left,float top,float right,float bottom)
        {
            if(!CompactHudEnabled){if(verifying)classicHudFrames++;VitalInstruments(left+12,top+7);return;}
            if(verifying)compactHudFrames++;
            DrawCompactVitals(right,bottom);
            // The life-threatening warnings keep the exact original wording, binding and screen location.
            if(Infected||cardiacAt>=0)
            {
                string warning = cardiacAt >= 0 ? $"Сердечная недостаточность  [{GameKeys.Label(KeyCode.M)}]" : $"Чума  ·  требуется сыворотка  [{GameKeys.Label(KeyCode.M)}]";
                ReadoutStrip(left+12+172,top+7+111,warning,Critical);
            }
        }
        void CompactHudFonts()
        {
            if(compactChipTitle!=null)return;
            compactChipTitle=new GUIStyle(visorHint){fontSize=11,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,wordWrap=false};
            compactChipValue=new GUIStyle(compactChipTitle){fontSize=11,fontStyle=FontStyle.Normal};
        }
        void DrawCompactVitals(float right,float bottom)
        {
            CompactHudFonts();
            bool foot=CompactFootControls;
            Rect card=CompactHudBounds(right,bottom,foot);
            Fill(card,CompactBack);Fill(new Rect(card.x,card.y,card.width,1),new Color(.44f,.60f,.57f,.8f));
            var data=ReadCompactVitals();compactLastDraw=data;
            CompactGauge(card.x+8,card.y+7,"Здоровье",data.Health,data.HealthMax,CompactHealth);
            CompactGauge(card.x+8,card.y+32,"Выносливость",data.Stamina,data.StaminaMax,CompactStamina);
            CompactGauge(card.x+8,card.y+57,"Энергия",data.Energy,data.EnergyMax,CompactEnergy);
            if(!foot)return; // No unavailable foot-action advice while driving/passenger/metro/noclip.
            float y=card.y+88;
            DrawCompactSkill(new Rect(card.x+7,y,98,36),ReadCompactScan());
            DrawCompactSkill(new Rect(card.x+107,y,98,36),ReadCompactDash());
            DrawCompactSkill(new Rect(card.x+207,y,98,36),ReadCompactPulse());
        }
        void CompactGauge(float x,float y,string title,float current,float maximum,Color fill)
        {
            float level=maximum>0?Mathf.Clamp01(current/maximum):0;
            var bar=new Rect(x+105,y+3,190,17);
            Label(x,y,103,23,title,gaugeTitle,Parchment);
            Fill(bar,CompactEmpty);
            if(level>0)Fill(new Rect(bar.x,bar.y,bar.width*level,bar.height),fill);
            string n=Mathf.Clamp(Mathf.CeilToInt(current),0,Mathf.Max(0,Mathf.CeilToInt(maximum)))+"/"+Mathf.Max(0,Mathf.CeilToInt(maximum));
            Label(bar.x+1,bar.y+1,bar.width-7,17,n,gaugeValue,Color.black);
            Label(bar.x,bar.y,bar.width-7,17,n,gaugeValue,Color.white);
        }
        void DrawCompactSkill(Rect r,CompactSkillReadout skill)
        {
            Color accent=skill.Ready?CompactReady:CompactUnavailable;
            Fill(r,new Color(.12f,.15f,.16f,.92f));Fill(new Rect(r.x,r.y,r.width,2),accent);
            Label(r.x+1,r.y+3,r.width-2,15,skill.Title,compactChipTitle,Parchment);
            Label(r.x+1,r.y+18,r.width-2,17,skill.Status,compactChipValue,accent);
        }
        CompactSkillReadout ReadCompactScan()
        {
            string name=$"[{GameKeys.Label(KeyCode.I)}] Сканер";
            if(scanUntil>Time.time)return new CompactSkillReadout(name,Mathf.CeilToInt(scanUntil-Time.time)+" с",true);
            int cost=ClockworkScanCost;
            return new CompactSkillReadout(name,energy>=cost?cost+" эн.":"Нужно "+cost+" эн.",energy>=cost);
        }
        CompactSkillReadout ReadCompactDash()
        {
            // Movement uses R for dash only when no firearm is held, and Alt+R when armed.
            string key=(RangedCatalog.IsWeapon(HeldSupply)?"Alt+":"")+GameKeys.Label(KeyCode.R);
            string name=$"[{key}] Рывок";
            if(Level(Perk.Dash)==0)return new CompactSkillReadout(name,"Изучить",false);
            if(Time.time<dashAt)return new CompactSkillReadout(name,Mathf.CeilToInt(dashAt-Time.time)+" с",false);
            if(!controller||!controller.isGrounded)return new CompactSkillReadout(name,"На земле",false);
            if(rollClock>0||dashClock>0)return new CompactSkillReadout(name,"Занят",false);
            int cost=28-Level(Perk.Economy)*3;
            return new CompactSkillReadout(name,stamina>=cost?cost+" вын.":"Нужно "+cost,stamina>=cost);
        }
        CompactSkillReadout ReadCompactPulse()
        {
            string name=$"[{GameKeys.Label(KeyCode.H)}] Импульс";
            if(Level(Perk.Pulse)==0)return new CompactSkillReadout(name,"Изучить",false);
            if(Time.time<pulseAt)return new CompactSkillReadout(name,Mathf.CeilToInt(pulseAt-Time.time)+" с",false);
            return new CompactSkillReadout(name,energy>=25?"25 эн.":"Нужно 25 эн.",energy>=25);
        }
    }
}