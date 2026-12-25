using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string CompactHudPref="s17.hud.compact.v1";
        bool? compactHudPreference,compactHudVerificationOverride;
        int compactHudFrames,classicHudFrames;
        CompactVitalReadout compactLastDraw;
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
        bool CompactHudEnabled=>compactHudVerificationOverride??(compactHudPreference??=PlayerPrefs.GetInt(CompactHudPref,1)==1);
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
        RustHudView rustHud;
        float rustHudRefresh;
        bool RustHudVisible()=>started && !panel.HasValue && !storePhotoMode && CompactHudEnabled;
        void RustHudAimPoint(Color tint)
        {
            var matrix=GUI.matrix;GUI.matrix=Matrix4x4.identity;
            var centre=eye.pixelRect.center;float px=Mathf.Max(2,Mathf.Round(uiScale*2));
            Fill(new Rect(Mathf.Round(centre.x-px*.5f),Mathf.Round(Screen.height-centre.y-px*.5f),px,px),tint);GUI.matrix=matrix;
        }
        string RustHudDriveLegend()
        {
            if(!drivenCar.Pickup)return DrivingReadout(); // Preserve hull/wreck and radio navigation on legacy vehicles.
            bool fleet=drivenCar.Pickup is RustVehiclePhysics;
            string exit=GameKeys.Label(fleet?KeyCode.G:KeyCode.F),receiver=GameKeys.Label(KeyCode.U);
            string radio=RadioRanges[drivenCar.Radio]>0?RadioRanges[drivenCar.Radio]+" м":"выкл";
            string recovery=fleet?"Перевернуть":"Толкнуть";
            return $"[{exit}] Выйти    [{GameKeys.Label(fleet?KeyCode.F:KeyCode.E)}] Фары    [{receiver}] Радио: {radio}    [{GameKeys.Label(KeyCode.LeftShift)}+{receiver}] Музыка    [{GameKeys.Label(KeyCode.Space)}] Тормоз    [{GameKeys.Label(KeyCode.R)}] {recovery}";
        }
        void DrawCompactVitals(float right,float bottom)
        {
            if(!rustHud)rustHud=RustHudView.Create(this,"RustHud.Expedition",true,RustHudVisible);
            var data=ReadCompactVitals();compactLastDraw=data;
            rustHud.Vital(0,data.Health,data.HealthMax);rustHud.Vital(1,data.Stamina,data.StaminaMax);rustHud.Vital(2,data.Energy,data.EnergyMax);
            var motor=driving?drivenCar.Pickup:null;
            rustHud.Drive(driving,driving?(motor?motor.SpeedKmh:Mathf.Abs(drivenCar.Speed)*3.6f):0,motor);
            rustHud.Notify(Time.unscaledTime<=noticeUntil?notice:null);rustHud.ShowSkills(CompactFootControls);
            if(!verifying && Time.unscaledTime<rustHudRefresh)return;
            rustHudRefresh=Time.unscaledTime+.08f;
            for(int i=0;i<6;i++)
            {
                int item=StockedBeltItem(i);
                Texture image=item>=0 && packIcons!=null && item<packIcons.Length?packIcons[item]:null;
                rustHud.Slot(i,i==state.activeBeltSlot,image,item>=0?Supplies.Name[item]:"",item>=0 && CanStackOnGround(item)?state.pack[item]:0);
            }
            int held=HeldSupply;rustHud.Held(held==Supplies.Workbench?(Indoor?"Верстак I · выйдите в Зону":"ЛКМ / Q · поставить    ПКМ · повернуть"):held>=0?Supplies.Name[held]:"Кулаки");
            if(CompactFootControls)
            {
                var scan=ReadCompactScan();var dash=ReadCompactDash();var pulse=ReadCompactPulse();
                rustHud.Skill(0,scan.Title,scan.Status,scan.Ready,0);
                rustHud.Skill(1,dash.Title,dash.Status,dash.Ready,(dashAt-Time.time)/Mathf.Max(.1f,1.6f-.2f*Level(Perk.Economy)));
                rustHud.Skill(2,pulse.Title,pulse.Status,pulse.Ready,(pulseAt-Time.time)/Mathf.Max(.1f,6f-.6f*Level(Perk.Frequency)));
            }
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
            if(Ring714Active)return new CompactSkillReadout(name,"блокировка",false);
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
