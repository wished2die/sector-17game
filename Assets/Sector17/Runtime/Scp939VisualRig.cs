using UnityEngine;

namespace Sector17
{
    internal sealed partial class Creature
    {
        // Fallback for a stripped/unavailable visual bank. IndustrialArt owns the shared
        // HDRP materials and meshes; the shell owns every joint and its renderers.
        void Build939(IndustrialArt art)
        {
            var hide=art.Paint("#70352F",.82f,0,Stock.Hide);
            var ridge=art.Paint("#362829",.71f,0,Stock.Hide);
            var tooth=art.Paint("#AE9774",.61f,0,Stock.Masonry);
            art.Facet(shell,"Грудная клетка",new Vector3(0,.77f,.09f),new Vector3(.76f,.67f,1.32f),hide,profile:art.Chest);
            art.Round(shell,new Vector3(0,.68f,-.51f),new Vector3(.55f,.5f,.83f),ridge);
            art.Round(shell,new Vector3(0,.83f,.78f),new Vector3(.54f,.48f,.71f),hide);
            art.Facet(shell,"Челюсть",new Vector3(0,.67f,.98f),new Vector3(.38f,.13f,.46f),ridge);
            for(int i=0;i<7;i++)
            {
                float z=.52f-.177f*i;
                art.Cone(shell,new Vector3(0,1.12f-i*.026f,z),new Vector3(.094f,.49f-i*.039f,.16f),ridge)
                    .localRotation=Quaternion.Euler(-32,0,0);
            }
            for(int side=-1;side<=1;side+=2)
            for(int i=0;i<5;i++)
            {
                art.Cone(shell,new Vector3(side*.157f,.75f,.87f+i*.063f),new Vector3(.048f,.14f,.048f),tooth)
                    .localRotation=Quaternion.Euler(177,0,0);
                art.Facet(shell,"Ребро",new Vector3(side*.358f,.8f,.44f-i*.169f),
                    new Vector3(.069f,.48f,.068f),ridge).transform.localRotation=Quaternion.Euler(24,0,0);
            }
            WalkLegs(art,hide,.71f,.29f,.46f,.165f,4);
        }

        void Pose939(float speed,float dt)
        {
            walkClock+=dt*speed*4;
            for(int i=0;i<limbs.Length;i++)
                limbs[i].localRotation=Quaternion.Euler(speed>0?Mathf.Sin(walkClock)*(i==0||i==3?25:-25):0,0,0);
        }
    }
}
