using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    /// <summary>Genuine collidable range interactives. Scanner indexes only these registered objects.</summary>
    public sealed class RustRangeInteractable : MonoBehaviour
    {
        public enum Kind : byte { Vehicle,Fire,Inspect }
        public Kind Type;
        public string Title="Объект";
        public RustCarController Car;
        public Light Fire;
        public Transform Flame;
        public AudioSource FireSound;
        public RustRangeAudioProp Acoustic;
        public RustCampfire FireRig;
        public readonly static List<RustRangeInteractable> Active=new List<RustRangeInteractable>(48);
        void OnEnable(){if(!Active.Contains(this))Active.Add(this);}
        void OnDisable(){Active.Remove(this);}
        public Vector3 Marker=>transform.position+Vector3.up*(Type==Kind.Vehicle?1.65f:1f);
        public string Prompt=>Acoustic?Acoustic.Prompt:Type==Kind.Vehicle?(Car is RustVehiclePhysics ? "[E] Сесть · "+Title : "[E] Сесть в пикап"):Type==Kind.Fire?
            ((FireRig?FireRig.IsLit:Fire&&Fire.enabled)?"[E] Потушить костёр":"[E] Разжечь костёр"):"[E] Осмотреть "+Title;
        public void Interact(RustPlayerController player)
        {
            if(Acoustic){Acoustic.Interact(player);return;}
            if(Type==Kind.Vehicle){player.Vehicle.TryEnter(Car);return;}
            if(Type==Kind.Fire&&FireRig){bool lit=!FireRig.IsLit;FireRig.SetLit(lit);player.Status(lit?"Костёр разожжён":"Костёр потушен");return;}
            if(Type==Kind.Fire&&Fire)
            {
                bool lit=!Fire.enabled;Fire.enabled=lit;
                if(Flame)Flame.gameObject.SetActive(lit);
                if(FireSound){if(lit&&FireSound.clip)FireSound.Play();else FireSound.Stop();}
                player.Status(lit?"Костёр разожжён":"Костёр погашен");
                return;
            }
            player.Status("Осмотрено: "+Title);
        }
    }

}
