using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        sealed class GunVoice
        {
            internal AudioClip A,B,Load,Draw;
            internal bool Alternate;
        }

        GunVoice[] gunVoices;
        AudioSource manipulation;
        readonly AudioSource[] surfaceVoices=new AudioSource[8];
        int surfaceHead;

        void PrepareArmoury()
        {
            gunVoices=new GunVoice[RangedCatalog.All.Count];
            AudioClip Find(string id)=>clips.TryGetValue(id,out var clip)?clip:null;
            foreach(var gun in RangedCatalog.All)
            {
                gunVoices[gun.Item-RangedCatalog.FirstWeapon]=new GunVoice{
                    A=Find("fire-"+gun.Code+"-0"),B=Find("fire-"+gun.Code+"-1"),
                    Load=Find("load-"+gun.Code),Draw=Find("draw-"+gun.Code)
                };
            }
            manipulation=gameObject.AddComponent<AudioSource>();
            manipulation.playOnAwake=false;
            manipulation.spatialBlend=0;
        }

        GunVoice Voice(RangedItem spec)=>gunVoices[spec.Item-RangedCatalog.FirstWeapon];
        void HandleSound(RangedItem spec,bool draw=false)
        {
            var bank=Voice(spec);
            manipulation.Stop();
            manipulation.clip=draw?bank.Draw:bank.Load;
            manipulation.volume=draw?.73f:.69f;
            if(manipulation.clip)manipulation.Play();
        }
        void Report(RangedItem spec,float power)
        {
            var bank=Voice(spec);
            var shot=bank.Alternate?bank.B:bank.A;
            bank.Alternate=!bank.Alternate;
            if(shot)sounds.PlayOneShot(shot,(spec.Automatic||spec.Burst>1?.49f:.67f)*Mathf.Lerp(.6f,1,power));
        }
        void SurfaceSound(string id,Vector3 position,float level)
        {
            if(!clips.TryGetValue(id,out var clip)||!clip)return;
            int k=surfaceHead++%surfaceVoices.Length;
            var source=surfaceVoices[k];
            if(!source){
                source=surfaceVoices[k]=IndustrialArt.Group(transform,"Отзвук",Vector3.zero).gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;source.spatialBlend=.84f;source.dopplerLevel=0;
                source.rolloffMode=AudioRolloffMode.Logarithmic;
                source.minDistance=2;source.maxDistance=32;
            }
            source.transform.position=position;
            source.pitch=.935f+.13f*Mathf.Repeat(surfaceHead*.618034f,1);
            source.volume=level;source.clip=clip;source.Play();
        }
    }
}
