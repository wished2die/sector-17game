using UnityEngine;

namespace Sector17
{
    /// <summary>Range-local survival meters and skill economy. Never writes Expedition state.</summary>
    public sealed class PlayerSkillsSystem : MonoBehaviour
    {
        public const float Maximum=100f,RegenPerSecond=12f,RegenWait=1.5f;
        public float Health {get;private set;}=Maximum;
        public float Energy {get;private set;}=Maximum;
        public float Water {get;private set;}=Maximum;
        public float Food {get;private set;}=Maximum;
        public bool Bleeding {get;private set;}
        public bool Slowed {get;private set;}
        public float DashCooldown {get;private set;}
        public float ScannerCooldown {get;private set;}
        public float HealCooldown {get;private set;}
        public float DashRemaining {get;private set;}
        public float ScannerRemaining {get;private set;}
        public bool Scanning=>ScannerRemaining>0;
        public const float ScanRadius=35f;
        float regenBlock;
        public bool TryConsumeEnergy(float amount)
        {
            if(float.IsNaN(amount)||amount<0||Energy+1e-4f<amount)return false;
            if(amount==0)return true;
            Energy=Mathf.Max(0,Energy-amount);regenBlock=RegenWait;return true;
        }
        public bool TryDash()
        {
            if(DashCooldown>0||Health<=0||!TryConsumeEnergy(25))return false;
            DashCooldown=4;DashRemaining=.23f;return true;
        }
        public bool TryScanner()
        {
            if(ScannerCooldown>0||Health<=0||!TryConsumeEnergy(30))return false;
            ScannerCooldown=8;ScannerRemaining=5;return true;
        }
        public bool TryHeal()
        {
            if(HealCooldown>0||Health<=0||(Health>=Maximum&&!Bleeding&&!Slowed)||!TryConsumeEnergy(45))return false;
            HealCooldown=12;Health=Mathf.Min(Maximum,Health+25);Bleeding=Slowed=false;return true;
        }
        public void Hurt(float amount,bool bleed=false,bool slow=false)
        {
            if(!(amount>0)||float.IsInfinity(amount))return;
            Health=Mathf.Max(0,Health-amount);Bleeding|=bleed;Slowed|=slow;
        }
        public void RestoreNeeds(float food,float water)
        {Food=Mathf.Clamp(Food+Mathf.Max(0,food),0,100);Water=Mathf.Clamp(Water+Mathf.Max(0,water),0,100);}
        public void Step(float dt,bool nearLitFire,bool exerting)
        {
            if(!(dt>0)||float.IsInfinity(dt))return;
            float priorWait=regenBlock;
            regenBlock=Mathf.Max(0,regenBlock-dt);
            DashCooldown=Mathf.Max(0,DashCooldown-dt);ScannerCooldown=Mathf.Max(0,ScannerCooldown-dt);
            HealCooldown=Mathf.Max(0,HealCooldown-dt);DashRemaining=Mathf.Max(0,DashRemaining-dt);
            ScannerRemaining=Mathf.Max(0,ScannerRemaining-dt);
            if(Health<=0)return;
            Food=Mathf.Max(0,Food-dt*(exerting?.13f:.055f));
            Water=Mathf.Max(0,Water-dt*(exerting?.22f:.085f));
            if(Bleeding)Health=Mathf.Max(0,Health-dt*.42f);
            if(Food<=0||Water<=0)Health=Mathf.Max(0,Health-dt*.30f);
            float seconds=Mathf.Max(0,dt-priorWait);
            float multiplier=(nearLitFire?1.5f:1f)*(Food<25||Water<25?.55f:1f);
            if(!exerting&&seconds>0)Energy=Mathf.Min(Maximum,Energy+RegenPerSecond*multiplier*seconds);
        }
    }
}