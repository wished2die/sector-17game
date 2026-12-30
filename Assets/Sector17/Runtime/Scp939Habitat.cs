using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal bool Shelter939(Vector3 p)
        {
            var delta=p-Post;
            delta.y=0;
            return delta.sqrMagnitude<70*70 || Coordinate(p)==Vector2Int.zero;
        }

        internal bool Surface939(Vector3 p)
        {
            if(Shelter939(p) || !IsSketch)return false;
            var q=new Vector2(p.x,p.z);
            var plan=UrbanPlan;
            if(plan!=null && plan.Footprint(q,1))return false;
            if(plan!=null && plan.Footprint(q,14))return true;
            float trees=Sketch.Forest(q);
            return trees>.26f && trees<.63f && (plan==null || !plan.Paved(q,1));
        }

        // Use the loaded station plan and the same indexed spans that own collision.
        // Tube elevations follow grades, so a fixed surface Y minus 31.5 is unsafe.
        internal bool Metro939(Vector3 player,int variant,out Vector3 point)
        {
            point=default;
            if(!MetroWalkable || tunnelIndex==null || !InMetroBore(player))return false;
            bool Accept(Vector3 p)
            {
                float d=(p-player).sqrMagnitude;
                return d>12*12 && d<42*42 && Mathf.Abs(p.y-player.y)<6;
            }
            foreach(var hall in activeMetroHalls)
            {
                if(!hall.Value)continue;
                var p=MetroPlatformSpawn(hall.Key)+metroSurface[hall.Key].Axis*((variant%4)*5-11);
                if(Accept(p)){point=p;return true;}
            }
            var cell=TubeCell(player);
            var nodes=Metro.Nodes;
            int skip=variant%3;
            bool found=false;
            for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
            {
                var key=cell+new Vector2Int(x,y);
                if(!tunnelBlocks.ContainsKey(key) || !tunnelIndex.TryGetValue(key,out var spans))continue;
                foreach(int i in spans)
                {
                    Vector3 dir=(nodes[i]-nodes[i-1]).normalized;
                    var p=Vector3.Lerp(nodes[i-1],nodes[i],.5f)+Vector3.Cross(dir,Vector3.up)*(variant%2==0?2.1f:-2.1f);
                    if(!Accept(p))continue;
                    point=p;found=true;
                    if(skip--==0)return true;
                }
            }
            return found;
        }
    }

    internal sealed partial class SectorGame
    {
        float checkHabitatAt, packAt;
        int site939;
        void Reset939Habitat()
        {
            checkHabitatAt=packAt=0;
            site939=0;
            biteBleed=0;
            if(acousticRoom!=null)
                foreach(var c in acousticRoom.Creatures)if(c)c.Reset939();
            noises.Clear();
            acousticRoom=null;
            acousticSession=null;
            nextSpeechNoise.Clear();
        }

        void Tick939Habitat()
        {
            if(world==null || outdoors==null || Time.time<checkHabitatAt || verifying)return;
            checkHabitatAt=Time.time+2;
            var player=PlayerPosition;
            bool metro=world.InMetroBore(player) && player.y<world.Height(player.x,player.z)-8;
            int count=0;
            var roster=outdoors.Creatures;
            for(int i=roster.Count-1;i>=0;i--)
            {
                var c=roster[i];
                if(!c || !c.Wild939 || c.Minion || c.HitPoints<=0)continue;
                if((c.Position-player).sqrMagnitude>90*90 || c.Underground939!=metro ||
                    (!c.Underground939 && world.Shelter939(c.Position)))
                {
                    roster.RemoveAt(i);
                    c.gameObject.SetActive(false);
                    Destroy(c.gameObject);
                }
                else count++;
            }
            int maxPack=metro?1:2;
            if(count>=maxPack || Time.time<packAt || noclipActive || driving || passengerRiding || metroRiding ||
               (!metro && (!TwilightSurfaceThreats || world.Shelter939(player))) || roster.Count>=60)return;
            if(!SCPRegistryManager.TryResolve(Profiles,"939",out var selection))return;
            int made=0;
            for(int i=0;i<18 && count+made<maxPack && roster.Count<60;i++)
            {
                Vector3 p;
                int variant=++site939;
                if(metro)
                {
                    if(!world.Metro939(player,variant,out p))break;
                }
                else
                {
                    p=player+Quaternion.Euler(0,variant*137.5f,0)*Vector3.forward*(23+variant%13);
                    if(!world.Surface939(p))continue;
                    p.y=world.Height(p.x,p.z);
                }
                if(!Physics.Raycast(p+Vector3.up*1.65f,Vector3.down,out var floor,3,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                    floor.normal.y<.8f || floor.collider is CharacterController || Mathf.Abs(floor.point.y-p.y)>.85f)continue;
                p=floor.point;
                if(world.Shelter939(p))continue;
                if(Physics.CheckCapsule(p+Vector3.up*(Scp939Config.BodyRadius+.04f),p+Vector3.up*(Scp939Config.BodyHeight-Scp939Config.BodyRadius),Scp939Config.BodyRadius,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                if(CanSee(p+Vector3.up,.65f))continue;
                bool near=false;
                foreach(var c in roster)if(c && (c.Position-p).sqrMagnitude<3*3){near=true;break;}
                if(near)continue;
                var actor=outdoors.SpawnAt(p,"939",selection.Profile);
                actor.Wild939=true;
                actor.Underground939=metro;
                made++;
            }
            packAt=Time.time+(made>0?37:4);
        }
    }
}
