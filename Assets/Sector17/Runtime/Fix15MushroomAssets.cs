using UnityEngine;

namespace Sector17
{
    internal static class Fix15MushroomAssets
    {
        const string Prefix="Sector17/FIX15/Mushroom";
        static GameObject raw,cooked,cluster;
        internal static GameObject Cluster=>cluster?cluster:cluster=Resources.Load<GameObject>(Prefix+"Cluster");
        static GameObject Raw=>raw?raw:raw=Resources.Load<GameObject>(Prefix+"Raw");
        static GameObject Cooked=>cooked?cooked:cooked=Resources.Load<GameObject>(Prefix+"Cooked");
        internal static bool Ready=>Raw&&Cooked&&Cluster;
        internal static void BuildItem(Transform parent,int id)
        {
            var prefab=id==Supplies.Mushroom?Raw:Cooked;
            // Packaging must include the verified Blender assets: never fabricate a mesh.
            if(!prefab)throw new System.InvalidOperationException("FIX15 mushroom prefab missing: "+Supplies.Id[id]);
            Object.Instantiate(prefab,parent,false);
        }
    }

    internal sealed partial class ZoneWorld
    {
        // Independent, low-density deterministic foraging in existing natural terrain.
        // Old tree/stone/berry random streams are not advanced.
        internal bool NaturalMushroomPoint(Vector2Int cell,int ordinal,out Vector3 p,out uint bits)
        {
            p=default;bits=0;
            if(!IsSketch||TerrainVersion<2||ordinal<0||ordinal>1||ResearchParcel(cell)||
                (WorldBounds.Enabled(WorldLayoutVersion)&&!WorldBounds.ContainsCell(cell)))return false;
            bits=WorldLayout.Hash(seed,cell.x,cell.y,83041+ordinal);
            if((bits>>24)%100>=64)return false;
            float x=cell.x*Size+2.6f+((bits&1023)/1023f)*(Size-5.2f);
            float z=cell.y*Size+2.6f+(((bits>>10)&1023)/1023f)*(Size-5.2f);
            var q=new Vector2(x,z);
            Sketch.Sample(q,out float water,out float road,out float rail);
            if(water>-.8f||road>-1.5f||rail>-2.5f||Sketch.Forest(q)<.28f||
                SketchOccupied(q)||SketchUrbanObstacle(q,1f)||FactionGroundReserved(x,z,1.3f)||
                ReclamationReserved(q,1.3f)||FreightReserved(q,1.3f)||StorageDepotReserved(q,1.3f)||
                RadtownReserved(q,.9f)||(MetroAvailable&&MetroEntranceReserved(q,.9f)))return false;
            if(TerrainVersion>=4&&TryWildernessRuin(cell,out var site)&&
               (q-site.Center).sqrMagnitude<(site.Radius+.65f)*(site.Radius+.65f))return false;
            float y=Ground(x,z);
            if(y<SketchRegion.WaterLevel+.22f)return false;
            float dx=(Ground(x+.45f,z)-Ground(x-.45f,z))/.90f;
            float dz=(Ground(x,z+.45f)-Ground(x,z-.45f))/.90f;
            if(dx*dx+dz*dz>.65f*.65f)return false;
            p=new Vector3(x,y-.006f,z);
            return true;
        }

        void AddMushroomForage(Transform holder,Vector2Int cell)
        {
            if(!Fix15MushroomAssets.Ready)return; // Packaging check fails explicitly before release.
            for(int n=0;n<2;n++){
                if(!NaturalMushroomPoint(cell,n,out var p,out var bits))continue;
                string key="forage/"+WorldLayout.Key(cell.x,cell.y)+"/mushroom/"+n;
                if(game.Harvested(key))continue;
                var group=IndustrialArt.Group(holder,"Грибы · лесная россыпь",p-holder.position);
                group.localRotation=Quaternion.Euler(0,bits%360,0);
                Object.Instantiate(Fix15MushroomAssets.Cluster,group,false);
                var use=game.Attach(group,Vector3.up*.055f,"Подобрать: гриб",ActionKind.Gather,key,"",Supplies.Id[Supplies.Mushroom],Supplies.Mushroom);
                use.GetComponent<SphereCollider>().radius=.20f;
            }
        }
    }
}
