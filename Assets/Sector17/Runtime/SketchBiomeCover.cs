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
            const int rows=8;
            int accepted=0;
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
                if(WorldLayoutVersion>=12)spread=WoodlandCover(p,spread,grove,b.x,fringe);
                if((WorldLayoutVersion>=12?accepted>=56:plan.Count>=47) || chance>spread || ResearchApproach(coordinate,x,z) || ExcludeSketch(px,pz,2.85f))continue;
                if(site && (Mathf.Abs(x-24)<13 && Mathf.Abs(z-24)<12))continue;
                float grade=Mathf.Max(Mathf.Abs(Height(px+1.5f,pz)-Height(px-1.5f,pz)),Mathf.Abs(Height(px,pz+1.5f)-Height(px,pz-1.5f)))/3f;
                if(chance>spread*(1-Mathf.SmoothStep(0,.92f,(grade-.38f)/.72f)))continue;
                accepted++;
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

        // Use the same shoulder and clearing field in the near and vista plans.
        // Road() is signed distance to the edge. ExcludeSketch still owns the verge.
        float WoodlandCover(Vector2 p,float baseline,float grove,float woods,float fringe)
        {
            float edge=-Sketch.Road(p);
            float shoulder=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(9,43,edge));
            float stand=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.64f,Mathf.Max(grove,woods)));
            float clearing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.48f,fringe));
            return Mathf.Clamp01(baseline+clearing*(.21f*stand+.25f*shoulder*(.35f+.65f*stand)));
        }

        // Keep the 8x8 legacy tree pass and all harvest IDs intact. Only newly generated
        // mainland worlds get a second, interleaved stand of younger trees. The plan is
        // shared by physical trunks and far silhouettes; it never consults Unity.Random.
        bool MainlandGroveTile(Vector2Int cell, bool site)
        {
            if (WorldLayoutVersion < 3 || site || cell == Vector2Int.zero || Sites.Parcel(cell) >= 0 || researchCells.Contains(cell)) return false;
            var center = new Vector2((cell.x + .5f) * Size, (cell.y + .5f) * Size);
            if (WorldLayoutVersion<12 && Sketch.Forest(center) < .12f && Sketch.BiomeWeights(center).x < .36f) return false;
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
                if(WorldLayoutVersion>=12)stand=WoodlandCover(p,stand,forest,b.x,Noise(p.x,p.y,.018f,322));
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
                if(WorldLayoutVersion>=12){
                    float seam=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.33f,.71f,Noise(px,pz,.016f,9243)));
                    if(i>=3 || (WorldLayout.Hash(seed,coordinate.x,coordinate.y,8754+i)&1023)/1024f>.20f+.70f*seam)continue;
                }
                bool clear=true;foreach(var o in forageObstacles)if((o-new Vector2(x,z)).sqrMagnitude<(WorldLayoutVersion>=12?13f:5.4f)){clear=false;break;}if(!clear)continue;
                float s=.65f+((bits>>20)&255)/255f*1.32f;
                var rock=art.Facet(holder,"Глыба нагорья",new Vector3(x,Ground(px,pz)+.17f*s,z),new Vector3(1.56f,.91f,1.05f)*s,
                    art.Paint(i%2==0?"#716B62":"#8B8479",.68f,0,Stock.Masonry),true);
                rock.transform.localRotation=Quaternion.Euler(23+(bits%18),bits%360,11);
                IndustrialArt.MountSurveyStone(rock);
                SeatSlopeRock(rock,origin,bits);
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
                DetailMesh silhouettes=null;
                var authored=new List<Fix14VegetationDraw.Plant>();
                var vegetation=Fix14VegetationLibrary.Ready;
                foreach(var tree in plan)
                {
                    if(game.Harvested(tree.Key))continue;
                    var p=new Vector3(tree.Position.x,Ground(tree.Position.x,tree.Position.y)-.08f,tree.Position.y);
                    string species=Fix14VegetationLibrary.TreeName(tree.Variant);
                    // Birch has no authored impostor; retain its existing cheap panorama beyond exact trunks.
                    if(vegetation&&species!=null&&species!="Birch"){
                        int id=vegetation.Id(species);
                        if(id>=0){var rec=vegetation.records[id];
                            float scale=tree.Size*art.Fix14LegacyTreeHeight(tree.Variant)/Mathf.Max(.1f,rec.levels[0].height);
                            authored.Add(new Fix14VegetationDraw.Plant{Species=species,Key=tree.Key,Root=p+Vector3.up*.025f,Scale=scale,Yaw=tree.Yaw,FarTree=true});continue;}
                    }
                    if(silhouettes==null)silhouettes=new DetailMesh();
                    IndustrialArt.AddCanopySilhouette(silhouettes,p,tree.Size,tree.Yaw,tree.Variant);
                }
                var node=IndustrialArt.Group(root,"Лес · дальние кроны",Vector3.zero).gameObject;
                var mesh=node.AddComponent<MeshFilter>();
                if(silhouettes!=null)mesh.sharedMesh=silhouettes.Finish("Лес · общий силуэт");
                var renderer=node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=art.VistaBoughs;renderer.receiveShadows=false;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                BakeFix14Vegetation(node.transform,authored);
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
            AddVistaCanopy(mesh,p,scale,yaw,variant,1);
        }
        // Bounded CPU templates. A page repeats these vertices into a single mesh; a
        // change of view never creates a renderer, material or collider for a tree.
        static readonly DetailMesh[,] vistaCrowns=new DetailMesh[TreeVariants,2];

        /// <summary>Appends a visual-only, matte crown in page space. Yaw is in
        /// degrees; both distance levels reuse the same silhouette and species palette.</summary>
        internal static void AddVistaCanopy(DetailMesh mesh,Vector3 position,float scale,float yaw,int variant,int quality)
        {
            variant=Mathf.Clamp(variant,0,TreeVariants-1);
            int level=quality<=0?0:1;
            var src=vistaCrowns[variant,level];
            if(src==null)
            {
                src=new DetailMesh(384);
                MakeVistaCrown(src,variant,level!=0);
                src.CacheFaceNormals();
                vistaCrowns[variant,level]=src;
            }
            mesh.AppendRigid(src,position,scale,yaw);
        }

        // Two irregular rings let the crown edge form sleeves and hanging branches.
        // Windward shoulder, shaded underside and offset tip are visible from above
        // as well as below; unlike crossed cards they stay solid when the camera turns.
        static void VistaLobe(DetailMesh m,Vector3 center,float rx,float rz,float up,float down,
            float lean,float phase,int sides,Color leaf,float shoulder=.67f)
        {
            var top=center+new Vector3(lean,up,.12f*rz);
            var low=center+new Vector3(-lean*.4f,-down,0);
            void Ring(int i,out Vector3 skirt,out Vector3 ridge)
            {
                // Use the identical first point at the seam (no sliver triangles).
                i%=sides;
                float a=phase+6.2831853f*i/sides;
                float rag=.91f+.10f*Mathf.Sin(3.21f*i+phase)+.055f*Mathf.Cos(5.41f*i+phase);
                var dir=new Vector3(rx*Mathf.Cos(a),0,rz*Mathf.Sin(a));
                skirt=center+dir*rag+Vector3.up*(Mathf.Sin(i*2.39f+phase)*down*.32f);
                ridge=center+dir*((.77f+.08f*Mathf.Cos(phase+i*3.1f))*rag)
                    +new Vector3(lean*.53f,(shoulder+.08f*Mathf.Sin(a*1.72f))*up,.072f*rz);
            }
            Ring(0,out var a0,out var a1);
            for(int i=1;i<=sides;i++)
            {
                Ring(i,out var b0,out var b1);
                var side=leaf*(.83f+.08f*Mathf.Sin(i*2.03f+phase));
                m.Tri(a0,b0,low,leaf*.68f);
                m.Tri(a0,a1,b0,side); m.Tri(b0,a1,b1,side);
                m.Tri(a1,top,b1,leaf*(1.025f+.07f*Mathf.Cos(i*2.18f+phase)));
                a0=b0;a1=b1;
            }
        }

        static void MakeVistaCrown(DetailMesh m,int v,bool rich)
        {
            var u=Vector3.up;
            bool fir=v<4, pine=v==PineTree,larch=v==Larch;
            bool snag=v==4||v==5||v==8,autumn=v==6||v==7;
            bool oak=v==Oak,willow=v==Willow,poplar=v==Poplar;
            float h=pine?12.4f:larch||v==Birch?10.4f:poplar?11.8f:willow?6.6f:oak?8.2f:
                fir?9.35f+.48f*v:7.45f+.21f*(v-4);
            if(v<PineTree)
            {
                var rng=new System.Random(271+v*101);
                rng.NextDouble(); // MakeTree's foliage tint draw precedes height.
                h=Mathf.Lerp(fir?8.7f:6.7f,fir?11.8f:9.2f,(float)rng.NextDouble());
            }
            var lean=new Vector3(.26f+.18f*Mathf.Sin(v*1.71f),0,.19f*Mathf.Cos(v*2.45f));
            var wood=TreeBark(v)*1.13f;
            m.Stem(u*(-.28f),u*h+lean,oak?.38f:poplar?.26f:.275f,.02f,wood,rich?4:3);

            if(snag)
            {
                for(int i=0;i<(rich?7:4);i++)
                {
                    float t=(i%4)*.115f, a=i*2.39996f+v;
                    var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var start=u*(h*(.35f+t)) + lean*(.35f+t);
                    var elbow=start+dir*(1.6f-t)+u*(.65f+.2f*i);
                    m.Stem(start,elbow,.16f-.16f*t,.065f,wood,3);
                    m.Stem(elbow,elbow+dir*.62f+u*(1.2f-t),.07f,0,wood*1.13f,3);
                }
                return;
            }

            Color leaf=fir?new Color(.239f+.011f*v,.365f+.009f*v,.301f+.009f*v):
                pine?new Color(.248f,.427f,.347f):larch?new Color(.63f,.50f,.235f):
                autumn?new Color(.59f,.344f,.176f):oak?new Color(.386f,.474f,.228f):
                willow?new Color(.423f,.49f,.273f):poplar?new Color(.385f,.503f,.247f):
                new Color(.536f,.59f,.292f);
            int sides=rich?6:4;
            if(fir||larch)
            {
                // Stagger distinct whorls, narrower at the top. Keeping two
                // common main envelopes makes LOD handoff preserve tree volume.
                float w=larch?2.15f:2.16f+.065f*v;
                var c=lean*.45f+u*(h*.415f);
                VistaLobe(m,c,w,w*.86f,h*.31f,.62f,.34f,.7f+v,sides,leaf*.92f,.27f);
                c=lean*.82f+u*(h*.678f);
                VistaLobe(m,c,w*.74f,w*.72f,h*.329f,.62f,.18f,2.1f+v,sides,leaf,.25f);
                if(rich)VistaLobe(m,lean*.57f+new Vector3(-.44f,h*.55f,.34f),
                    w*.78f,w*.82f,h*.245f,.55f,.16f,1.56f+v,5,leaf*.99f,.35f);
            }
            else if(pine)
            {
                // Scots pine: bare stem and a high, irregular flattened canopy.
                VistaLobe(m,lean+new Vector3(-.68f,h*.68f,.24f),1.96f,1.84f,h*.146f,
                    .72f,.41f,1.3f,sides,leaf*.88f);
                VistaLobe(m,lean+new Vector3(.57f,h*.83f,-.21f),1.75f,1.85f,h*.17f,
                    .59f,.04f,3.8f,sides,leaf);
                if(rich)VistaLobe(m,new Vector3(1.0f,h*.64f,.51f),1.31f,1.24f,
                    h*.135f,.58f,-.16f,2.4f,5,leaf*.93f);
            }
            else
            {
                // Broadleaf lower/upper lobes are not concentric: birch tapers
                // upward, willow hangs low, oak grows wide, poplar stays columnar.
                float w=poplar?1.12f:willow?2.83f:oak?3.05f:autumn?1.78f:1.75f;
                float lower=willow?.51f:poplar?.46f:.55f;
                VistaLobe(m,lean*.54f+new Vector3(-w*.24f,h*lower,.18f*w),
                    w*.87f,w*.84f,h*(poplar?.33f:.26f),h*(willow?.29f:poplar?.16f:.13f),
                    .21f,1.29f+v,sides,leaf*.92f);
                VistaLobe(m,lean+new Vector3(w*.18f,h*.77f,-.11f*w),
                    w*.76f,w*.71f,h*.23f,h*.15f,.14f,3.57f+v,sides,leaf);
                if(rich)VistaLobe(m,lean*.67f+new Vector3(.49f*w,h*(lower+.018f),.27f*w),
                    w*.66f,w*.61f,h*.19f,h*(willow?.24f:.12f),
                    -.19f,2.7f+v,5,leaf*.97f);
            }
        }

        readonly Mesh[] canopyProxies=new Mesh[TreeVariants];
        // Six/eight-sided crown proxies hold silhouette at distance without paying for each needle spray.
        internal void CanopyDistance(GameObject stem,int variant){
            if(stem.GetComponentInChildren<LODGroup>(true)!=null)return;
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
            var lod=CrossFade(stem);
            lod.SetLODs(new[]{new LOD(.177f,new Renderer[]{stem.GetComponent<Renderer>()}),new LOD(.018f,new Renderer[]{renderer})});
            lod.RecalculateBounds();
        }
    }
}
