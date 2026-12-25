using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // V11 diagnostic only: physical civil envelope of every generated rail
        // portal/shaft/platform and every shared-space attached research floor.
        // A conservative intersection never counts as success. Detached dungeons,
        // including the V10 depot, hide the world root while they are occupied.
        readonly struct Rail084ResearchVolume
        {
            internal readonly string Name;
            internal readonly Vector3 Low, High;
            internal Rail084ResearchVolume(string name, Vector3 low, Vector3 high)
            {
                Name=name; Low=low; High=high;
            }
        }

        static bool Rail084SegmentBox(Vector3 a,Vector3 b,Vector3 lo,Vector3 hi,out float entry)
        {
            // Continuous segment/slab intersection, not a few isolated station
            // samples. Each expanded box contains the complete surface of the
            // actual mesh at every interpolated segment cross-section.
            Vector3 d=b-a; float first=0f,last=1f;
            for(int axis=0;axis<3;axis++)
            {
                float p=a[axis],v=d[axis];
                if(Mathf.Abs(v)<.00001f)
                {
                    if(p<lo[axis]||p>hi[axis]){entry=0f;return false;}
                    continue;
                }
                float t0=(lo[axis]-p)/v,t1=(hi[axis]-p)/v;
                if(t0>t1){float swap=t0;t0=t1;t1=swap;}
                first=Mathf.Max(first,t0);last=Mathf.Min(last,t1);
                if(last<first){entry=0f;return false;}
            }
            entry=first;return true;
        }

        static bool Rail084StationBox(MetroSurface station,Vector3 low,Vector3 high,
            Rail084ResearchVolume volume,float padding)
        {
            // SAT of an actual rotated station rectangular civil envelope and
            // the world-axis aligned research solid/room. The second projection
            // test uses the station axes, avoiding a large diagonal AABB.
            float y0=station.Landing+low.y,y1=station.Landing+high.y;
            if(y1+padding<volume.Low.y||y0-padding>volume.High.y)return false;
            Vector2 a=station.GroundPoint+station.Right*((low.x+high.x)*.5f)+
                station.Forward*((low.z+high.z)*.5f);
            Vector2 b=new Vector2((volume.Low.x+volume.High.x)*.5f,(volume.Low.z+volume.High.z)*.5f);
            float hx=(high.x-low.x)*.5f+padding,hz=(high.z-low.z)*.5f+padding;
            float wx=(volume.High.x-volume.Low.x)*.5f,wz=(volume.High.z-volume.Low.z)*.5f;
            Vector2 d=b-a,r=station.Right,f=station.Forward;
            if(Mathf.Abs(d.x)>hx*Mathf.Abs(r.x)+hz*Mathf.Abs(f.x)+wx||
               Mathf.Abs(d.y)>hx*Mathf.Abs(r.y)+hz*Mathf.Abs(f.y)+wz)return false;
            if(Mathf.Abs(Vector2.Dot(d,r))>hx+wx*Mathf.Abs(r.x)+wz*Mathf.Abs(r.y))return false;
            if(Mathf.Abs(Vector2.Dot(d,f))>hz+wx*Mathf.Abs(f.x)+wz*Mathf.Abs(f.y))return false;
            return true;
        }

        internal bool Rail084ResearchClearanceSurvey(int worldSeed)
        {
            var net=Metro;
            if(WorldLayoutVersion<11||net==null||!net.V11GeometryValid||
               net.Nodes.Length<2||net.OpenHall.Length!=net.Nodes.Length)return false;
            var labs=new HashSet<Vector2Int>{Sites.CellFor(SiteKind.Laboratory)};
            foreach(var cell in ResearchSites)labs.Add(cell);
            var volumes=new List<Rail084ResearchVolume>(labs.Count*40);
            int roomCount=0,corridorCount=0;
            void Add(string name,Vector3 origin,Vector3 low,Vector3 high)
                =>volumes.Add(new Rail084ResearchVolume(name,origin+low,origin+high));
            foreach(var cell in labs)
            {
                // ZoneWorld.BuildSite places the actual ResearchBlock at
                // SiteCenter. ResearchAccess populates its B1 on demand;
                // SectorGame.MoveTo anchors B2, B3 and service relative to it.
                var lab=ResearchLowerDatum(SiteCenter(cell.x,cell.y));
                string key="zone/"+WorldLayout.Key(cell.x,cell.y);
                // Entire occupied campus hull, not just the B1 surface parcel.
                // Deck(h,126,-7,161,8.35,true), offset (0,-12,-5).
                Add(key+"/B2",lab,new Vector3(-63f,-12.34f,-12f),new Vector3(63f,-3.35f,156f));
                // Deck(h,96,-3,99,7.65,false), offset (0,-23,-12).
                Add(key+"/B3",lab,new Vector3(-48f,-23.34f,-15f),new Vector3(48f,-15.05f,87f));
                // The B1 service hatch's exact key, theme and seed passed to
                // Interior.BuildDungeon. Its collision is not off-map.
                var service=lab+new Vector3(0,-38f,-5f);
                var layout=new DungeonLayout(WorldLayout.TextSeed(worldSeed+"/"+key+"/service"),0);
                for(int i=0;i<layout.Rooms.Count;i++)
                {
                    var r=layout.Rooms[i];
                    // Walls extend .095m and roof to 3.36. Include trim beyond that.
                    Add(key+"/service/room"+i,service+r.Position,
                        new Vector3(-r.HalfWidth-.17f,-.32f,-r.HalfDepth-.17f),
                        new Vector3(r.HalfWidth+.17f,3.36f,r.HalfDepth+.17f));roomCount++;
                }
                for(int i=0;i<layout.Links.Count;i++)
                {
                    var link=layout.Links[i];var r=layout.Rooms[link.A];var s=layout.Rooms[link.B];
                    bool x=r.Cell.x!=s.Cell.x;Vector3 dir=(s.Position-r.Position).normalized;
                    Vector3 a=r.Position+dir*(x?r.HalfWidth:r.HalfDepth);
                    Vector3 b=s.Position-dir*(x?s.HalfWidth:s.HalfDepth);
                    // BuildDungeon's aisle width2.48, roof +.32, walls outer
                    // half width1.45; include .11 end margin on the slab/roof.
                    Vector3 edge=x?new Vector3(.12f,0,1.46f):new Vector3(1.46f,0,.12f);
                    Vector3 lo=Vector3.Min(a,b)-edge,hi=Vector3.Max(a,b)+edge;
                    lo.y=-.32f;hi.y=2.83f;
                    Add(key+"/service/corridor"+i,service,lo,hi);corridorCount++;
                }
            }

            // In BuildContinuousEntrance the stair enclosure, lift and surface
            // pavilion occupy this rotated, reinforced shaft envelope. The
            // lower concourse and long platform are separate actual civil boxes.
            int shafts=0,platforms=0,tubes=0,shaftHits=0,platformHits=0,tubeHits=0,shown=0;
            const float reserve=.15f;
            foreach(var pair in metroSurface)
            {
                var s=pair.Value;
                float floor=MetroRailCentre(s.Id).y-s.Landing+.22f;
                float top=s.StreetY-s.Landing;
                Vector3 shaftLow=new Vector3(-5.68f,floor-1.28f,-5.75f),
                    shaftHigh=new Vector3(5.68f,top+3.78f,11.67f);
                Vector3 lowerLow=new Vector3(-5.40f,floor-.86f,-4.99f),
                    lowerHigh=new Vector3(14.55f,floor+4.10f,7.40f);
                Vector3 platformLow=new Vector3(5.64f,floor-.64f,4.52f),
                    platformHigh=new Vector3(21.25f,floor+5.52f,32.97f);
                shafts++;platforms+=2;
                foreach(var volume in volumes)
                {
                    if(Rail084StationBox(s,shaftLow,shaftHigh,volume,reserve))
                    {
                        shaftHits++;
                        if(shown++<20)Debug.LogWarning($"Rail084 research clearance seed={worldSeed}: station {s.Id} shaft {s.Center:F2}, intersects reserved civil envelope {volume.Name} [{volume.Low:F2}..{volume.High:F2}]");
                    }
                    if(Rail084StationBox(s,lowerLow,lowerHigh,volume,reserve)||
                       Rail084StationBox(s,platformLow,platformHigh,volume,reserve))
                    {
                        platformHits++;
                        if(shown++<20)Debug.LogWarning($"Rail084 research clearance seed={worldSeed}: station {s.Id} lower concourse/platform {MetroRailCentre(s.Id):F2}, intersects reserved civil envelope {volume.Name} [{volume.Low:F2}..{volume.High:F2}]");
                    }
                }
            }

            var nodes=net.Nodes;
            for(int i=1;i<nodes.Length;i++)
            {
                if(net.OpenHall[i])continue; // actual full platform tested above
                Vector3 a=nodes[i-1],b=nodes[i];
                tubes++;
                foreach(var volume in volumes)
                {
                    // True hull lies inside this Minkowski-expanded AABB:
                    // ContinuousMetroTrack includes +/-3.41m across + real roof
                    // at +4.46m, with interpolated transverse vectors; even
                    // diagonal/graded mesh never extends beyond this envelope.
                    Vector3 lo=volume.Low-new Vector3(3.41f+reserve,4.46f+reserve,3.41f+reserve);
                    Vector3 hi=volume.High+new Vector3(3.41f+reserve,.42f+reserve,3.41f+reserve);
                    if(!Rail084SegmentBox(a,b,lo,hi,out float t))continue;
                    tubeHits++;
                    if(shown++<20)Debug.LogWarning($"Rail084 research clearance seed={worldSeed}: tube span {i} datum {Vector3.Lerp(a,b,t):F2} intersects reserved civil envelope {volume.Name} [{volume.Low:F2}..{volume.High:F2}]");
                }
            }
            Debug.Log($"Rail084 research clearance seed={worldSeed}: labs={labs.Count}, serviceRooms={roomCount}, serviceCorridors={corridorCount}, volumes={volumes.Count}, stationShafts={shafts}, concoursePlatforms={platforms}, fullTubeSpans={tubes}; candidates shaft={shaftHits}, platform={platformHits}, tube={tubeHits}; .15m civil reserve");
            return labs.Count>0&&roomCount>0&&corridorCount>0&&shafts==net.Stops.Length&&tubes>0&&
                shaftHits==0&&platformHits==0&&tubeHits==0;
        }
    }
}
