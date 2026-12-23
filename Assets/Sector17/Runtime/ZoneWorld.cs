using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        static readonly string[] Biomes = { "Сумрачный бор", "Торфяные топи", "Термическая пустошь", "Выветренная равнина" };
        static readonly Color[] SoilColors =
        {
            new Color(.28f,.32f,.25f), new Color(.29f,.30f,.19f), new Color(.36f,.25f,.18f), new Color(.35f,.38f,.31f)
        };
        readonly Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>();
        readonly Dictionary<Vector2Int, List<FieldDevice>> portable = new Dictionary<Vector2Int, List<FieldDevice>>();
        readonly List<Vector2Int> unload = new List<Vector2Int>();
        readonly SectorGame game;
        readonly IndustrialArt art;
        readonly Material terrainMaterial;
        readonly Transform root;
        readonly int seed;
        Vector2Int current;
        float nextFarDetailBuild;
        readonly float offsetX, offsetZ;
        const int Size = WorldLayout.ChunkSize;
        const int Grid = 32;
        readonly float[] bareGround = new float[(Grid+1)*(Grid+1)];

        sealed class Chunk
        {
            internal Transform Root;
            internal UnityEngine.Terrain Surface;
            internal Vector3[] Samples;
            internal float[] Rim;
            internal Vector4[] Blend;
            internal byte[] Meadow;
            internal readonly List<Vector2> Pickups=new List<Vector2>(10);
            internal bool Site; internal WildernessSite? Wilderness;
            internal Mesh Mesh, Cover, Water, Track, UrbanPavement, RegionalPavement;
        }

        internal SketchRegion Sketch {get;}
        internal bool IsSketch=>Sketch!=null;
        internal int TerrainVersion {get;}
        internal int BridgeStyleVersion {get;}
        internal int UrbanStyleVersion {get;}
        internal int WorldLayoutVersion {get;}
        internal bool HasHiddenShops {get;}
        internal ZoneWorld(SectorGame game, IndustrialArt art, Transform parent, int seed,bool sketch=false,int terrainVersion=1,int shopVersion=0,int bridgeStyleVersion=0,int urbanStyleVersion=0,int worldLayoutVersion=0)
        {
            this.game = game;
            this.art = art;
            terrainMaterial=new Material(Resources.Load<Shader>("Sector17/GroundHDRP")){name="Почва · переход к горизонту"};
            // GroundHDRP always renders relief from habitat, slope and elevation.
            art.LandscapeFinish(terrainMaterial);
            terrainMaterial.SetFloat("_S17Waterline",sketch?SketchRegion.WaterLevel:-10000f);
            this.seed = seed;
            TerrainVersion=sketch?Mathf.Clamp(terrainVersion,1,4):0;
            if(TerrainVersion>=4)terrainMaterial.SetFloat("_NaturalTerrain",1);
            HasHiddenShops=TerrainVersion>=2 && shopVersion>=1;
            BridgeStyleVersion=TerrainVersion>=3?Mathf.Clamp(bridgeStyleVersion,0,1):0;
            UrbanStyleVersion=TerrainVersion>=3?Mathf.Clamp(urbanStyleVersion,0,4):0;
            WorldLayoutVersion=TerrainVersion>=3?Mathf.Clamp(worldLayoutVersion,0,SketchRegion.CurrentLayout):0;
            if(sketch)Sketch=new SketchRegion(seed,TerrainVersion,BridgeStyleVersion,WorldLayoutVersion,UrbanStyleVersion>=3);
            root = IndustrialArt.Group(parent, "Зона отчуждения", Vector3.zero);
            root.gameObject.AddComponent<RtTrackingRoot>().World=this;
            offsetX = WorldLayout.Hash(seed, 0, 0, 20) % 30000 * .01f;
            offsetZ = WorldLayout.Hash(seed, 0, 0, 21) % 30000 * .01f;
            if(TerrainVersion>=2){PlanResearchSites();InitDetailedPads();}
            if(IsSketch)InitializeSketchTrains();
        }

        internal void Show(bool value) { root.gameObject.SetActive(value); }

        internal void Register(FieldDevice device)
        {
            var cell = Coordinate(device.position);
            if (!portable.TryGetValue(cell, out var devices))
            {
                devices = new List<FieldDevice>();
                portable.Add(cell, devices);
            }
            devices.Add(device);
            if (chunks.TryGetValue(cell, out var chunk)) BuildDevice(chunk.Root, device);
        }
        internal Vector3 Base => new Vector3(24, Height(24, 12) + .2f, 12);
        internal Vector3 Post => SiteCenter(0,0) + Vector3.forward*1.75f;
        internal Vector2Int Coordinate(Vector3 pos) => new Vector2Int(Mathf.FloorToInt(pos.x / Size), Mathf.FloorToInt(pos.z / Size));
        internal string Biome(Vector3 position) => Biomes[BiomeIndex(position.x, position.z)];

        int BiomeIndex(float x, float z)
        {
            if(TerrainVersion>=2)
            {
                var w=Sketch.BiomeWeights(new Vector2(x,z));
                int best=0;for(int i=1;i<4;i++)if(w[i]>w[best])best=i;
                return best;
            }
            if(IsSketch && Sketch.Forest(new Vector2(x,z))>.43f)return 0;
            if(IsSketch && Sketch.Mountain(new Vector2(x,z))>.33f)return 3;
            float moisture = Noise(x, z, .009f, 42);
            float temperature = Noise(x, z, .006f, 89);
            if (temperature > .57f) return 2;
            if (moisture > .58f) return 1;
            return moisture > .43f ? 0 : 3;
        }

        float Noise(float x, float z, float size, float salt) =>
            Mathf.PerlinNoise((x + offsetX) * size + salt, (z + offsetZ) * size + salt * .33f);

        internal Vector3 SiteCenter(int x, int z)
        {
            float a = x * Size + Size * .5f;
            float b = z * Size + Size * .5f;
            float y=RawHeight(a,b);if(IsSketch && (SketchSite(x,z)!=SiteKind.None || (x==0 && z==0))) y=Mathf.Max(y,SketchRegion.WaterLevel+2.6f);
            return new Vector3(a,y,b);
        }

        float RawHeight(float x, float z)
        {
            if(TerrainVersion>=2)return Sketch.Surface(new Vector2(x,z),0,0);
            float basin = Noise(x, z, .007f, 1);
            float low=(basin-.5f)*12; float detail=(Noise(x,z,.025f,2)-.5f)*5+(Noise(x,z,.087f,8)-.5f)*.8f;
            return IsSketch ? Sketch.Surface(new Vector2(x,z),low,detail):low+detail;
        }

        float UnshapedFactionHeight(float x, float z)
        {
            var position = new Vector3(x, 0, z);
            var coordinate = Coordinate(position);
            var siteKind=IsSketch?SketchSite(coordinate.x,coordinate.y):WorldLayout.Site(seed,coordinate.x,coordinate.y);
            if(siteKind==SiteKind.Laboratory){
                var middle=SiteCenter(coordinate.x,coordinate.y);
                float r=Mathf.Max(Mathf.Abs(x-middle.x),Mathf.Abs(z-middle.z));
                if(r<=22.6f)return middle.y;
                if(r<24)return Mathf.Lerp(middle.y,UnpaddedHeight(x,z,coordinate),Mathf.SmoothStep(0,1,(r-22.6f)/1.4f));
            }
            return UnpaddedHeight(x,z,coordinate);
        }

        float UnpaddedHeight(float x,float z,Vector2Int coordinate)
        {
            if(TerrainVersion>=2){var p=new Vector2(x,z);float h=DetailedHeight(p,coordinate);
                if(TerrainVersion>=3)h=SketchUrbanHeight(p,h);
                return HasHiddenShops?RetailHeight(p,coordinate,h):h;}
            bool anchor=coordinate==Vector2Int.zero || (IsSketch ? SketchSites.Has(coordinate.x,coordinate.y) : WorldLayout.Site(seed,coordinate.x,coordinate.y)!=SiteKind.None);
            // Peripheral art conforms to slopes; only an actual story building needs a large flat pad.
            if(IsSketch && anchor && coordinate!=Vector2Int.zero && SketchSite(coordinate.x,coordinate.y)==SiteKind.None)anchor=Sketch.Water(new Vector2(x,z)) < -13f && Sketch.Mountain(new Vector2(x,z))<.45f;
            if(IsSketch && anchor && coordinate!=Vector2Int.zero && Sketch.Water(new Vector2(x,z)) > -8f)anchor=false;
            if (!anchor) return RawHeight(x, z);
            Vector3 center = SiteCenter(coordinate.x, coordinate.y);
            float distance = Mathf.Max(Mathf.Abs(x - center.x), Mathf.Abs(z - center.z));
            return Mathf.Lerp(center.y, RawHeight(x, z), Mathf.SmoothStep(0, 1, (distance - 14) / 9));
        }

        internal Vector3 Nearest(Vector3 position, SiteKind wanted)
        {
            var coordinate = Coordinate(position);
            float nearest = float.PositiveInfinity;
            if (wanted == SiteKind.None) return Post;
            if(IsSketch)
            {
                var c=Sites.CellFor(wanted);
                var site=SiteCenter(c.x,c.y);
                if(wanted==SiteKind.Laboratory)
                    foreach(var extra in ResearchSites)
                    {
                        var candidate=SiteCenter(extra.x,extra.y);
                        if((candidate-position).sqrMagnitude<(site-position).sqrMagnitude)site=candidate;
                    }
                return site;
            }
            Vector3 result = wanted == SiteKind.Store ? SiteCenter(-2, 0) : wanted == SiteKind.Factory
                ? SiteCenter(0, 2) : SiteCenter(1, 1);
            for (int x = -9; x <= 9; x++)
            for (int z = -9; z <= 9; z++)
            {
                var cell = coordinate + new Vector2Int(x, z);
                if (WorldLayout.Site(seed, cell.x, cell.y) != wanted) continue;
                var point = SiteCenter(cell.x, cell.y);
                float distance = (point - position).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                result = point;
            }
            return result;
        }

        internal void LoadAround(Vector3 position, bool immediate)
        {
            var before=current;
            current = Coordinate(position);
            if(MetroWalkable)RefreshMetroTube(position);
            RefreshVehicles(position);
            int remaining = immediate ? 9 : 1;
            // Full chunks include terrain, colliders and interactive objects. Keep a
            // bounded working set; distant landscape and tree proxies fill the rest.
            const int detailRadius=6;
            for (int radius = 0; radius <= (immediate ? 1 : detailRadius) && remaining > 0; radius++)
            for (int z = -radius; z <= radius && remaining > 0; z++)
            for (int x = -radius; x <= radius && remaining > 0; x++)
            {
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=radius)continue;
                var cell = current + new Vector2Int(x, z);
                if (chunks.ContainsKey(cell)) continue;
                if(!immediate && radius>2 && Time.realtimeSinceStartup<nextFarDetailBuild)continue;
                Build(cell);
                if(radius>2)nextFarDetailBuild=Time.realtimeSinceStartup+.20f;
                if(distantCanopy.TryGetValue(cell,out var proxy) && proxy)proxy.gameObject.SetActive(false);
                remaining--;
            }
            unload.Clear();
            foreach (var cell in chunks.Keys)
                if (Mathf.Abs(cell.x - current.x) > detailRadius || Mathf.Abs(cell.y - current.y) > detailRadius) unload.Add(cell);
            int retire=immediate?unload.Count:Mathf.Min(2,unload.Count);
            for(int i=0;i<retire;i++)
            {
                var cell=unload[i];
                var chunk = chunks[cell];
                chunk.Root.gameObject.SetActive(false);
                Object.Destroy(chunk.Root.gameObject);
                Object.Destroy(chunk.Mesh);
                if(chunk.Surface) Object.Destroy(chunk.Surface.terrainData);
                if(chunk.Cover!=null)Object.Destroy(chunk.Cover);
                if(chunk.Water!=null)Object.Destroy(chunk.Water);if(chunk.Track!=null)Object.Destroy(chunk.Track);
                if(chunk.UrbanPavement!=null)Object.Destroy(chunk.UrbanPavement);
                if(chunk.RegionalPavement!=null)Object.Destroy(chunk.RegionalPavement);
                chunks.Remove(cell);
            }
            DressNearby(immediate);
            if(before!=current)SetGrassVisibility();
            UpdateDistantRelief(current);
            if(TerrainVersion>=3)UpdateFarUrban(current);
            if(!immediate && chunks.Count>12)StreamDistantCanopy(current,TreeRange);
        }

        internal void Dispose()
        {
            expiredCanopy.Clear();
            expiredCanopy.AddRange(distantCanopy.Keys);
            foreach(var key in expiredCanopy)RemoveDistantCanopy(key);
            ClearMetroTube();
            Object.Destroy(terrainMaterial);
            if(coverMaterial!=null)Object.Destroy(coverMaterial);
            if(sketchWaterMaterial!=null)Object.Destroy(sketchWaterMaterial);
            if(vistaMesh!=null)Object.Destroy(vistaMesh);
            if(skylineMesh!=null)Object.Destroy(skylineMesh);
            if(apronMesh!=null)Object.Destroy(apronMesh);
            if(vistaMaterial!=null)Object.Destroy(vistaMaterial);
            if(urbanFarMesh!=null)Object.Destroy(urbanFarMesh);
            if(districtView!=null)Object.Destroy(districtView);
            if(districtMeshes!=null)foreach(var mesh in districtMeshes)if(mesh!=null)Object.Destroy(mesh);
            foreach (var chunk in chunks.Values)
            {
                Object.Destroy(chunk.Mesh);
                if(chunk.Surface) Object.Destroy(chunk.Surface.terrainData);
                if(chunk.Cover!=null)Object.Destroy(chunk.Cover);
                if(chunk.Water!=null)Object.Destroy(chunk.Water);if(chunk.Track!=null)Object.Destroy(chunk.Track);
                if(chunk.UrbanPavement!=null)Object.Destroy(chunk.UrbanPavement);
                if(chunk.RegionalPavement!=null)Object.Destroy(chunk.RegionalPavement);
            }
        }

        void Build(Vector2Int coordinate)
        {
            forageObstacles.Clear();
            var random = new Random(unchecked((int)WorldLayout.Hash(seed, coordinate.x, coordinate.y, 36)));
            var kind = IsSketch ? SketchSite(coordinate.x,coordinate.y) : WorldLayout.Site(seed, coordinate.x, coordinate.y);
            Vector3 origin = new Vector3(coordinate.x * Size, 0, coordinate.y * Size);
            var holder = IndustrialArt.Group(root, "Участок " + coordinate, origin);
            var terrain = IndustrialArt.Group(holder, "Рельеф", Vector3.zero);
            groundSamples=new Vector3[(Grid+1)*(Grid+1)];
            meadowWeights=new Vector4[81];
            SampleBiomes(origin);
            var mesh = Terrain(origin, new Random(unchecked((int)WorldLayout.Hash(seed,coordinate.x,coordinate.y,51))));
            // Older saves consumed two tint samples per 3 m terrain square before placing trees.
            for(int i=0;i<16*16*2;i++) random.NextDouble();
            if(MetroWalkable)CutMetroMouths(mesh,origin);
            terrain.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var surface=BuildFieldSurface(terrain,mesh,origin,coordinate);
            if(!surface)terrain.gameObject.AddComponent<MeshRenderer>().sharedMaterial = terrainMaterial;
            terrain.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
            terrain.gameObject.AddComponent<BenchGround>();
            bool hasSite=coordinate==Vector2Int.zero || kind!=SiteKind.None;
            // The outer ring remains gameplay-ready. Fine vegetation streams one ring closer.
            chunks.Add(coordinate,new Chunk{Root=holder,Surface=surface,Mesh=mesh,Samples=groundSamples,Rim=KeepRim(groundSamples),Blend=meadowWeights,Meadow=freshMeadow,Site=hasSite});
            if(TerrainVersion>=3){chunks[coordinate].RegionalPavement=BuildRegionalPavement(holder,coordinate,origin);
                chunks[coordinate].UrbanPavement=BuildUrbanStreet(holder,coordinate,origin);}
            if(IsSketch)BuildSketchTerrain(coordinate,origin,holder,mesh,chunks[coordinate]);
            if (portable.TryGetValue(coordinate, out var devices))
                foreach (var device in devices) BuildDevice(holder, device);
            bool home = coordinate == Vector2Int.zero;
            if (home || kind != SiteKind.None)
            {
                Vector3 center = SiteCenter(coordinate.x, coordinate.y) - origin;
                BuildSite(holder, coordinate, center, kind, home);
            }

            for (int i = 0; TerrainVersion<2 && i < 16; i++)
            {
                float x = 2 + (float)random.NextDouble() * 44;
                float z = 2 + (float)random.NextDouble() * 44;
                if (kind==SiteKind.Laboratory||ResearchApproach(coordinate,x,z)||((home || kind != SiteKind.None) && Mathf.Abs(x - 24) < 15 && Mathf.Abs(z - 24) < 15)) continue;
                if(IsSketch && ExcludeSketch(origin.x+x,origin.z+z,2.4f))continue;
                Vector3 pos = new Vector3(x, Height(origin.x + x, origin.z + z), z);
                int biome = BiomeIndex(origin.x + x, origin.z + z);
                float scale = .68f + (float)random.NextDouble() * .82f;
                if ((biome == 1 && i % 4 == 0) || (biome == 2 && i % 5 == 0))
                    Snag(holder,pos,scale,random,TreeKey(coordinate,"wild",i));
                else if (biome == 0 || (biome == 3 && i % 4 == 0))
                {
                    GrowTree(holder,pos,scale,random.Next(360),i%4,TreeKey(coordinate,"wild",i));
                    for(int j=0;j<4;j++) random.Next(360);
                }
                else
                {
                    forageObstacles.Add(new Vector2(x,z));
                    Material stone = biome == 1 ? art.Paint("#4A4D33") : art.Paint("#60584F");
                    art.Facet(holder, biome == 1 ? "Кочка" : "Шлак", pos + Vector3.up * .19f,
                        new Vector3(1.3f, .68f, .96f) * scale, stone).transform.localRotation = Quaternion.Euler(12, random.Next(360), 18);
                }
            }
            if(IsSketch)BuildSketchLandmark(holder,coordinate,origin);
            if(MetroAvailable)BuildMetroEntrances(holder,coordinate,origin);
            if(TerrainVersion>=4)BuildWildernessRuin(holder,coordinate,origin);
            if(TerrainVersion>=2)
            {
                AddSketchCanopy(holder,origin,coordinate,home || kind!=SiteKind.None);
                RemoveDistantCanopy(coordinate);
            }
            else AddGrove(holder,origin,coordinate,home || kind!=SiteKind.None);
            AddForage(holder,origin,coordinate,home || kind!=SiteKind.None);
            if(TerrainVersion>=2&&kind!=SiteKind.Laboratory)BuildBerryBushes(holder,origin,coordinate);
            samplingTile=false;
        }

        void BuildDevice(Transform chunk, FieldDevice device)
        {
            var holder = IndustrialArt.Group(chunk, "Полевой прибор", device.position - chunk.position);
            string key = "device/" + device.position;
            if(device.campfire){BuildFire(holder,device,key);return;}
            if(device.stove)
            {
                BuildStove(holder,device,key);
                return;
            }
            if(device.workbench)
            {
                holder.name="Верстак I уровня";
                holder.rotation=Quaternion.Euler(0,device.yaw,0);
                WorkbenchArt.Build(holder);
                holder.gameObject.layer=8;
                var solid=holder.gameObject.AddComponent<BoxCollider>();
                solid.center=new Vector3(0,.82f,0); solid.size=new Vector3(1.16f,1.64f,.66f);
                var use=game.Attach(holder,new Vector3(0,.92f,-.32f),"Верстак I уровня · открыть",ActionKind.Workbench,key,"tier1");
                use.GetComponent<SphereCollider>().radius=.58f;
                return;
            }
            holder.localRotation=Quaternion.Euler(0,device.yaw,0);
            SurvivalArt.Instrument(art,holder,device.department<0,true);
            if(device.department<0)
                game.Attach(holder,new Vector3(0,1.16f,-.36f),"Полевой терминал · читать запись",ActionKind.Station,key).Hold=.58f;
            else game.Attach(holder,new Vector3(0,1.21f,-.19f),"Полевой регистратор · "+Interior.Departments[device.department],
                ActionKind.Camera,key,"","",device.department).Hold=2.8f;
        }

        Mesh Terrain(Vector3 origin, Random random)
        {
            var vertices = new List<Vector3>(Grid * Grid * 6);
            var indices = new List<int>(Grid * Grid * 6);
            var colors = new List<Color>(Grid * Grid * 6);
            float step = Size / (float)Grid;
            var samples=groundSamples;
            sampleOrigin=origin;
            var detailedColors=TerrainVersion>=2?new Color[samples.Length]:null;
            var cover=detailedColors!=null?new Vector2[samples.Length]:null;
            var habitat=cover!=null?new List<Vector2>(Grid*Grid*6):null;
            for(int j=0;j<=Grid;j++)for(int i=0;i<=Grid;i++){
                int k=j*(Grid+1)+i;
                var vertex=Vertex(i*step,j*step,origin);samples[k]=vertex;
                if(detailedColors!=null){
                    var p=new Vector2(origin.x+vertex.x,origin.z+vertex.z);
                    Vector4 bio=Weights(vertex.x,vertex.z);
                    detailedColors[k]=SketchTint(p,Sketch.ReliefSoil(p,vertex.y,bio),out bareGround[k]);
                    cover[k]=new Vector2(bio.x+.51f*bio.y,bio.z);
                }
            }
            SampleFreshMeadow(origin);
            if(detailedColors!=null)for(int k=0;k<detailedColors.Length;k++)
                detailedColors[k].a=1-freshMeadow[k]/255f;
            for (int z = 0; z < Grid; z++)
            for (int x = 0; x < Grid; x++)
            {
                int vi=z*(Grid+1)+x;
                Vector3 a=samples[vi],b=samples[vi+1],c=samples[vi+Grid+1],d=samples[vi+Grid+2];
                if(detailedColors!=null){
                    IndustrialArt.AddTriangle(vertices,indices,a,c,b);IndustrialArt.AddTriangle(vertices,indices,b,c,d);
                    Color ac=detailedColors[vi],bc=detailedColors[vi+1],cc2=detailedColors[vi+Grid+1],dc=detailedColors[vi+Grid+2];
                    colors.Add(ac);colors.Add(cc2);colors.Add(bc);colors.Add(bc);colors.Add(cc2);colors.Add(dc);
                    habitat.Add(cover[vi]);habitat.Add(cover[vi+Grid+1]);habitat.Add(cover[vi+1]);
                    habitat.Add(cover[vi+1]);habitat.Add(cover[vi+Grid+1]);habitat.Add(cover[vi+Grid+2]);
                    continue;
                }
                float proximity = Mathf.Max(Mathf.Abs(a.x - 24), Mathf.Abs(a.z - 24));
                bool clearing = proximity < 14 && Mathf.Abs(d.y - a.y) < .001f;
                Color cc = clearing ? new Color(.35f, .35f, .31f) : SoilColors[BiomeIndex(origin.x + a.x, origin.z + a.z)];
                if(IsSketch)cc=SketchTint(new Vector2(origin.x+a.x+step*.5f,origin.z+a.z+step*.5f),cc);
                IndustrialArt.AddTriangle(vertices, indices, a, c, b);
                IndustrialArt.AddTriangle(vertices, indices, b, c, d);
                for (int triangle = 0; triangle < 2; triangle++)
                {
                    Color tint = cc * (.87f + .17f * (float)random.NextDouble());
                    tint.a=1-FreshAt(a.x+step*.5f,a.z+step*.5f);
                    for (int vertex = 0; vertex < 3; vertex++) colors.Add(tint);
                }
            }
            samplingTile=true;
            var mesh = new Mesh { name = "Рельеф Зоны" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.SetColors(colors);
            if(habitat!=null)mesh.SetUVs(1,habitat);
            mesh.RecalculateNormals();
            return mesh;
        }

        Vector3 Vertex(float x, float z, Vector3 origin) => new Vector3(x, Height(origin.x + x, origin.z + z), z);

        void BuildSite(Transform holder, Vector2Int cell, Vector3 center, SiteKind kind, bool home)
        {
            if(HasHiddenShops && kind==SiteKind.Store)return;
            var site = IndustrialArt.Group(holder, home ? "Пост Сектора 17" : kind.ToString(), center);
            string key = "zone/" + WorldLayout.Key(cell.x, cell.y);
            if (kind == SiteKind.Thermal)
            {
                for (int i = 0; i < 6; i++)
                {
                    var vent = new Vector3((i % 3 - 1) * 4, .45f, (i / 3) * 4);
                    art.Facet(site, "Термическая трещина", vent, new Vector3(1.9f, .7f, 1.2f), art.Red);
                    art.Lamp(site, vent + Vector3.up * .4f, new Color(.6f, .42f, 1), 4, 1.5f);
                    game.Attach(site, vent, "Термический образец", ActionKind.Sample, key + "/" + i, "195", "sample");
                    game.Hazard(site, vent, 1.05f, 14, false);
                }
                return;
            }

            if(!home && kind==SiteKind.Laboratory){BuildResearchBunker(site,key,cell);return;}
            bool warehouse = kind == SiteKind.Store;
            bool industrial = kind == SiteKind.Factory;
            Material panel = warehouse ? art.Paint("#294568") : art.Metal;
            float width = home ? 13 : 17;
            float depth = industrial ? 13 : 9;
            float y = industrial ? 5 : 3.9f;
            art.Box(site, "Площадка", new Vector3(0, .04f, 0), new Vector3(width + 4, .13f, depth + 5), art.Concrete, true);
            art.Box(site, "Стена", new Vector3(0, y * .5f, depth * .5f), new Vector3(width, y, .38f), panel, true);
            for (int n = -1; n <= 1; n += 2)
            {
                art.Box(site, "Боковой фасад", new Vector3(n * width * .5f, y * .5f, 0), new Vector3(.38f, y, depth), panel, true);
                float span = width * .5f - 1.12f;
                art.Box(site, "Ребристый фасад", new Vector3(n * (1.12f + span * .5f), y * .5f, -depth * .5f),
                    new Vector3(span, y, .36f), panel, true);
                for (int i = 1; i < 6; i++)
                    art.Box(site, "Стойка", new Vector3(n * i * (width / 12), y * .5f, -depth * .5f - .2f),
                        new Vector3(.12f, y, .18f), art.Beam,true);
                art.Facet(site, "Бак", new Vector3(n * (width * .5f + 1.5f), 1.5f, 2),
                    new Vector3(1.8f, 3, 1.8f), art.Beam, true);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var roof = art.Box(site, "Скат крыши", new Vector3(side * (width * .25f - .08f), y + .6f, 0),
                    new Vector3(width * .53f, .27f, depth + .64f), art.Beam, true);
                roof.transform.localRotation = Quaternion.Euler(0, 0, side * -13);
            }
            art.Box(site, "Перемычка шлюза", new Vector3(0, (y + 2.37f) / 2, -depth * .5f),
                new Vector3(2.26f, y - 2.37f, .36f), panel, true);
            art.Box(site, "Фронтон", new Vector3(0, y - .11f, -depth * .5f), new Vector3(width, .68f, .45f), art.Beam);
            art.Facet(site, "Чердак", new Vector3(0, y - .15f, 0),
                new Vector3(width * .985f, .68f + width * .058f, depth), art.Beam, false, art.Gable);
            art.Portal(site, new Vector3(0, .12f, -depth * .5f - .11f), warehouse ? art.White : art.Amber);
            art.Lamp(site, new Vector3(0, 2.9f, -depth * .5f - .65f), new Color(1, .63f, .29f), 9, 2.3f);
            string name = home ? "СЕКТОР 17 / ПОСТ" : warehouse ? "ОПТОВЫЙ СКЛАД" : industrial ? "ХИМИЧЕСКИЙ ЦЕХ" :
                kind == SiteKind.Laboratory ? "ВХОД В КОМПЛЕКС" : kind == SiteKind.Pump ? "НАСОСНАЯ" : "БЛОКПОСТ";
            art.Box(site, "Панель вывески", new Vector3(0, y - .27f, -depth * .5f - .35f),
                new Vector3(4.65f, .64f, .15f), art.Beam);
            IndustrialArt.Sign(site, name, new Vector3(0, y - .27f, -depth * .5f - .44f), .092f, new Color(.91f, .8f, .57f));
            art.SiteEquipment(site, kind, width, depth, y, home);
            for (int i = 0; i < 6; i++)
                art.Box(site, "Разметка подхода", new Vector3(i * .49f - 1.23f, .119f, -depth * .5f - 2),
                    new Vector3(.22f, .015f, .9f), art.Amber).transform.localRotation = Quaternion.Euler(0, -25, 0);

            if (warehouse || industrial)
            {
                var airlock = art.Box(site, "Входная дверь", new Vector3(0, 1.23f, -depth * .5f),
                    new Vector3(1.76f, 2.27f, .20f), panel, true);
                game.Attach(site, new Vector3(0, 1.2f, -depth * .5f - .25f), "Открыть вход", ActionKind.Enter,
                    key, "", "", (int)kind, airlock.GetComponent<Collider>());
            }
            else
            {
                Vector3 shelf = new Vector3(0, .12f, -1.6f);
                art.Crate(site, shelf, true);
                game.Attach(site, shelf + Vector3.up * .46f, home ? "Полевой верстак" : "Ящик припасов",
                    home ? ActionKind.Workbench : ActionKind.Supply, key, "", home ? "" : "kit");
                if (home)
                {
                    art.Box(site, "Терминал", new Vector3(0, .95f, 2.1f), new Vector3(1.8f, 1.7f, .53f), art.Beam, true);
                    art.Box(site, "Экран", new Vector3(0, 1.4f, 1.8f), new Vector3(1.16f, .37f, .058f), art.Green);
                    var terminal = game.Attach(site, new Vector3(0, 1.3f, 1.75f), "Архив и эвакуация", ActionKind.Dispatch, key);
                    terminal.Hold = 2.4f;
                }
            }
        }
    }
}
