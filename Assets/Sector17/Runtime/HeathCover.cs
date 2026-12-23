using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal const int UnderstoryLayer=27;
        Material coverMaterial;
        readonly Thicket thicket=new Thicket();
        Vector4[] meadowWeights;

        void SampleBiomes(Vector3 origin)
        {
            for(int j=0;j<=8;j++)for(int i=0;i<=8;i++)
            {
                var p=new Vector2(origin.x+6*i,origin.z+6*j);
                Vector4 b=Vector4.zero;
                if(TerrainVersion>=2) b=Sketch.BiomeWeights(p);
                else b[BiomeIndex(p.x,p.y)]=1;
                meadowWeights[i+9*j]=b;
            }
        }

        Vector4 Weights(float x,float z)
        {
            int i=Mathf.Min((int)(x/6),7),j=Mathf.Min((int)(z/6),7),k=i+j*9;
            float a=x/6-i,b=z/6-j;
            return Vector4.Lerp(Vector4.Lerp(meadowWeights[k],meadowWeights[k+1],a),
                Vector4.Lerp(meadowWeights[k+9],meadowWeights[k+10],a),b);
        }

        void DressNearby(bool immediate)
        {
            int budget=immediate?3:1;
            int limit=immediate?Mathf.Min(1,GrassRange):GrassRange;
            for(int ring=0;ring<=limit;ring++)
            for(int j=-ring;j<=ring;j++)for(int i=-ring;i<=ring;i++)
            {
                if(Mathf.Max(Mathf.Abs(i),Mathf.Abs(j))!=ring)continue;
                var key=current+new Vector2Int(i,j);
                if(!chunks.TryGetValue(key,out var tile) || tile.Cover!=null)continue;
                sampleOrigin=new Vector3(key.x*Size,0,key.y*Size);
                samplingTile=true;
                groundSamples=tile.Samples;
                meadowWeights=tile.Blend;
                freshMeadow=tile.Meadow;
                tile.Cover=GroundCover(sampleOrigin,tile.Root,key,tile.Site,tile.Pickups);
                samplingTile=false;
                tile.Samples=null;
                tile.Blend=null;
                tile.Meadow=null;
                if(--budget==0)return;
            }
        }

        // Extra fern/bramble patches are appended after the old vegetation is complete.
        // They share its single mesh and have no individual objects, colliders or LODs.
        void AddMainlandUnderstory(Thicket batch, Vector3 origin, Vector2Int tile, List<Vector2> pickups)
        {
            const int side = 6, limit = 20;
            int placed = 0, shift = (int)(WorldLayout.Hash(seed, tile.x, tile.y, 66501) % 36u);
            for (int n = 0; n < side * side && placed < limit; n++)
            {
                int k = (shift + 5 * n) % (side * side), col = k % side, row = k / side;
                float Roll(int salt) => (WorldLayout.Hash(seed, tile.x * side + col, tile.y * side + row, salt)
                                         & 0x00ffffffu) / 16777216f;
                float x = (col + .19f + .62f * Roll(66502)) * Size / side;
                float z = (row + .19f + .62f * Roll(66503)) * Size / side;
                var p = new Vector2(origin.x + x, origin.z + z);
                float forest = Sketch.Forest(p), woods = Weights(x,z).x;
                float stand = MainlandStand(forest, woods, Noise(p.x, p.y, .025f, 924));
                if (Roll(66504) >= stand || ExcludeSketch(p.x, p.y, 2.4f)) continue;
                int i = (int)(x / 1.5f) + (int)(z / 1.5f) * (Grid + 1);
                if (Mathf.Abs(groundSamples[i + 1].y - groundSamples[i].y) +
                    Mathf.Abs(groundSamples[i + Grid + 1].y - groundSamples[i].y) > .84f) continue;
                bool clear = true;
                var local = new Vector2(x, z);
                foreach (var obstacle in pickups)
                    if ((obstacle - local).sqrMagnitude < 3.24f) { clear = false; break; }
                if (!clear) continue;
                var foot = new Vector3(x, Ground(p.x, p.y) - .028f, z);
                float size = Mathf.Lerp(.93f, 1.54f, Roll(66505));
                if (Roll(66506) < .60f) batch.Fern(foot, size);
                else batch.Shrub(foot, size, Mathf.Clamp01(woods + .25f * forest), Roll(66507));
                placed++;
            }
        }

        void SetGrassVisibility()
        {
            foreach(var pair in chunks)
            {
                if(pair.Value.Surface)pair.Value.Surface.drawTreesAndFoliage=CanopyRing(current,pair.Key)<=GrassRange;
                if(pair.Value.Cover==null)continue;
                var plants=pair.Value.Root.Find("Ярус трав и подлеска");
                if(plants)plants.gameObject.SetActive(CanopyRing(current,pair.Key)<=GrassRange);
            }
        }

        Mesh GroundCover(Vector3 origin,Transform holder,Vector2Int tile,bool site,List<Vector2> pickups)
        {
            // One mesh and one material per tile. No GameObject, collider, shadow map or DXR
            // instance for individual blades, stones, seed heads, flowers or fallen branches.
            if(coverMaterial==null) coverMaterial=new Material(Resources.Load<Shader>("Sector17/Heath"));
            var batch=thicket;
            var fieldScan=new FieldSurveyPatch(WorldLayout.Hash(seed,tile.x,tile.y,74017));
            var surface=chunks[tile].Surface;
            var details=surface?new FieldDetails():null;
            if(surface)BeginFocusSource(tile);
            batch.Reset(WorldLayout.Hash(seed,tile.x,tile.y,50713),groundSamples);
            bool home=tile==Vector2Int.zero;
            bool lab=site&&ResearchParcel(tile),entrance=ResearchParcel(tile+Vector2Int.up);
            // Reserve just the station pavilion; distant tiles do not pay a per-blade metro lookup.
            bool nearMetro=false;
            if(MetroWalkable){
                PlanMetroSurface();
                var tileCenter=new Vector2(origin.x+Size*.5f,origin.z+Size*.5f);
                foreach(var st in metroSurface.Values){var d=st.GroundPoint-tileCenter;
                    if(Mathf.Abs(d.x)<Size*.5f+16 && Mathf.Abs(d.y)<Size*.5f+16){nearMetro=true;break;}}
            }
            bool marker=false;
            const int count=38;
            for(int j=0;j<count;j++)for(int i=0;i<count;i++)
            {
                float x=(i+.07f+.86f*batch.N())*Size/count,z=(j+.07f+.86f*batch.N())*Size/count;
                float px=origin.x+x,pz=origin.z+z;
                float dx=Mathf.Abs(x-24),dz=Mathf.Abs(z-24);
                if((lab&&((dx<13.9f&&z>9)||(dx<5.4f&&z<=9)))||(entrance&&dx<5.4f&&z>33))continue;
                if(site && ((dx<11 && dz<9.5f) || (dx<3.4f && z<24))) continue;
                float patch=Noise(px,pz,.064f,127),fleck=Noise(px,pz,.19f,164);
                float vigor=Mathf.Clamp01(1.46f*patch+.56f*fleck-.46f);
                if(batch.N()>.74f+vigor*.63f)continue;
                var w=Weights(x,z);
                int ix=(int)(x/1.5f),iz=(int)(z/1.5f),k=ix+iz*(Grid+1);
                float slope=(Mathf.Abs(groundSamples[k+1].y-groundSamples[k].y)+Mathf.Abs(groundSamples[k+Grid+1].y-groundSamples[k].y))*.67f;
                bool verge=false; float shoreWet=0;
                if(IsSketch)
                {
                    var q=new Vector2(px,pz);
                    if(nearMetro && MetroEntranceReserved(q,.60f))continue;
                    Sketch.Sample(q,out float water,out float road,out float track);
                    if(water>-.22f || road>-.48f || track>-2 || (!home && SketchOccupied(q)) ||
                        (TerrainVersion>=3 && SketchUrbanObstacle(q,.46f)) || RadtownReserved(q,.25f) || LoadedWildernessReserved(q,-.75f)) continue;
                    verge=road>-1.9f || track>-3.3f || water>-1.1f;
                    shoreWet=Mathf.InverseLerp(-5f,-.2f,water);
                }
                float y=Ground(px,pz);
                if(IsSketch && y<SketchRegion.WaterLevel+.045f)continue;
                var foot=new Vector3(x,y-.038f,z);
                bool clear=false;
                foreach(var pickup in pickups)
                    if((pickup-new Vector2(x,z)).sqrMagnitude<1.38f){clear=true;break;}
                if(clear) continue;
                float roll=batch.N();
                float size=(.48f+vigor*.88f)*(.72f+.47f*batch.N());
                if(verge) size*=.6f;
                Color leaf=Thicket.Needles*w.x+Thicket.Reeds*w.y+Thicket.Rye*w.z+Thicket.Grass*w.w;
                leaf=Color.Lerp(leaf,Thicket.Straw,Mathf.SmoothStep(0,.66f,(fleck-.47f)*3.2f));
                if(slope>.75f || roll<.046f+w.z*.06f)
                {
                    if(!verge && roll<.035f && slope<.75f)details?.Offer(foot,true);
                    if(slope<.75f || batch.N()<.31f)
                        batch.Scree(foot,(.16f+.28f*batch.N())*(verge?.56f:1),leaf);
                    continue;
                }
                if(!marker && !site && roll>.997f && !verge && slope<.16f && size>.72f)
                {
                    batch.Waymark(foot);
                    marker=true;
                    continue;
                }
                if(!verge && roll>.944f && size>.64f && slope<.43f)
                {
                    batch.Shrub(foot,size,w.x+w.y,patch);
                    continue;
                }
                if(!verge && roll>.924f && slope<.24f && vigor>.39f)
                {
                    batch.Windfall(foot,size);
                    continue;
                }
                if(roll<.126f && w.x+w.y>.32f)
                {
                    if(batch.N()<.32f) batch.Deadwood(foot,size);
                    else batch.Fern(foot,size);
                    continue;
                }
                if(w.z>.53f && fleck<.44f)continue;
                bool focusAnchor=!verge && vigor>.56f && roll<.42f && details!=null;
                if(focusAnchor)details.Offer(foot,false);
                fieldScan.Offer(i+count*j,foot,size,vigor,w.x,Mathf.Max(shoreWet,w.y*.89f),verge);
                leaf=Color.Lerp(leaf,MeadowLeaf*(.91f+.19f*fleck),FreshAt(x,z));
                if(focusAnchor)OfferFocusSource(tile,foot,leaf);
                batch.Clump(foot,size*(1+.28f*w.y-.18f*w.z),leaf,verge);
                if(roll>.836f && vigor>.34f)
                    batch.Blooms(foot,size,Noise(px,pz,.075f,734),w.y>.54f);
            }

            if (MainlandGroveTile(tile, site)) AddMainlandUnderstory(batch, origin, tile, pickups);

            // Tufts around the edge of the concrete pad leave the door and starter items open.
            if(home)for(int s=-1;s<=1;s+=2)for(int i=0;i<61;i++)
            {
                float x=24+s*(2.63f+batch.N()*4.1f),z=16.94f-batch.N()*2.55f;
                // Tufts at the concrete seam stop short of the starting pickup lane.
                if(z<16.45f && IsSketch && Sketch.Road(new Vector2(origin.x+x,origin.z+z))>-.36f)continue;
                var p=new Vector3(x,Ground(origin.x+x,origin.z+z)-.032f,z);
                if(i%5==1)fieldScan.Offer(2200+(s+1)*65+i,p,.74f,.85f,.2f,0,true,true);
                if(i%12==0)batch.Scree(p,.22f,Thicket.Grass);
                else if(i%7==0)batch.Blooms(p,.85f,.63f,false);
                else if(i%13==0 && Mathf.Abs(x-24)>3.25f)batch.Shrub(p,.68f,.18f,.61f);
                else batch.Clump(p,.48f+.46f*batch.N(),Color.Lerp(i%3==0?Thicket.Straw:Thicket.Grass,MeadowLeaf,FreshAt(x,z)),true);
            }
            var detail=batch.Upload();
            var plants=IndustrialArt.Group(holder,"Ярус трав и подлеска",Vector3.zero).gameObject;
            plants.layer=UnderstoryLayer;
            plants.AddComponent<MeshFilter>().sharedMesh=detail;
            var renderer=plants.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=coverMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            fieldScan.Bake(plants.transform);
            if(surface)details.Apply(surface.terrainData);
            return detail;
        }

        sealed class Thicket
        {
            internal static readonly Color Needles=Rgb(0x578044),Grass=Rgb(0x83A438),Reeds=Rgb(0x82A457),
                Rye=Rgb(0xBB8540),Straw=Rgb(0xD6AA55);
            static readonly Vector3 U=Vector3.up;
            Vector3[] pos=new Vector3[112000];
            Color32[] color=new Color32[112000];
            int[] indices=new int[218000];
            int vertices,ix;
            Vector3[] heights;
            static Color Rgb(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            uint state;
            internal void Reset(uint seed,Vector3[] samples)
            {
                state=seed|1;heights=samples;
                vertices=ix=0;
            }
            void Reserve(int v,int n)
            {
                if(vertices+v>pos.Length)
                {
                    System.Array.Resize(ref pos,pos.Length*2);
                    System.Array.Resize(ref color,pos.Length);
                }
                if(ix+n>indices.Length)System.Array.Resize(ref indices,indices.Length*2);
            }
            internal float N(){state^=state<<13;state^=state>>17;state^=state<<5;return (state>>8)*(1f/16777216);}
            static Vector3 Axis(float a)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            void Tri(Vector3 a,Vector3 b,Vector3 c,Color low,Color high,float wind=0)
            {
                Reserve(3,3);
                int k=vertices;
                indices[ix++]=k;indices[ix++]=k+1;indices[ix++]=k+2;
                pos[k]=a;pos[k+1]=b;pos[k+2]=c;
                low.a=0;high.a=wind;
                Color32 shade=low;
                color[k]=shade;color[k+1]=shade;color[k+2]=high;
                vertices+=3;
            }
            void Stick(Vector3 a,Vector3 b,float r,Color col)
            {
                var x=Vector3.Cross(b-a,Vector3.forward).normalized*r;
                var z=Vector3.Cross(x,b-a).normalized*r;
                Tri(a-x,a+x,b,col*.65f,col);
                Tri(a-z,a+z,b,col*.76f,col);
            }
            // Sample the two real terrain triangles under each tuft, even on banks.
            float RootHeight(float x,float z)
            {
                const float inv=Grid/(float)Size;
                float u=x*inv,v=z*inv;
                int i=(int)u,j=(int)v,k=i+j*(Grid+1);
                u-=i;v-=j;
                float b=heights[k+1].y,c=heights[k+Grid+1].y;
                return (u+v<=1?heights[k].y*(1-u-v)+b*u+c*v:
                    heights[k+Grid+2].y*(u+v-1)+c*(1-u)+b*(1-v))-.027f;
            }
            // Pre-cut fans are shared by every tile. Each has five tips and two
            // common roots. Planting only scales and tints the cached offsets.
            struct Blade { internal Vector3 offset; internal float tone; }
            struct Fan { internal Vector3 center,side; }
            const int FansPerPatch=10;
            static readonly Fan[] fans=new Fan[128*FansPerPatch];
            static readonly Blade[] blades=new Blade[fans.Length*5];
            static Thicket()
            {
                var rng=new System.Random(44511);
                float Roll()=>(float)rng.NextDouble();
                for(int s=0;s<fans.Length;s++)
                {
                    float spin=Roll()*6.283f;
                    var f=Axis(spin);
                    var side=new Vector3(-f.z,0,f.x);
                    fans[s].center=Axis(s*2.39996f+Roll()*.83f)*(.13f+.718f*Mathf.Sqrt((s%FansPerPatch+Roll())/FansPerPatch));
                    fans[s].side=side*(.023f+.022f*Roll());
                    float lean=.12f+.47f*Roll(),scale=.49f+.64f*Roll();
                    for(int i=-2;i<=2;i++)
                    {
                        var v=U*(1.12f-.097f*i*i+Roll()*.23f)+side*(i*.27f+.31f*Roll())+f*(lean+(Roll()-.5f)*.65f);
                        blades[5*s+i+2]=new Blade {offset=v*scale,tone=.70f+.71f*Roll()};
                    }
                }
            }

            internal void Clump(Vector3 p,float h,Color tint,bool edge=false)
            {
                int start=(int)(N()*128)*FansPerPatch,tufts=edge?4:FansPerPatch;
                float height=.146f+h*.485f;
                Color32 shade=tint*.21f;shade.a=0;
                Color32 green=tint;
                Reserve(9*tufts,21*tufts);
                for(int j=start;j<start+tufts;j++)
                {
                    var root=p+fans[j].center*(edge?.44f:1);
                    if(root.x<0||root.z<0||root.x>=Size||root.z>=Size)continue;
                    root.y=RootHeight(root.x,root.z);
                    int k=vertices;
                    pos[k]=root-fans[j].side;pos[k+1]=root+fans[j].side;
                    color[k]=color[k+1]=shade;
                    for(int i=0;i<5;i++)
                    {
                        var tip=blades[5*j+i];
                        int v=k+i+2;
                        var d=tip.offset;
                        pos[v]=new Vector3(root.x+d.x*height,root.y+d.y*height,root.z+d.z*height);
                        color[v]=new Color32((byte)Mathf.Min(255,green.r*tip.tone),
                            (byte)Mathf.Min(255,green.g*tip.tone),(byte)Mathf.Min(255,green.b*tip.tone),
                            (byte)Mathf.Min(255,d.y*height*315));
                        if(i==2 && (j&1)==0){
                            // Bend a taller blade through a knee. Its lit edge follows the
                            // same wind field as the tip, with smaller travel at the joint.
                            var half=fans[j].side*.61f;
                            var knee=Vector3.Lerp(root,pos[v],.52f)+U*(height*.14f);
                            pos[k+7]=knee-half;pos[k+8]=knee+half;
                            color[k+7]=Color32.Lerp(shade,color[v],.58f);
                            color[k+8]=Color32.Lerp(shade,color[v],.81f);
                            indices[ix++]=k;indices[ix++]=k+1;indices[ix++]=k+8;
                            indices[ix++]=k;indices[ix++]=k+8;indices[ix++]=k+7;
                            indices[ix++]=k+7;indices[ix++]=k+8;indices[ix++]=v;
                        }else{indices[ix++]=k;indices[ix++]=k+1;indices[ix++]=v;}
                    }
                    vertices+=(j&1)==0?9:7;
                }
                if(!edge && start%70==0)SeedSpray(p,height,tint,start);
            }

            void SeedSpray(Vector3 root,float size,Color leaf,int pattern)
            {
                int begin=vertices;
                var axis=Axis(pattern*.019f);var across=Vector3.Cross(axis,U);
                var spike=root+size*(U*1.52f+axis*.27f);
                Stick(root,spike,.011f,leaf);
                var straw=Color.Lerp(leaf,Straw,.67f);
                for(int i=0;i<8;i++){
                    float side=(i&1)==0?1:-1;
                    var heel=spike+size*(U*(.036f*i-.074f)+axis*.023f*i);
                    var tip=heel+size*(U*.145f+side*across*(.102f-.007f*i)+axis*.04f);
                    var span=axis*(size*.029f);
                    Tri(heel-span,heel+span,tip,straw*.76f,straw*1.31f);
                    Tri(heel-across*.018f,heel+across*.018f,tip,straw*.86f,straw*1.27f);
                }
                Stick(spike-U*size*.10f,spike+(U*.23f+axis*.186f)*size,.011f,straw);
                Bend(begin,root.y,170);
            }

            // Weight every joint by its height so leaves, fruit and stems stay connected.
            void Bend(int start,float y,float strength)
            {
                for(int i=start;i<vertices;i++)
                    color[i].a=(byte)Mathf.Clamp((pos[i].y-y)*strength,0,255);
            }
            internal void Blooms(Vector3 p,float size,float patch,bool reed)
            {
                int first=vertices;
                var petal=reed?Rgb(0xA26436):patch<.38f?Rgb(0xBE99DC):patch<.56f?Rgb(0xFFD063):Rgb(0xEB6641);
                for(int j=0;j<3;j++)
                {
                    var root=p+Axis(N()*6.28f)*(.28f*N());
                    var head=root+(U*(.39f+.19f*N())+Axis(N()*6.28f)*.1f)*size;
                    Stick(root,head,.017f,Grass);
                    if(reed) {Stick(head,head+U*.21f,.037f,petal);continue;}
                    for(int i=0;i<4;i++)
                    {
                        var dir=Axis(i*1.571f+j);
                        var w=Vector3.Cross(dir,U)*.033f*size;
                        var tip=head+(dir*.065f+U*(.023f+N()*.034f))*size;
                        Tri(tip-w,tip+w,head,petal,Rgb(0xEFB34A));
                    }
                }
                Bend(first,p.y,242);
            }
            // Low heather, columnar juniper, rusty bramble, redcurrant and hazel.
            internal void Shrub(Vector3 p,float h,float woodland,float patch)
            {
                int first=vertices;
                float roll=N(),phase=6.28f*N();
                bool heath=roll<.17f;
                bool juniper=!heath && roll<.30f+woodland*.19f;
                bool thorn=!juniper && roll<.59f;
                bool berry=roll>=.59f && roll<.79f;
                Color leaf=heath?Rgb(0x728337):juniper?Rgb(0x416956):thorn?Rgb(0xB45423):
                           berry?Rgb(0x618633):patch<.42f?Rgb(0xA97C2D):Rgb(0x779742);
                Color bark=Rgb(0x563623);
                for(int j=0;j<(heath?9:6);j++)
                {
                    Vector3 f=Axis(phase+2.39996f*j),side=Vector3.Cross(f,U);
                    float spread=j==0?0:juniper?.28f:.53f;
                    float rise=heath?.33f:juniper?.91f:thorn?.65f:.58f;
                    var center=p+(f*spread*(.64f+.37f*N())+U*rise*(.59f+.46f*N()+(j==0?.33f:0)))*h;
                    Stick(p,center,.037f*h,bark);
                    float width=(heath?.15f:juniper?.205f:thorn?.227f:.335f)*h;
                    float length=width*(juniper?2.45f:heath?1.31f:.84f);
                    var tip=center+U*length+f*width*.17f;
                    var low=Vector3.Lerp(p,center,.38f);
                    var tint=leaf*(.8f+.31f*N());
                    var a=f;
                    for(int i=0;i<5;i++)
                    {
                        var b=new Vector3(.309017f*a.x-.951057f*a.z,0,.951057f*a.x+.309017f*a.z);
                        var l=center+a*width;var r=center+b*width;
                        var tone=tint*(.79f+.37f*N());
                        Tri(l,r,tip,tone*.78f,tone*1.21f);
                        Tri(l,r,low,tone*.78f,tone*.24f);
                        var spear=l+(a*(.36f+N()*.44f)+U*(.2f+1.25f*N()))*width;
                        Tri(Vector3.Lerp(tip,l,.48f),Vector3.Lerp(l,r,.43f),spear,tone*.74f,tone*1.31f);
                        a=b;
                    }
                    if(heath || thorn)
                    {
                        var end=tip+(f*.16f+U*(.13f+.21f*N()))*h;
                        Stick(center,end,.022f*h,heath?leaf:bark);
                        if(heath)Stick(end-U*.13f*h,end+U*.064f*h,.048f*h,Rgb(0xBF789A));
                        else Tri(end,tip,tip+side*.22f*h,bark,Rgb(0xD3AC6A));
                    }
                    if(berry)
                    {
                        var stem=center+(f*1.19f+U*.41f)*width;
                        Stick(center,stem,.024f*h,bark);
                        for(int i=-1;i<=1;i++)
                        {
                            var fruit=stem+(side*i-U*(i==0?1:0))*.052f*h;
                            var cross=side*.044f*h;
                            Tri(fruit-cross,fruit+cross,fruit+U*.058f*h,Rgb(0xB42016),Rgb(0xFF9353));
                            Tri(fruit-cross,fruit+cross,fruit-U*.045f*h,Rgb(0xCE3021),Rgb(0x5C1514));
                        }
                    }
                }
                Bend(first,p.y,166);
            }
            internal void Fern(Vector3 p,float h)
            {
                int first=vertices;
                float a=N()*6.28f;
                for(int i=0;i<7;i++)
                {
                    var f=Axis(a+i*.8976f);
                    var side=Vector3.Cross(f,U);
                    var tip=p+(f*.61f+U*(.27f+.25f*N()))*h;
                    for(int j=1;j<=4;j++)
                    {
                        float t=j*.25f;
                        var root=Vector3.Lerp(p,tip,t-.25f)+U*(t-.25f)*(1.25f-t)*h*.58f;
                        var point=Vector3.Lerp(p,tip,t)+U*t*(1-t)*h*.58f;
                        for(int s=-1;s<=1;s+=2)
                            Tri(root,point,point+(f*.108f+s*side*(.21f-.13f*t))*h,Needles*.76f,Reeds*1.27f,.32f);
                    }
                }
                Bend(first,p.y,217);
            }
            internal void Scree(Vector3 p,float r,Color moss)
            {
                var granite=N()<.44f?Rgb(0x8D8074):Rgb(0x696B69);
                float spin=N()*6.28f;
                for(int n=0;n<4;n++)
                {
                    var local=n==0?p:p+Axis(spin+n*2.4f)*r*(.87f+N());
                    float scale=n==0?r:r*(.21f+.36f*N());
                    var top=local+(U*(.53f+.36f*N())+Vector3.right*.18f)*scale;
                    for(int j=0;j<6;j++)
                    {
                        var a=Axis(spin+j*1.0472f)*scale;
                        var b=Axis(spin+(j+1)*1.0472f)*scale;
                        Color tone=granite*(.74f+.22f*Mathf.Cos(spin+j*1.0472f));
                        var c=top+a*.5f;var d=top+b*.5f;
                        Tri(local+a,c,local+b,tone,tone*.62f);
                        Tri(c,d,local+b,tone,tone*.62f);
                        Tri(c,d,top+U*.144f*scale,tone*1.1f,N()<.37f?moss*.71f:granite*1.21f);
                    }
                }
            }
            // Remains of the survey line. Broken posts and the small brass sigil
            // belong to the same decorative mesh, never to the interaction layer.
            internal void Waymark(Vector3 p)
            {
                Vector3 side=Axis(N()*6.28f),front=Vector3.Cross(side,U);
                var wood=Rgb(0x705238);var iron=Rgb(0x433B36);var brass=Rgb(0xC79951);
                void Beam(Vector3 a,Vector3 b,float w,Color c)
                {
                    var r=Vector3.Cross((b-a).normalized,front).normalized*w;
                    var f=front*w;
                    void Flat(Vector3 mid,Vector3 half,float light)
                    {
                        Tri(a+mid-half,a+mid+half,b+mid-half,c*(light*.65f),c*light);
                        Tri(b+mid-half,b+mid+half,a+mid+half,c*light,c*(light*.65f));
                    }
                    Flat(f,r,1);Flat(-f,r,.87f);Flat(-r,f,.70f);Flat(r,f,1.14f);
                    Tri(b+f+r,b+f-r,b-f-r,c,c);Tri(b-f-r,b-f+r,b+f+r,c,c);
                }
                var head=p+U*1.52f+side*.096f;
                Beam(p,head,.066f,wood);
                Beam(head-U*.116f,head+U*.021f,.076f,iron);
                var broken=p+side*.93f;
                Beam(broken-U*.19f,broken+U*.64f+side*.22f,.054f,wood);
                Beam(p+U*.67f+front*.09f,broken+U*.51f+side*.29f+front*.09f,.048f,wood);
                var mark=head-U*.36f;
                for(int s=-1;s<=1;s+=2)
                {
                    var joint=mark+side*.149f*s;
                    Beam(mark-U*.17f,joint,.022f,brass);
                    Beam(joint,mark+U*.17f,.022f,brass);
                }
                Scree(p,.31f,Needles);
                Clump(p+front*.22f,.94f,Straw);
            }

            internal void Windfall(Vector3 p,float h)
            {
                var axis=Axis(N()*6.28f);
                var side=Vector3.Cross(axis,U);
                var a=p+U*.11f;
                var b=a+(axis*1.38f+U*.028f)*h;
                var bark=Rgb(0x563627);
                for(int k=0;k<6;k++)
                {
                    Vector3 Slice(int i)=>h*.153f*(side*Mathf.Cos(i*1.0472f)+U*Mathf.Sin(i*1.0472f));
                    var s=Slice(k);var t=Slice(k+1);
                    Color hue=k==1?Rgb(0x69762F):bark*(.78f+.45f*N());
                    Tri(a+s,a+t,b+t,hue,hue*.8f);Tri(b+t,b+s,a+s,hue*.8f,hue);
                    Tri(a+s,a+t,a,bark,Rgb(0xC78546));
                    Tri(b+s,b+t,b,bark,Rgb(0xCB975B));
                }
                for(int i=1;i<=3;i++)
                {
                    var basePoint=Vector3.Lerp(a,b,i*.24f);
                    Stick(basePoint,basePoint+(U*.39f+side*(i==2?.32f:-.23f))*h,.056f,bark);
                }
            }

            internal void Deadwood(Vector3 p,float h)
            {
                var axis=Axis(N()*6.28f);
                var a=p+U*.081f;var b=a+(axis*.97f+U*.12f)*h;
                var bark=Rgb(0x6E452B);
                Stick(a,b,.088f*h,bark);
                Stick(Vector3.Lerp(a,b,.44f),b+Vector3.Cross(U,axis)*.37f,.037f*h,bark);
                for(int i=0;i<3;i++)
                {
                    var root=p+Axis(N()*6.28f)*.26f;
                    var cap=root+U*(.133f+N()*.14f);
                    Stick(root,cap,.027f,Rgb(0xDED29D));
                    for(int j=0;j<5;j++)
                        Tri(cap+Axis(j*1.25664f)*.09f,cap+Axis((j+1)*1.25664f)*.09f,cap+U*.07f,
                            Rgb(0xA53821),Rgb(0xFF9952));
                }
            }
            internal Mesh Upload()
            {
                var m=new Mesh{name="Подлесок · разнотравье, валежник и осыпь"};
                if(vertices>65535)m.indexFormat=IndexFormat.UInt32;
                m.SetVertices(pos,0,vertices);m.SetColors(color,0,vertices);m.SetTriangles(indices,0,ix,0);
                var bounds=m.bounds;bounds.Expand(new Vector3(.5f,.14f,.5f));m.bounds=bounds;
                heights=null;
                m.UploadMeshData(true);
                return m;
            }
        }
    }
}
