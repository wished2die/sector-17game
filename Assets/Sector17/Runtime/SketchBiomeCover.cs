using UnityEngine;
using UnityEngine.Rendering;


namespace Sector17
{
    internal sealed partial class ZoneWorld
    {


        // Evenly jittered 6 m grid remains walkable; local forest weights smoothly fill in the canopy.
        // Nonforest patches, dry rocky ridges, roads, rail, water, and built sites always keep clearings.
        void AddSketchCanopy(Transform holder,Vector3 origin,Vector2Int coordinate,bool site)
        {
            const int rows=8, hardTrees=47;
            float spacing=Size/(float)rows;
            int placed=0;
            for(int j=0;j<rows;j++)for(int i=0;i<rows;i++){
                int k=i+j*rows,ix=coordinate.x*rows+i,iz=coordinate.y*rows+j;
                float Roll(int salt)=>(WorldLayout.Hash(seed,ix,iz,salt)&0x00ffffffu)/16777216f;
                float x=(i+.34f+Roll(2357)*.32f)*spacing,z=(j+.34f+Roll(2358)*.32f)*spacing;
                float px=origin.x+x,pz=origin.z+z;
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
                if(placed>=hardTrees || chance>spread || ExcludeSketch(px,pz,2.85f))continue;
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
                var pos=new Vector3(x,Ground(px,pz),z);
                string key=TreeKey(coordinate,"canopy-v2",k);
                forageObstacles.Add(new Vector2(x,z));
                if(game.Harvested(key))continue;
                var tree=art.Woodland(holder,pos,scale,Roll(2376)*360f,variant,true);
                tree.GetComponent<FellableTree>().Key=key;
                art.CanopyDistance(tree,variant);
                placed++;
            }
            // Large slope rocks are rare, deterministic obstacles; never in a travel corridor.
            for(int i=0;i<5;i++){
                uint bits=WorldLayout.Hash(seed,coordinate.x,coordinate.y,3410+i);float x=2+(bits&1023)/1023f*44,z=2+((bits>>10)&1023)/1023f*44;
                float px=origin.x+x,pz=origin.z+z;var q=new Vector2(px,pz);float m=Sketch.Mountain(q);
                if(m<.35f||(m<.66f&&i>1)||ExcludeSketch(px,pz,4.2f))continue;
                bool clear=true;foreach(var o in forageObstacles)if((o-new Vector2(x,z)).sqrMagnitude<5.4f){clear=false;break;}if(!clear)continue;
                float s=.65f+((bits>>20)&255)/255f*1.32f;
                var rock=art.Facet(holder,"Глыба нагорья",new Vector3(x,Ground(px,pz)+.17f*s,z),new Vector3(1.56f,.91f,1.05f)*s,
                    art.Paint(i%2==0?"#716B62":"#8B8479",.68f,0,Stock.Masonry),true);
                rock.transform.localRotation=Quaternion.Euler(23+(bits%18),bits%360,11);
                forageObstacles.Add(new Vector2(x,z));
            }
        }
    }

    internal sealed partial class IndustrialArt
    {
        readonly Mesh[] canopyProxies=new Mesh[TreeVariants];
        // Six/eight-sided crown proxies hold silhouette at distance without paying for each needle spray.
        internal void CanopyDistance(GameObject stem,int variant){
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
            var lod=stem.AddComponent<LODGroup>();
            lod.SetLODs(new[]{new LOD(.177f,new Renderer[]{stem.GetComponent<Renderer>()}),new LOD(.018f,new Renderer[]{renderer})});
            lod.RecalculateBounds();
        }
    }
}
