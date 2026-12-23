using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;


namespace Sector17
{
    internal sealed partial class ZoneWorld
    {


        readonly struct CanopyTree
        {
            internal readonly Vector2 Position;
            internal readonly float Size,Yaw;
            internal readonly int Variant;
            internal readonly string Key;
            internal CanopyTree(Vector2 p,float size,float yaw,int variant,string key)
            {Position=p;Size=size;Yaw=yaw;Variant=variant;Key=key;}
        }

        readonly Dictionary<Vector2Int,List<CanopyTree>> canopyPlans=new();
        readonly Dictionary<Vector2Int,MeshFilter> distantCanopy=new();
        readonly List<Vector2Int> expiredCanopy=new();
        Vector2Int canopyOrigin=new(int.MinValue,int.MinValue);

        List<CanopyTree> CanopyPlan(Vector2Int coordinate,bool site)
        {
            if(canopyPlans.TryGetValue(coordinate,out var plan))return plan;
            if(canopyPlans.Count>=460)canopyPlans.Clear();
            plan=new List<CanopyTree>(30);
            if(ResearchParcel(coordinate))return canopyPlans[coordinate]=plan;
            var origin=new Vector2(coordinate.x*Size,coordinate.y*Size);
            const int rows=8, hardTrees=47;
            float spacing=Size/(float)rows;
            for(int j=0;j<rows;j++)for(int i=0;i<rows;i++){
                int k=i+j*rows,ix=coordinate.x*rows+i,iz=coordinate.y*rows+j;
                float Roll(int salt)=>(WorldLayout.Hash(seed,ix,iz,salt)&0x00ffffffu)/16777216f;
                float x=(i+.34f+Roll(2357)*.32f)*spacing,z=(j+.34f+Roll(2358)*.32f)*spacing;
                float px=origin.x+x,pz=origin.y+z;
                var p=new Vector2(px,pz);var b=Sketch.BiomeWeights(p);
                float fringe=Noise(px,pz,.018f,322);
                float forest=Sketch.Forest(p);
                float grove=Mathf.SmoothStep(0,1,forest);
                float ambient=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.72f,b.x));
                float swampTrees=b.y*.22f, forestTrees=.79f*grove+.36f*(1-grove)*ambient;
                float spread=Mathf.Clamp01(forestTrees+swampTrees+b.z*.043f+b.w*.11f+(fringe-.5f)*.27f);
                // Slope only reduces spread. Reject empty cells before four height
                // evaluations, preserving the original occupied cells and tree IDs.
                float chance=Roll(2367);
                if(plan.Count>=hardTrees || chance>spread || ResearchApproach(coordinate,x,z) || ExcludeSketch(px,pz,2.85f))continue;
                if(site && (Mathf.Abs(x-24)<13 && Mathf.Abs(z-24)<12))continue;
                float grade=Mathf.Max(Mathf.Abs(Height(px+1.5f,pz)-Height(px-1.5f,pz)),Mathf.Abs(Height(px,pz+1.5f)-Height(px,pz-1.5f)))/3f;
                if(chance>spread*(1-Mathf.SmoothStep(0,.92f,(grade-.38f)/.72f)))continue;
                int variant;bool fir=Roll(2370)<Mathf.Clamp01(.16f+1.07f*b.x+.32f*forest-.38f*b.y);
                if(fir)variant=Mathf.Min(3,(int)(Roll(2371)*4));
                else variant=4+Mathf.Min(4,(int)(Roll(2371)*5));
                variant=IndustrialArt.Species(variant,b.y,forest,Roll(2372));
                float grown=Roll(2373);
                float scale=Mathf.Lerp(.67f,1.33f,grown)*(.88f+.22f*b.x);
                if(b.x>.68f && grown>.84f)scale+=.16f+.33f*Roll(2375);
                string key=TreeKey(coordinate,"canopy-v2",k);
                if(!game.Harvested(key))plan.Add(new CanopyTree(p,scale,Roll(2376)*360f,variant,key));
            }
            if (MainlandGroveTile(coordinate, site)) AppendMainlandGrove(plan, coordinate, origin);
            return canopyPlans[coordinate]=plan;
        }

        // Keep the 8x8 legacy tree pass and all harvest IDs intact. Only newly generated
        // mainland worlds get a second, interleaved stand of younger trees. The plan is
        // shared by physical trunks and far silhouettes; it never consults Unity.Random.
        bool MainlandGroveTile(Vector2Int cell, bool site)
        {
            if (WorldLayoutVersion < 3 || site || cell == Vector2Int.zero || Sites.Parcel(cell) >= 0 || researchCells.Contains(cell)) return false;
            var center = new Vector2((cell.x + .5f) * Size, (cell.y + .5f) * Size);
            if (Sketch.Forest(center) < .12f && Sketch.BiomeWeights(center).x < .36f) return false;
            // Do not fill a farmyard or camp even when its distant canopy is planned
            // before the near-field landmark exists.
            return !TryWildernessRuin(cell, out _);
        }

        static float MainlandStand(float forest, float woods, float noise)
        {
            float habitat = Mathf.Max(Mathf.InverseLerp(.16f, .74f, forest),
                                      Mathf.InverseLerp(.45f, .81f, woods));
            float pockets = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.29f, .63f, noise));
            return habitat * pockets;
        }

        void AppendMainlandGrove(List<CanopyTree> plan, Vector2Int cell, Vector2 origin)
        {
            const int side = 4, limit = 14;  // 47 mature + at most 14 younger trunks per 48 m tile.
            int accepted = 0, shift = (int)(WorldLayout.Hash(seed, cell.x, cell.y, 66341) & 15u);
            for (int n = 0; n < side * side && accepted < limit; n++)
            {
                int k = (shift + 5 * n) & 15, col = k % side, row = k / side;
                float Roll(int salt) => (WorldLayout.Hash(seed, cell.x * side + col, cell.y * side + row, salt)
                                         & 0x00ffffffu) / 16777216f;
                // The four-by-four junction lattice sits between legacy cells. Even
                // with both jitters at their extremes, trunks are >2.3 m apart.
                var p = origin + new Vector2((col + .5f) * (Size / (float)side) + (Roll(66342) - .5f) * .75f,
                                             (row + .5f) * (Size / (float)side) + (Roll(66343) - .5f) * .75f);
                float forest = Sketch.Forest(p);
                var b = Sketch.BiomeWeights(p);
                float stand = MainlandStand(forest, b.x, Noise(p.x, p.y, .025f, 924));
                if (Roll(66344) >= .97f * stand || ResearchApproach(cell,p.x-origin.x,p.y-origin.y) || ExcludeSketch(p.x, p.y, 3.6f)) continue;
                float grade = Mathf.Max(Mathf.Abs(Height(p.x + 1.5f, p.y) - Height(p.x - 1.5f, p.y)),
                                        Mathf.Abs(Height(p.x, p.y + 1.5f) - Height(p.x, p.y - 1.5f))) / 3f;
                if (grade > .60f) continue;
                accepted++; // Felling one tree must never uncap a substitute somewhere else.
                string key = TreeKey(cell, "mainland-grove", k);
                if (game.Harvested(key)) continue;
                int variant = Roll(66345) < Mathf.Clamp01(.26f + .62f * b.x + .17f * forest - .28f * b.y)
                    ? Mathf.Min(3, (int)(Roll(66346) * 4)) : 4 + Mathf.Min(4, (int)(Roll(66346) * 5));
                variant = IndustrialArt.Species(variant, b.y, forest, Roll(66347));
                plan.Add(new CanopyTree(p, Mathf.Lerp(.76f, 1.08f, Roll(66348)), 360f * Roll(66349), variant, key));
            }
        }

        void AddSketchCanopy(Transform holder,Vector3 origin,Vector2Int coordinate,bool site)
        {
            foreach(var entry in CanopyPlan(coordinate,site))
            {
                var p=entry.Position;
                forageObstacles.Add(new Vector2(p.x-origin.x,p.y-origin.z));
                if(game.Harvested(entry.Key))continue;
                var tree=art.Woodland(holder,new Vector3(p.x-origin.x,Ground(p.x,p.y)-.055f,p.y-origin.z),
                    entry.Size,entry.Yaw,entry.Variant,true);
                tree.GetComponent<FellableTree>().Key=entry.Key;
                art.CanopyDistance(tree,entry.Variant);
            }
            // Large slope rocks are rare, deterministic obstacles; never in a travel corridor.
            if(site&&ResearchParcel(coordinate))return;
            for(int i=0;i<5;i++){
                uint bits=WorldLayout.Hash(seed,coordinate.x,coordinate.y,3410+i);float x=2+(bits&1023)/1023f*44,z=2+((bits>>10)&1023)/1023f*44;
                float px=origin.x+x,pz=origin.z+z;var q=new Vector2(px,pz);float m=Sketch.Mountain(q);
                if(m<.35f||(m<.66f&&i>1)||ResearchApproach(coordinate,x,z)||ExcludeSketch(px,pz,4.2f))continue;
                bool clear=true;foreach(var o in forageObstacles)if((o-new Vector2(x,z)).sqrMagnitude<5.4f){clear=false;break;}if(!clear)continue;
                float s=.65f+((bits>>20)&255)/255f*1.32f;
                var rock=art.Facet(holder,"Глыба нагорья",new Vector3(x,Ground(px,pz)+.17f*s,z),new Vector3(1.56f,.91f,1.05f)*s,
                    art.Paint(i%2==0?"#716B62":"#8B8479",.68f,0,Stock.Masonry),true);
                rock.transform.localRotation=Quaternion.Euler(23+(bits%18),bits%360,11);
                IndustrialArt.MountSurveyStone(rock);
                forageObstacles.Add(new Vector2(x,z));
            }
        }

        void StreamDistantCanopy(Vector2Int cell,int radius)
        {
            if(TerrainVersion<2)return;
            if(canopyOrigin!=cell)
            {
                canopyOrigin=cell;
                expiredCanopy.Clear();
                foreach(var pair in distantCanopy)
                {
                    if(CanopyRing(cell,pair.Key)>radius+1){expiredCanopy.Add(pair.Key);continue;}
                    if(pair.Value)pair.Value.gameObject.SetActive(!chunks.ContainsKey(pair.Key)&&CanopyRing(cell,pair.Key)<=radius);
                }
                foreach(var key in expiredCanopy)RemoveDistantCanopy(key);
            }
            for(int ring=1;ring<=radius;ring++)
            for(int z=-ring;z<=ring;z++)
            for(int x=-ring;x<=ring;x++)
            {
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=ring)continue;
                var key=cell+new Vector2Int(x,z);
                if(chunks.ContainsKey(key))continue;
                if(distantCanopy.TryGetValue(key,out var existing))
                {
                    if(existing && !existing.gameObject.activeSelf)existing.gameObject.SetActive(true);
                    continue;
                }
                var plan=CanopyPlan(key,key==Vector2Int.zero||SketchSite(key.x,key.y)!=SiteKind.None);
                if(plan.Count==0){distantCanopy.Add(key,null);return;}
                var silhouettes=new DetailMesh();
                foreach(var tree in plan)
                {
                    if(game.Harvested(tree.Key))continue;
                    var p=new Vector3(tree.Position.x,Ground(tree.Position.x,tree.Position.y)-.08f,tree.Position.y);
                    IndustrialArt.AddCanopySilhouette(silhouettes,p,tree.Size,tree.Yaw,tree.Variant);
                }
                var node=IndustrialArt.Group(root,"Лес · дальние кроны",Vector3.zero).gameObject;
                var mesh=node.AddComponent<MeshFilter>();
                mesh.sharedMesh=silhouettes.Finish("Лес · общий силуэт");
                var renderer=node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=art.Boughs;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                distantCanopy.Add(key,mesh);
                return;
            }
        }

        static int CanopyRing(Vector2Int a,Vector2Int b)=>Mathf.Max(Mathf.Abs(a.x-b.x),Mathf.Abs(a.y-b.y));

        void RemoveDistantCanopy(Vector2Int key)
        {
            if(!distantCanopy.TryGetValue(key,out var filter))return;
            if(filter)
            {
                filter.gameObject.SetActive(false);
                Object.Destroy(filter.sharedMesh);
                Object.Destroy(filter.gameObject);
            }
            distantCanopy.Remove(key);
        }
    }

    internal sealed partial class IndustrialArt
    {
        internal static void AddCanopySilhouette(DetailMesh mesh,Vector3 p,float scale,float yaw,int variant)
        {
            bool conifer=variant<4||variant==PineTree||variant==Larch;
            float height=(conifer?9.8f:8.6f)*scale;
            Color leaf=variant==Larch?new Color(.69f,.482f,.126f):conifer?new Color(.176f,.348f,.261f):
                variant==Oak?new Color(.295f,.394f,.109f):new Color(.344f,.442f,.212f);
            var lean=Quaternion.Euler(0,yaw,0)*new Vector3(.35f,0,.13f)*scale;
            mesh.Stem(p,p+Vector3.up*height+lean,.22f*scale,.035f*scale,TreeBark(variant),5);
            for(int i=0;i<3;i++)
            {
                float t=.38f+.17f*i;
                var center=p+Vector3.up*(t*height)+lean*t;
                mesh.Stem(center,center+Vector3.up*(height*.31f),scale*(1.85f-i*.39f),
                    conifer?.08f*scale:.58f*scale,leaf*(.85f+i*.11f),6);
            }
        }
        readonly Mesh[] canopyProxies=new Mesh[TreeVariants];
        // Six/eight-sided crown proxies hold silhouette at distance without paying for each needle spray.
        internal void CanopyDistance(GameObject stem,int variant){
            if(stem.GetComponent<LODGroup>()!=null)return;
            if(canopyProxies[variant]==null)
            {
                var m=new DetailMesh();
                var bounds=stem.GetComponent<MeshFilter>().sharedMesh.bounds;
                float h=bounds.max.y;
                var wood=new Color(.245f,.189f,.16f);
                if(variant>=PineTree)
                {
                    var spine=barkAxes[variant];
                    for(int i=0;i<12;i+=2)
                        m.Stem(spine[i],spine[i+2],.269f-.021f*i,.227f-.021f*i,TreeBark(variant),5);
                    BranchCrown(m,variant,spine,true);
                }
                else m.Stem(Vector3.down*.14f,Vector3.up*h,.314f,.011f,wood,6);
                if(variant<4){
                    var leaf=new Color(.166f,.266f,.22f)*(1+variant*.05f);
                    for(int i=0;i<7;i++){
                        float t=i/7f, baseY=h*(.25f+t*.60f),wide=(2.18f-t*1.62f)*(.93f+variant*.04f);
                        var offset=new Vector3(Mathf.Cos(i*2.399f)*.17f,0,Mathf.Sin(i*2.399f)*.17f);
                        m.Stem(offset+Vector3.up*baseY,offset+Vector3.up*(baseY+h*.21f),wide,.025f,leaf*(.84f+t*.24f),8);
                    }
                }else if(variant<PineTree){
                    bool leaves=variant==6||variant==7;
                    var leaf=new Color(.50f,.235f,.10f);
                    for(int i=0;i<11;i++){
                        float t=i/11f,a=i*2.39996f;var start=Vector3.up*h*(.29f+t*.64f);
                        var end=start+new Vector3(Mathf.Cos(a),.78f,Mathf.Sin(a))*(1.9f-t*1.3f);
                        m.Stem(start,end,.091f-.055f*t,.006f,wood,5);
                        var fork=end*.76f+start*.24f+new Vector3(Mathf.Sin(a),.90f,-Mathf.Cos(a))*.60f;
                        m.Stem(Vector3.Lerp(start,end,.53f),fork,.058f,.005f,wood,4);
                        if(leaves)m.Stem(end-Vector3.up*.31f,end+Vector3.up*.63f,.73f,.02f,leaf*(.84f+t*.23f),6);
                    }
                }
                m.BendFrom(0,3.35f,barkAxes[variant][12].y+.48f-3.35f,variant==Oak?166:232);
                canopyProxies[variant]=m.Finish("Дальняя крона");
            }
            var go=Group(stem.transform,"Силуэт кроны",Vector3.zero).gameObject;
            go.AddComponent<MeshFilter>().sharedMesh=canopyProxies[variant];
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=Boughs;renderer.shadowCastingMode=ShadowCastingMode.Off;
            if(MountSurveyLOD(stem,renderer,variant))return;
            var lod=stem.AddComponent<LODGroup>();
            lod.SetLODs(new[]{new LOD(.177f,new Renderer[]{stem.GetComponent<Renderer>()}),new LOD(.018f,new Renderer[]{renderer})});
            lod.RecalculateBounds();
        }
    }
}
