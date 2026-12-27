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
        // Their placements share the same streaming exclusions; the visual models are instanced by species/LOD.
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
                if(plants){
                    int ring=CanopyRing(current,pair.Key);
                    plants.gameObject.SetActive(ring<=GrassRange);
                    var mesh=plants.GetComponent<MeshRenderer>();
                    if(mesh)mesh.shadowCastingMode=ring<=1?ShadowCastingMode.On:ShadowCastingMode.Off;
                }
            }
        }

        internal int CoverProofPairs {get; private set;}
        internal int CoverProofPlants {get; private set;}
        internal int CoverProofEmptyWithPlants {get; private set;}
        internal int CoverProofOrdinaryWithPlants {get; private set;}
        readonly List<SketchStop> coverStations=new List<SketchStop>(8);
        static readonly Unity.Profiling.ProfilerMarker CoverSeedMarker=new("Sector17.Cover.SeedAndMasks");
        static readonly Unity.Profiling.ProfilerMarker CoverUploadMarker=new("Sector17.Cover.MeshUpload");
        static readonly Unity.Profiling.ProfilerMarker CoverRegisterMarker=new("Sector17.Cover.Register");
        static readonly Unity.Profiling.ProfilerMarker CoverCombineMarker=new("Sector17.Cover.CombineSurvey");
        static readonly bool CoverCandidate=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-cover-fast")>=0;
        static readonly bool CoverVerify=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-cover-verify")>=0;
        Mesh GroundCover(Vector3 origin,Transform holder,Vector2Int tile,bool site,List<Vector2> pickups)
        {
            // One mesh and one material per tile. No GameObject, collider, shadow map or DXR
            // instance for individual blades, stones, seed heads, flowers or fallen branches.
            if(coverMaterial==null) {
                coverMaterial=new Material(Resources.Load<Shader>("Sector17/Heath"));
                coverMaterial.SetTexture("_BladeTuft",Resources.Load<Texture2D>("Sector17/MeadowTufts"));
            }
            var batch=thicket;
            var fieldScan=new FieldSurveyPatch(WorldLayout.Hash(seed,tile.x,tile.y,74017));
            var surface=chunks[tile].Surface;
            var details=surface?new FieldDetails():null;
            batch.Reset(WorldLayout.Hash(seed,tile.x,tile.y,50713),groundSamples);
            bool authoredGrass=Fix14VegetationLibrary.Ready!=null;
            if(surface&&!authoredGrass)BeginFocusSource(tile);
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
            // Only the exact modern mainland layout and authored catalog have source + live CPU parity.
            // Older, future, island and unrecognized layouts deliberately keep the original sampling.
            bool supported=authoredGrass && IsSketch && WorldLayoutVersion==12 && Sketch.Island!=null && Sketch.Island.Mainland;
            bool verify=CoverVerify && SaveDisk.TestMode;
            bool applyFast=supported && (!SaveDisk.TestMode || CoverCandidate);
            bool eligible=supported && (verify||applyFast);
            var lo=new Vector2(origin.x,origin.z);var hi=lo+Vector2.one*Size;
            bool empty=eligible && Sketch.EmptyCoverTransport(lo,hi);
            coverStations.Clear();
            if(eligible)foreach(var st in Sites.Stops)
                if(CoverPlanningOracle.IntersectsStationRect(st,lo,hi))coverStations.Add(st);
            int sampleQueries=0,stationQueries=0;
            void CoverSample(Vector2 q,out float water,out float road,out float track)
            {
                bool sentinel=empty&&q.x>=lo.x&&q.x<=hi.x&&q.y>=lo.y&&q.y<=hi.y;
                if(!sentinel){Sketch.Sample(q,out water,out road,out track);return;}
                if(verify)
                {
                    sampleQueries++;
                    Sketch.Sample(q,out water,out road,out track);
                    if(water!=-999f||road!=-999f||track!=-999f)
                        throw new System.InvalidOperationException("Cover transport certificate mismatch "+tile+" "+q);
                    if(!applyFast)return;
                }
                water=road=track=-999f;
            }
            bool CoverOccupied(Vector2 q)
            {
                if(!eligible || !(q.x>=lo.x&&q.x<=hi.x&&q.y>=lo.y&&q.y<=hi.y))return SketchOccupied(q);
                if(verify)
                {
                    stationQueries++;
                    bool original=SketchOccupied(q),candidate=SketchOccupied(q,coverStations);
                    if(original!=candidate)throw new System.InvalidOperationException("Cover occupancy certificate mismatch "+tile+" "+q);
                    return applyFast?candidate:original;
                }
                return SketchOccupied(q,coverStations);
            }
            bool marker=false;
            bool AllowsAuthoredGrass(float x,float z){
                if(x<.16f||z<.16f||x>Size-.16f||z>Size-.16f)return false;
                float dx=Mathf.Abs(x-24),dz=Mathf.Abs(z-24);
                if(site&&((dx<11&&dz<9.5f)||(dx<3.4f&&z<24)))return false;
                if(!IsSketch)return true;
                var q=new Vector2(origin.x+x,origin.z+z);
                CoverSample(q,out float water,out float road,out float track);
                return water<=-.22f&&road<=-.48f&&track<=-2f&&!MeadowFixedFootprint(q,.25f)&&(!home||!(dx<1.6f&&z<17f));
            }
            // The predicate captures this tile's site/origin. Convert it once instead of allocating
            // an identical delegate at each accepted clump; no RNG or placement changes.
            System.Func<float,float,bool> grassAllowed=authoredGrass?AllowsAuthoredGrass:null;
            int AuthoredGrassType(Vector4 w,uint bits){
                float meadow=.45f+.7f*w.w,forest=.15f+.8f*w.x;
                float sedge=.18f+.65f*w.y+.25f*w.z,moss=.10f+.37f*w.x+.27f*w.y;
                float value=(bits&0x00ffffffu)/16777216f*(meadow+forest+sedge+moss);
                return value<meadow?0:value<meadow+forest?1:value<meadow+forest+sedge?2:3;
            }
            void GeneratePlacement()
            {
            const int count=38;
            using(CoverSeedMarker.Auto())
            {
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
                // Keep actual occupied pads clear. Fade only the outside margin instead of a hard full-density band.
                float grassDensity=1f;
                if(site){float edge=Mathf.Min(Mathf.Max(dx-11,dz-9.5f),Mathf.Max(dx-3.4f,z-24));
                    grassDensity=Mathf.SmoothStep(.15f,1f,Mathf.InverseLerp(0,1.6f,edge));}
                if(IsSketch)
                {
                    var q=new Vector2(px,pz);
                    if(nearMetro && MetroEntranceReserved(q,.60f))continue;
                    CoverSample(q,out float water,out float road,out float track);
                    if(water>-.22f || road>-.48f || track>-2 || (!home && CoverOccupied(q)) ||
                        (TerrainVersion>=3 && SketchUrbanObstacle(q,.46f)) || MeadowFixedFootprint(q,.25f) || RadtownReserved(q,.25f) || LoadedWildernessReserved(q,-.75f)) continue;
                    verge=road>-1.9f || track>-3.3f || water>-1.1f;
                    shoreWet=Mathf.InverseLerp(-5f,-.2f,water);
                    if(verge)grassDensity*=Mathf.Lerp(.30f,1f,Mathf.Min(Mathf.InverseLerp(.48f,1.7f,-road),Mathf.InverseLerp(2f,3.3f,-track)));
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
                if(focusAnchor&&!authoredGrass)details.Offer(foot,false);
                fieldScan.Offer(i+count*j,foot,size,vigor,w.x,Mathf.Max(shoreWet,w.y*.89f),verge);
                leaf=Color.Lerp(leaf,MeadowLeaf*(.91f+.19f*fleck),FreshAt(x,z));
                if(focusAnchor&&!authoredGrass)OfferFocusSource(tile,foot,leaf);
                uint grassHash=WorldLayout.Hash(seed,Mathf.FloorToInt(px*2f),Mathf.FloorToInt(pz*2f),92761);
                batch.Clump(foot,size*(1+.28f*w.y-.18f*w.z),leaf,verge,
                    authoredGrass?AuthoredGrassType(w,grassHash):-1,grassDensity,grassHash,grassAllowed);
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
                else batch.Clump(p,.48f+.46f*batch.N(),Color.Lerp(i%3==0?Thicket.Straw:Thicket.Grass,MeadowLeaf,FreshAt(x,z)),true,
                    authoredGrass?i%4:-1,.7f,WorldLayout.Hash(seed,s,i,92871),grassAllowed);
            }
            }
            }
            // QA only; both modes use the identical live tile and actual source generator.
            // Authored grass bypasses legacy focus callbacks. No mesh/registry upload occurs
            // until the second pass; discard only local field survey/detail and thicket scratch.
            bool paired=verify&&eligible&&authoredGrass;
            bool requestedFast=applyFast;
            if(paired)applyFast=!requestedFast;
            GeneratePlacement();
            if(paired)
            {
                var before=batch.AuthoredGrass.ToArray();
                var hashBefore=CoverPlanningOracle.GrassHash(batch.AuthoredGrass);
                marker=false;
                fieldScan=new FieldSurveyPatch(WorldLayout.Hash(seed,tile.x,tile.y,74017));
                details=surface?new FieldDetails():null;
                batch.Reset(WorldLayout.Hash(seed,tile.x,tile.y,50713),groundSamples);
                applyFast=requestedFast;
                GeneratePlacement();
                if(before.Length!=batch.AuthoredGrass.Count)
                    throw new System.InvalidOperationException("Cover paired grass count mismatch "+tile);
                bool Same(float a,float b)=>System.BitConverter.SingleToInt32Bits(a)==System.BitConverter.SingleToInt32Bits(b);
                for(int n=0;n<before.Length;n++)
                {
                    var a=before[n];var b=batch.AuthoredGrass[n];
                    if(a.Species!=b.Species||a.Key!=b.Key||a.FarTree!=b.FarTree||
                       !Same(a.Root.x,b.Root.x)||!Same(a.Root.y,b.Root.y)||!Same(a.Root.z,b.Root.z)||
                       !Same(a.Scale,b.Scale)||!Same(a.Yaw,b.Yaw))
                        throw new System.InvalidOperationException("Cover paired grass placement mismatch "+tile+" index="+n);
                }
                var hashAfter=CoverPlanningOracle.GrassHash(batch.AuthoredGrass);
                if(hashBefore!=hashAfter)throw new System.InvalidOperationException("Cover paired grass hash mismatch "+tile);
                CoverProofPairs++;CoverProofPlants+=before.Length;
                if(before.Length>0){if(empty)CoverProofEmptyWithPlants++;else CoverProofOrdinaryWithPlants++;}
                Debug.Log($"COVER_PAIR_PASS seed={seed} tile={tile.x},{tile.y} plants={before.Length} hash={hashAfter:X16} empty={empty} exactOldNew=True");
            }
            if(verify)Debug.Log($"COVER_ORACLE seed={seed} layout={WorldLayoutVersion} tile={tile.x},{tile.y} fast={applyFast} empty={empty} sampleChecks={sampleQueries} occupiedChecks={stationQueries} plants={batch.AuthoredGrass.Count} grassHash={CoverPlanningOracle.GrassHash(batch.AuthoredGrass):X16}");
            Mesh detail;
            using(CoverUploadMarker.Auto())detail=batch.Upload();
            var plants=IndustrialArt.Group(holder,"Ярус трав и подлеска",Vector3.zero).gameObject;
            plants.layer=UnderstoryLayer;
            plants.AddComponent<MeshFilter>().sharedMesh=detail;
            var renderer=plants.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=coverMaterial;
            renderer.receiveShadows=true;
            renderer.shadowCastingMode=CanopyRing(current,tile)<=1?ShadowCastingMode.On:ShadowCastingMode.Off;
            renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            using(CoverRegisterMarker.Auto())
            {
                BakeUnderstory(plants.transform,batch.Woodland);
                BakeFix14Vegetation(plants.transform,batch.AuthoredGrass);
            }
            using(CoverCombineMarker.Auto())fieldScan.Bake(plants.transform);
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
            Vector2[] cardUV=new Vector2[112000];
            int[] indices=new int[218000];
            int vertices,ix;
            Vector3[] heights;
            internal readonly List<UnderstoryDraw.Plant> Woodland = new List<UnderstoryDraw.Plant>(192);
            internal readonly List<Fix14VegetationDraw.Plant> AuthoredGrass = new List<Fix14VegetationDraw.Plant>(4096);
            static Color Rgb(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            uint state;
            Fix14VegetationLibrary grassLibrary;
            readonly int[] grassRecordIds=new int[Fix14VegetationLibrary.Grass.Length];
            internal void Reset(uint seed,Vector3[] samples)
            {
                state=seed|1;heights=samples;Woodland.Clear();AuthoredGrass.Clear();
                // One synchronous tile build reads one catalog. Keep lookup order and -1 fallbacks.
                grassLibrary=Fix14VegetationLibrary.Ready;
                if(grassLibrary)for(int i=0;i<grassRecordIds.Length;i++)
                    grassRecordIds[i]=grassLibrary.Id(Fix14VegetationLibrary.Grass[i]);
                vertices=ix=0;
            }
            void Reserve(int v,int n)
            {
                if(vertices+v>pos.Length)
                {
                    System.Array.Resize(ref pos,pos.Length*2);
                    System.Array.Resize(ref color,pos.Length);
                    System.Array.Resize(ref cardUV,pos.Length);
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
                cardUV[k]=cardUV[k+1]=cardUV[k+2]=Vector2.zero;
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

            internal void Clump(Vector3 p,float h,Color tint,bool edge=false,int authored=-1,float density=1f,uint placement=0,System.Func<float,float,bool> allowed=null)
            {
                // Each terrain-rooted tuft contains two differently angled, curved ribbons.
                // Four original alpha-tested illustrations show individual blades, folded midribs
                // and a seed-bearing variant. 12 vertices / 8 triangles vs. 25 / 15 per tuft.
                int start=(int)(N()*128)*FansPerPatch,tufts=edge?3:6;
                float height=.11f+h*.35f;
                if(authored>=0){
                    var lib=grassLibrary;
                    if(lib){
                        string species=Fix14VegetationLibrary.Grass[authored];
                        int id=grassRecordIds[authored];
                        if(id>=0){
                            float modelHeight=Mathf.Max(.08f,lib.records[id].levels[0].height);
                            // The old random stream already consumed exactly the one N() above. New choices use only stable hash bits.
                            for(int j=start;j<start+tufts;j++){
                                uint bits=WorldLayout.Hash(unchecked((int)placement),j,authored,94317);
                                float chance=(bits&65535u)/65535f;
                                if(chance>density)continue;
                                var center=p+fans[j].center*(edge?.44f:1f);
                                if(center.x<.18f||center.z<.18f||center.x>Size-.18f||center.z>Size-.18f||
                                   (allowed!=null&&!allowed(center.x,center.z)))continue;
                                float dx=Mathf.Abs(RootHeight(center.x+.06f,center.z)-RootHeight(center.x-.06f,center.z))/.12f;
                                float dz=Mathf.Abs(RootHeight(center.x,center.z+.06f)-RootHeight(center.x,center.z-.06f))/.12f;
                                if(Mathf.Sqrt(dx*dx+dz*dz)>1f)continue; // >45 deg, no floating blades on cliffs
                                center.y=RootHeight(center.x,center.z)+.012f;
                                float scale=height/modelHeight*Mathf.Lerp(.58f,1.13f,((bits>>16)&255u)/255f);
                                AuthoredGrass.Add(new Fix14VegetationDraw.Plant{Species=species,Root=center,Scale=scale,Yaw=((bits>>24)&255u)*(360f/256f)});
                            }
                            return; // imported Blender blades replace the old card geometry at the same eligible anchors
                        }
                    }
                }
                Color32 shade=tint*.58f;shade.a=0;
                Color32 green=tint;
                Reserve(12*tufts,24*tufts);
                for(int j=start;j<start+tufts;j++)
                {
                    var center=p+fans[j].center*(edge?.44f:1);
                    if(center.x<.08f||center.z<.08f||center.x>=Size-.08f||center.z>=Size-.08f)continue;
                    var tangent=fans[j].side.normalized;var across=Vector3.Cross(U,tangent);
                    for(int i=0;i<2;i++){
                        var blade=blades[5*j+(i==0?1:3)];var d=blade.offset;
                        var side=i==0?tangent:tangent*.29f+across*.957f;
                        var root=center+side*((i==0?-.016f:.018f));root.y=RootHeight(root.x,root.z);
                        float rise=height*Mathf.Clamp(d.y,.66f,1.34f);
                        float w=rise*(.42f+.08f*blade.tone);
                        var bend=new Vector3(d.x,0,d.z)*height*.52f;
                        var middle=root+U*(.56f*rise)+bend*.24f;var top=root+U*rise+bend;
                        int k=vertices;
                        pos[k]=root-side*w*.65f;pos[k+1]=root+side*w*.65f;
                        pos[k+2]=middle-side*w;pos[k+3]=middle+side*w;
                        pos[k+4]=top-side*w*.82f;pos[k+5]=top+side*w*.82f;
                        int tile=((j*7+i*13)^(j>>2))&3;
                        float u=1f+(tile&1)*.5f,v=(tile>>1)*.5f;
                        cardUV[k]=new Vector2(u+.11f,v+.007f);cardUV[k+1]=new Vector2(u+.39f,v+.007f);
                        cardUV[k+2]=new Vector2(u+.012f,v+.265f);cardUV[k+3]=new Vector2(u+.488f,v+.265f);
                        cardUV[k+4]=new Vector2(u+.05f,v+.497f);cardUV[k+5]=new Vector2(u+.45f,v+.497f);
                        color[k]=color[k+1]=shade;
                        var leaf=new Color32((byte)Mathf.Min(255,green.r*blade.tone),
                            (byte)Mathf.Min(255,green.g*blade.tone),(byte)Mathf.Min(255,green.b*blade.tone),
                            (byte)Mathf.Min(255,rise*315));
                        color[k+2]=color[k+3]=Color32.Lerp(shade,leaf,.67f);color[k+4]=color[k+5]=leaf;
                        for(int row=0;row<2;row++){int b=k+row*2;
                            indices[ix++]=b;indices[ix++]=b+1;indices[ix++]=b+3;
                            indices[ix++]=b;indices[ix++]=b+3;indices[ix++]=b+2;}
                        vertices+=6;
                    }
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
            // The fix12 BerryBush prefab belongs to interactive foraging. These seven decorative
            // species instead used to stamp solid triangular cones into the grass mesh; they now
            // borrow an original Blender mesh per species and draw only the visible distance tier.
            internal void Shrub(Vector3 p,float h,float woodland,float patch)
            {
                float roll=N(), yaw=360f*N();
                bool heath=roll<.17f;
                bool juniper=!heath&&roll<.30f+woodland*.19f;
                bool thorn=!juniper&&roll<.59f;
                int species=heath?0:juniper?1:thorn?2:roll<.79f?3:patch<.42f?5:4;
                Woodland.Add(new UnderstoryDraw.Plant{Species=species,Root=p,Scale=h,Yaw=yaw});
                // Keep the rest of an existing saved world's deterministic field exactly in
                // place. The former six/nine crowns drew 18 values each plus one per flowering tip.
                int samples=(heath?9:6)*(18+(heath||thorn?1:0));
                for(int i=0;i<samples;i++)N();
            }
            internal void Fern(Vector3 p,float h)
            {
                Woodland.Add(new UnderstoryDraw.Plant{Species=6,Root=p,Scale=h,Yaw=360f*N()});
                for(int i=0;i<7;i++)N(); // seven heights formerly drawn by its fronds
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
                Clump(p+front*.22f,.94f,Straw,authored:Fix14VegetationLibrary.Ready?2:-1,placement:state);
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
                m.SetVertices(pos,0,vertices);m.SetColors(color,0,vertices);m.SetUVs(0,cardUV,0,vertices);m.SetTriangles(indices,0,ix,0);m.RecalculateNormals();
                var bounds=m.bounds;bounds.Expand(new Vector3(.5f,.14f,.5f));m.bounds=bounds;
                heights=null;
                m.UploadMeshData(true);
                return m;
            }
        }
    }
}
