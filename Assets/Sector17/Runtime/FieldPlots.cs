using System.Collections.Generic;
using UnityEngine;
using Piece=Sector17.FieldKit.Piece;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        readonly Dictionary<Vector2Int,FieldPlot> fieldPlots=new();
        readonly struct FieldPlot
        {
            internal readonly Piece Kind;
            internal readonly Vector2 Center;
            internal readonly float Deck;
            internal readonly int Turns,Sections;
            internal FieldPlot(Piece kind,Vector2 center,float deck,int turns,int sections){
                Kind=kind;Center=center;Deck=deck;Turns=turns;Sections=sections;
            }
            internal Vector2 Local(Vector2 point){
                var delta=point-Center;
                return (Turns&1)==0?new Vector2(Mathf.Abs(delta.x),Mathf.Abs(delta.y)):
                    new Vector2(Mathf.Abs(delta.y),Mathf.Abs(delta.x));
            }
            internal bool Occupies(Vector2 p,float margin){
                var local=Local(p);
                return Kind==Piece.Mouth?local.x<6+margin&&local.y<Sections*2.5f+4+margin:
                    local.x<8+margin&&local.y<8+margin;
            }
            internal float Grade(Vector2 p,float natural){
                var at=Local(p);
                if(Kind!=Piece.Mouth){
                    // Fit the ground and the apron to the authored slab. All
                    // interpolation ends well before the tile boundary.
                    float d=Mathf.Max(at.x,at.y);
                    return Mathf.Lerp(Deck+.035f,natural,Mathf.SmoothStep(0,1,(d-7)/6));
                }
                // A through cut, with the same continuous floor under both portals.
                // The authored tunnel supplies its roof and walkable interior;
                // never leave a second terrain collider sealing either end.
                float end=Sections*2.5f;
                float cross=Mathf.SmoothStep(0,1,(at.x-1.6f)/3.4f);
                float shoulder=1-Mathf.SmoothStep(0,1,(at.y-end+3)/4);
                float bank=Deck+.025f+cross*shoulder*3.25f;
                float outside=Mathf.Max((at.x-5)/6,(at.y-end-1.8f)/6);
                return Mathf.Lerp(bank,natural,Mathf.SmoothStep(0,1,outside));
            }
        }

        bool FieldReserved(Vector2 p,float margin){
            if(WorldLayoutVersion<12||fieldPlots.Count==0)return false;
            var cell=new Vector2Int(Mathf.FloorToInt(p.x/Size),Mathf.FloorToInt(p.y/Size));
            return fieldPlots.TryGetValue(cell,out var plot)&&plot.Occupies(p,margin);
        }

        internal bool HasFieldProofCrate(Vector3 point){
            var cell=Coordinate(point);
            if(!SaveDisk.TestMode || !chunks.TryGetValue(cell,out var chunk))return false;
            string key="house-crate/field-v12/"+WorldLayout.Key(cell.x,cell.y);
            foreach(var interaction in chunk.Root.GetComponentsInChildren<Interaction>())
                if(interaction.Kind==ActionKind.HouseCrate&&interaction.Key==key)return true;
            return false;
        }

        // Test-only lookup uses the production survey and never instantiates
        // geometry or leaves an unbuilt parcel registered.
        internal bool FindFieldProof(FieldKit.Piece kind,out Vector3 center,out int turns,out int sections)
        {
            center=default;turns=sections=0;
            if(!SaveDisk.TestMode || WorldLayoutVersion<12 || FieldKit.Active==null)return false;
            var near=Coordinate(new Vector3(Sketch.PrototypeAnchor(4).x,0,Sketch.PrototypeAnchor(4).y));
            for(int radius=0;radius<=66;radius++)
            for(int z=-radius;z<=radius;z++)
            for(int x=-radius;x<=radius;x++){
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=radius)continue;
                var cell=near+new Vector2Int(x,z);
                if(WorldLayout.Hash(seed,cell.x,cell.y,92311)%17!=0)continue;
                if(!chunks.ContainsKey(cell))PrepareFieldPlot(cell,true);
                if(!fieldPlots.TryGetValue(cell,out var p))continue;
                if(!chunks.ContainsKey(cell))fieldPlots.Remove(cell);
                if(p.Kind!=kind)continue;
                center=new Vector3(p.Center.x,p.Deck,p.Center.y);turns=p.Turns;sections=p.Sections;
                return true;
            }
            return false;
        }

        void PrepareFieldPlot(Vector2Int cell,bool surveyOnly=false)
        {
            if(WorldLayoutVersion<12||!WorldBounds.ContainsCell(cell)||
                Mathf.Max(Mathf.Abs(cell.x),Mathf.Abs(cell.y))<5)return;
            uint h=WorldLayout.Hash(seed,cell.x,cell.y,92311);
            if(h%17!=0||FieldKit.Active==null||Sites.Parcel(cell)>=0||researchCells.Contains(cell)||SketchSite(cell.x,cell.y)!=SiteKind.None)return;
            // Do not change the result of an earlier ruin survey by grading its site.
            int dx=RuralDistrict(cell.x),dz=RuralDistrict(cell.y);
            uint anchor=WorldLayout.Hash(seed,dx,dz,43071);
            if(cell.x==3*dx+(int)(anchor%3)&&cell.y==3*dz+(int)((anchor>>12)%3))return;
            var center=new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size);
            float mountain=Sketch.Mountain(center);
            bool passage=mountain>.19f && ((h>>9)&3)!=0;
            int sections=passage?3+(int)((h>>11)%3):0;
            int turns=(int)((h>>14)%4);
            var kind=passage?Piece.Mouth:(Piece)((h>>17)%3);
            float deck=Height(center.x,center.y);
            if(deck<SketchRegion.WaterLevel+2 || deck>235)return;
            if(passage){
                // Follow a contour, with both approaches on the same elevation.
                float deltaX=Mathf.Abs(Height(center.x-10,center.y)-Height(center.x+10,center.y));
                float deltaZ=Mathf.Abs(Height(center.x,center.y-10)-Height(center.x,center.y+10));
                turns=(turns&2)+(deltaX<deltaZ?1:0);
            }
            var site=new FieldPlot(kind,center,deck,turns,sections);
            int extent=passage?21:15;
            if(ReservedByLargeOutpost(center,extent+13)||FactionGroundReserved(center.x,center.y,extent)||
                ReclamationReserved(center,extent)||FreightReserved(center,extent)||StorageDepotReserved(center,extent)||
                RadtownReserved(center,extent)||(MetroAvailable&&MetroEntranceReserved(center,extent)))return;
            // Four-metre probes cover the transition area as well as the footprint.
            // Avoid decisions dependent on which neighbouring chunks are resident.
            for(int z=-extent;z<=extent;z+=3)for(int x=-extent;x<=extent;x+=3){
                var p=center+new Vector2(x,z);
                Sketch.Sample(p,out float water,out float road,out float rail);
                if(water>-6||road>-5||rail>-8||RailRoadsideReserved(p,4)||SketchOccupied(p)||SketchUrbanObstacle(p,4))return;
                var at=site.Local(p);
                if(!site.Occupies(p,1))continue;
                float d=Height(p.x,p.y)-deck;
                if(Mathf.Abs(d)>(passage?4.6f:1.55f))return;
                if(passage&&at.y>=sections*2.5f&&at.x<=1.5f&&Mathf.Abs(d)>1.65f)return;
            }
            fieldPlots[cell]=site;
            if(!surveyOnly)canopyPlans.Remove(cell);
        }

        void RoadsideDetail(Transform holder,Vector2Int cell,Vector3 origin)
        {
            uint roll=WorldLayout.Hash(seed,cell.x,cell.y,92319);
            if(roll%4!=0 || cell==Vector2Int.zero || Sites.Parcel(cell)>=0 ||
                researchCells.Contains(cell)||SketchSite(cell.x,cell.y)!=SiteKind.None)return;
            var center=new Vector2(origin.x+24,origin.z+24);
            // Follow one road edge within the cell. Keep the whole prop between
            // the pavement and the first allowed tree, clear of junctions.
            for(int i=0;i<16;i++){
                int k=(i+(int)((roll>>8)&15))&15;
                var p=center+new Vector2((k%4-1.5f)*10,(k/4-1.5f)*10);
                float edge=Sketch.Road(p);
                if(edge < -7 || edge>-.2f)continue;
                var normal=new Vector2(Sketch.Road(p-Vector2.right)-Sketch.Road(p+Vector2.right),
                    Sketch.Road(p-Vector2.up)-Sketch.Road(p+Vector2.up));
                if(normal.sqrMagnitude<2.8f)continue;
                normal.Normalize();p+=normal*(edge+2.18f);
                var along=new Vector2(normal.y,-normal.x);
                var a=p-along*1.48f;var b=p+along*1.48f;
                if(ExcludeSketch(p.x,p.y,1.9f)||ExcludeSketch(a.x,a.y,1.8f)||ExcludeSketch(b.x,b.y,1.8f)||
                    Sketch.Road(p)<-2.42f||Sketch.Water(p)>-10||Sketch.Rail(p)>-10)continue;
                float y=Ground(p.x,p.y),ya=Ground(a.x,a.y),yb=Ground(b.x,b.y);
                if(Mathf.Max(Mathf.Abs(y-ya),Mathf.Abs(y-yb))>.14f)continue;
                var kit=FieldKit.Active;
                if(kit==null)return;
                float yaw=Mathf.Atan2(normal.x,normal.y)*Mathf.Rad2Deg;
                var pos=new Vector3(p.x-origin.x,Mathf.Min(y,Mathf.Min(ya,yb))-.03f,p.y-origin.z);
                if(kit.UtilityPole && (roll&8)!=0){
                    var pole=Object.Instantiate(kit.UtilityPole,holder,false);
                    pole.transform.SetLocalPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
                }else kit.Place(holder,(roll&16)==0?Piece.Barrier:Piece.Fence,pos,yaw);
                forageObstacles.Add(new Vector2(pos.x,pos.z));
                return;
            }
        }

        void PopulateFieldPlot(Transform holder,Vector2Int cell,Vector3 origin)
        {
            if(!fieldPlots.TryGetValue(cell,out var plot)){
                RoadsideDetail(holder,cell,origin);return;
            }
            if(FieldKit.Active==null)return;
            var kit=FieldKit.Active;
            var group=IndustrialArt.Group(holder,"S17 field site",new Vector3(plot.Center.x-origin.x,plot.Deck,plot.Center.y-origin.z));
            group.localRotation=Quaternion.Euler(0,90*plot.Turns,0);
            bool passage=plot.Kind==Piece.Mouth;
            if(passage){
                for(int i=0;i<plot.Sections;i++){
                    int last=plot.Sections-1;
                    // R2 subdivision rounds each open edge. Overlap the two
                    // authored sections by 8 cm to keep their rings joined.
                    float z=4.92f*(i-last*.5f);
                    kit.Place(group,i==0||i==last?Piece.Mouth:Piece.Tunnel,new Vector3(0,0,z),i==0?180:0);
                }
            }else{
                kit.Place(group,plot.Kind,Vector3.zero,0);
                for(int side=-1;side<=1;side+=2)
                    for(int i=-1;i<=1;i++)kit.Place(group,Piece.Fence,new Vector3(side*6,0,i*2.9f),90);
                kit.Place(group,Piece.Barrier,new Vector3(-3.85f,0,5.4f),0);
            }
            // Off the walking axis. Reuse the normal persistent crate registry.
            var crate=kit.Place(group,Piece.Crate,passage?new Vector3(.90f,.18f,0):new Vector3(4.62f,.035f,-4.75f),passage?90:0);
            var hit=crate.GetComponentInChildren<Collider>();
            string key="house-crate/field-v12/"+WorldLayout.Key(cell.x,cell.y);
            var use=game.Attach(crate,Vector3.up*.62f,"Ящик с припасами",ActionKind.HouseCrate,key,"","",
                unchecked((int)WorldLayout.Hash(seed,cell.x,cell.y,92312)),hit);
            if(use)use.Hold=.25f;
        }
    }
}