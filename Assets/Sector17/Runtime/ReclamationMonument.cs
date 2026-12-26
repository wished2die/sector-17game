using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // One deterministic reclamation plant. Each physical parcel belongs to a distinct existing
    // stream chunk; no new scene, no root held alive outside the ordinary stream budget.
    internal sealed class ReclamationPuzzle : MonoBehaviour
    {
        internal GameObject Card,Fuse,Gate,PowerLamp;
        internal Light PowerLight;
        internal Light[] AdditionalPowerLights;
        internal Interaction CardUse,FuseUse,PowerUse,GateUse;
        internal void Refresh(SectorGame game)
        {
            if(Card)Card.SetActive(!game.ReclamationMarked("card"));
            if(Fuse)Fuse.SetActive(!game.ReclamationMarked("fuse"));
            bool powered=game.ReclamationMarked("power");
            if(PowerLamp)PowerLamp.SetActive(powered);
            if(PowerLight)PowerLight.enabled=powered;
            if(AdditionalPowerLights!=null)
                foreach(var light in AdditionalPowerLights)if(light)light.enabled=powered;
            if(Gate)Gate.SetActive(!game.ReclamationMarked("door"));
            if(PowerUse)PowerUse.Label=powered?"Питание восстановлено":"Установить предохранитель";
            if(GateUse)GateUse.Label=game.ReclamationMarked("door")?"Хранилище открыто":"Считыватель карты";
        }
    }

    internal sealed partial class ZoneWorld
    {
        internal const int ReclamationLayout=7;
        static readonly Vector2Int[] ReclamationOffsets={Vector2Int.zero,Vector2Int.up,Vector2Int.left,Vector2Int.right,Vector2Int.down};
        bool reclaimerPlanned,reclaimerAvailable;
        // The actual streamed vault only, not a planned/missing parcel or a
        // global city volume. Unity's destroyed-object semantics clear stale refs.
        ReclamationPuzzle reclaimerVault;
        internal float ReclamationVaultExposureWeight(Vector3 cameraPosition)
        {
            if(WorldLayoutVersion<ReclamationLayout||!reclaimerVault||!reclaimerVault.isActiveAndEnabled||
                !reclaimerVault.gameObject.activeInHierarchy||!reclaimerVault.Gate)return 0;
            var p=reclaimerVault.transform.InverseTransformPoint(cameraPosition);
            // Exact cavity of 13x11m solid walls (.30 thick) and roof underside 3.80m.
            // Fade only across the inside of the actual southern entrance.
            if(Mathf.Abs(p.x)>=6.35f||Mathf.Abs(p.z)>=5.35f||p.y<=.02f||p.y>=3.80f)return 0;
            return Mathf.SmoothStep(0,1,(p.z+5.35f)/1.20f);
        }
        Vector2Int reclaimerCell;
        readonly float[] reclaimDecks=new float[5],reclaimLows=new float[5];
        static Vector2 ReclaimCenter(Vector2Int cell)=>new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size);
        internal bool TryReclamationSite(out Vector3 center,out Vector3 approach)
        {
            PrepareReclamation();
            center=approach=default;
            if(!reclaimerAvailable)return false;
            var p=ReclaimCenter(reclaimerCell);
            center=new Vector3(p.x,reclaimDecks[0],p.y);
            // The western offset avoids the main control hall; no locked-room or roof teleport.
            var gate=p+new Vector2(-21,-20);
            approach=new Vector3(gate.x,Height(gate.x,gate.y),gate.y);
            return true;
        }
        const int ReclamationSurveyBudget=10000,ReclamationFineBudget=48;
        const float ReclamationStrictRelief=2.65f,ReclamationEngineeredRelief=4f,ReclamationRampGrade=.82f;
        struct ReclaimSurvey
        {
            internal bool Valid;
            internal float Low,High;
            internal int Rejection;
        }

        // Match the pre-faction terrain collider exactly. This is intentionally independent
        // of saved faction ownership/pads, which may be bound before a reloaded site's survey.
        float ReclamationNaturalGround(Vector2 p)
        {
            const float stride=Size/(float)Grid;
            float ax=Mathf.Floor(p.x/stride)*stride,az=Mathf.Floor(p.y/stride)*stride;
            float u=(p.x-ax)/stride,v=(p.y-az)/stride;
            float b=UnshapedFactionHeight(ax+stride,az),c=UnshapedFactionHeight(ax,az+stride);
            return u+v<=1?UnshapedFactionHeight(ax,az)*(1-u-v)+b*u+c*v:
                UnshapedFactionHeight(ax+stride,az+stride)*(u+v-1)+c*(1-u)+b*(1-v);
        }

        bool ReclamationClearPoint(Vector2 q)
        {
            Sketch.Sample(q,out float water,out float road,out float rail);
            return water<=-6&&road<=-6&&rail<=-8&&!SketchOccupied(q)&&!SketchUrbanObstacle(q,5)&&
                !RailRoadsideReserved(q,4)&&!RoadWreckReserved(q,4)&&(!MetroAvailable||!MetroEntranceReserved(q,5));
        }

        ReclaimSurvey SurveyReclamationCell(Vector2Int cell)
        {
            if(!WorldBounds.ContainsCell(cell)||Sites.Parcel(cell)>=0||ResearchParcel(cell)||
                radtownPlans.ContainsKey(cell)||TryWildernessRuin(cell,out _))
                return new ReclaimSurvey{Rejection=2};
            var p=ReclaimCenter(cell);
            float high=float.NegativeInfinity,low=float.PositiveInfinity;
            bool Add(Vector2 q)
            {
                if(!ReclamationClearPoint(q))return false;
                float h=UnshapedFactionHeight(q.x,q.y);
                if(float.IsNaN(h)||float.IsInfinity(h))return false;
                high=Mathf.Max(high,h);low=Mathf.Min(low,h);
                return true;
            }
            // Cheap early probes; the remaining exact coarse points are still evaluated.
            if(!Add(p))return new ReclaimSurvey{Rejection=3};
            for(int z=-20;z<=20;z+=10)
            for(int x=-20;x<=20;x+=10)
            {
                if((x!=0||z!=0)&&!Add(p+new Vector2(x,z)))return new ReclaimSurvey{Rejection=3};
                if(high-low>ReclamationEngineeredRelief||low<SketchRegion.WaterLevel+.5f)
                    return new ReclaimSurvey{Rejection=4};
            }
            var end=p+new Vector2(0,-22.6f);
            if(!Add(end))return new ReclaimSurvey{Rejection=3};
            float ramp=ReclamationNaturalGround(end);
            if(high-low>ReclamationEngineeredRelief||low<SketchRegion.WaterLevel+.5f||
                ramp<SketchRegion.WaterLevel+.5f)return new ReclaimSurvey{Rejection=4};
            if(high+.08f-ramp>4.1f*ReclamationRampGrade)return new ReclaimSurvey{Rejection=5};
            return new ReclaimSurvey{Valid=true,Low=low,High=high};
        }

        bool ConfirmReclamationTerrain(Vector2Int cell,float limit)
        {
            const float stride=Size/(float)Grid;
            for(int n=0;n<ReclamationOffsets.Length;n++)
            {
                var c=cell+ReclamationOffsets[n];var p=ReclaimCenter(c);
                float low=reclaimLows[n],high=reclaimDecks[n]-.08f;
                // All actual terrain vertices enclosing each 39x37m slab and 5m ramp
                // strip. The real terrain uses linear triangles, so a hidden high
                // vertex can never poke through a confirmed deck.
                for(int j=0;j<=Grid;j++)
                for(int i=0;i<=Grid;i++)
                {
                    float lx=i*stride-Size*.5f,lz=j*stride-Size*.5f;
                    if(!(Mathf.Abs(lx)<=21&&Mathf.Abs(lz)<=21)&&
                       !(Mathf.Abs(lx)<=4.5f&&lz<=-18&&lz>=-24))continue;
                    var q=p+new Vector2(lx,lz);
                    if(!ReclamationClearPoint(q))return false;
                    float h=UnshapedFactionHeight(q.x,q.y);
                    if(float.IsNaN(h)||float.IsInfinity(h))return false;
                    low=Mathf.Min(low,h);high=Mathf.Max(high,h);
                    if(high-low>limit||low<SketchRegion.WaterLevel+.5f)return false;
                }
                float deck=high+.08f;
                float rampGround=ReclamationNaturalGround(p+new Vector2(0,-22.6f));
                if(deck-rampGround>4.1f*ReclamationRampGrade)return false;
                for(int x=-1;x<=1;x++)
                for(int j=0;j<=4;j++)
                {
                    float t=j*.25f;
                    float floor=ReclamationNaturalGround(p+new Vector2(x*2.15f,Mathf.Lerp(-22.6f,-18.5f,t)));
                    float surface=Mathf.Lerp(rampGround,deck,t);
                    if(floor>surface+.12f||(j==0&&surface-floor>.25f))return false;
                }
                reclaimDecks[n]=deck;reclaimLows[n]=low;
            }
            return true;
        }

        // Confirm that natural ground outside the raised platforms connects all five
        // southern ramp approaches. No road/water/rail crossings, no flattening,
        // cardinal 3m grid edges checked at the actual 1.5m terrain midpoint.
        bool ReclamationPathsConnected(Vector2Int cell)
        {
            const int radius=25,n=radius*2+1;
            const float step=3;
            var center=ReclaimCenter(cell);
            var available=new sbyte[n*n];var heights=new float[n*n];var seen=new bool[n*n];
            var targets=new int[5];
            for(int i=0;i<ReclamationOffsets.Length;i++)
                targets[i]=(radius+ReclamationOffsets[i].y*16-8)*n+radius+ReclamationOffsets[i].x*16;
            Vector2 Point(int id)=>center+new Vector2((id%n-radius)*step,(id/n-radius)*step);
            bool Walk(int id)
            {
                if(available[id]!=0)return available[id]>0;
                var p=Point(id);
                bool clear=WorldBounds.Contains(p,2)&&ReclamationClearPoint(p);
                foreach(var offset in ReclamationOffsets)
                {
                    var q=p-ReclaimCenter(cell+offset);
                    if(Mathf.Abs(q.x)<20.2f&&Mathf.Abs(q.y)<19.2f){clear=false;break;}
                }
                float h=clear?UnshapedFactionHeight(p.x,p.y):0;
                clear&=!float.IsNaN(h)&&!float.IsInfinity(h)&&h>SketchRegion.WaterLevel+.5f;
                heights[id]=h;available[id]=(sbyte)(clear?1:-1);return clear;
            }
            if(!Walk(targets[0]))return false;
            var queue=new Queue<int>(n*n);queue.Enqueue(targets[0]);seen[targets[0]]=true;
            int[] offsets={-1,1,-n,n};
            while(queue.Count>0)
            {
                bool all=true;
                foreach(int target in targets)if(!seen[target]){all=false;break;}
                if(all)return true;
                int at=queue.Dequeue();var p=Point(at);
                foreach(int d in offsets)
                {
                    if((d==-1&&at%n==0)||(d==1&&at%n==n-1))continue;
                    int to=at+d;if(to<0||to>=seen.Length||seen[to]||!Walk(to))continue;
                    var mid=(p+Point(to))*.5f;
                    if(!ReclamationClearPoint(mid))continue;
                    float h=UnshapedFactionHeight(mid.x,mid.y);
                    if(Mathf.Abs(heights[at]-h)>1.5f*ReclamationRampGrade||
                        Mathf.Abs(heights[to]-h)>1.5f*ReclamationRampGrade)continue;
                    seen[to]=true;queue.Enqueue(to);
                }
            }
            return false;
        }

        static int ReclamationGcd(int a,int b){while(b!=0){int t=a%b;a=b;b=t;}return a;}
        internal void EnsureReclamationPrepared()=>PrepareReclamation();
        void PrepareReclamation()
        {
            if(reclaimerPlanned||!IsSketch||WorldLayoutVersion<ReclamationLayout)return;
            reclaimerPlanned=true;
            PrepareRadtownProposals();
            var random=new System.Random(unchecked(seed*31+704615));
            int minX=WorldBounds.MinX/Size+3,maxX=WorldBounds.MaxX/Size-3;
            int minZ=WorldBounds.MinZ/Size+3,maxZ=WorldBounds.MaxZ/Size-3;
            var unique=new HashSet<Vector2Int>();var candidates=new List<Vector2Int>(6000);
            var surveys=new Dictionary<Vector2Int,ReclaimSurvey>();
            int[] rejected=new int[9];int fine=0,paths=0,examined=0;
            void Add(Vector2Int c)
            {
                if(c.x>=minX&&c.x<maxX&&c.y>=minZ&&c.y<maxZ&&unique.Add(c))candidates.Add(c);
            }
            // Preserve the original deterministic random sequence and strict relief preference.
            for(int i=0;i<640;i++)Add(new Vector2Int(random.Next(minX,maxX),random.Next(minZ,maxZ)));
            int strictCount=candidates.Count;
            bool Candidate(Vector2Int cell,float limit)
            {
                examined++;
                var center=ReclaimCenter(cell);
                foreach(var site in Sites.Points)
                    if((ReclaimCenter(site.Cell)-center).sqrMagnitude<550f*550f){rejected[1]++;return false;}
                for(int n=0;n<ReclamationOffsets.Length;n++)
                {
                    var c=cell+ReclamationOffsets[n];
                    if(!surveys.TryGetValue(c,out var s))
                    {
                        if(surveys.Count>=ReclamationSurveyBudget){rejected[8]++;return false;}
                        s=SurveyReclamationCell(c);surveys.Add(c,s);
                    }
                    if(!s.Valid){rejected[s.Rejection]++;return false;}
                    if(s.High-s.Low>limit){rejected[4]++;return false;}
                    reclaimDecks[n]=s.High+.08f;reclaimLows[n]=s.Low;
                }
                if(fine>=ReclamationFineBudget){rejected[8]++;return false;}
                fine++;
                if(!ConfirmReclamationTerrain(cell,limit)){rejected[6]++;return false;}
                paths++;
                if(!ReclamationPathsConnected(cell)){rejected[7]++;return false;}
                reclaimerCell=cell;reclaimerAvailable=true;
                Debug.Log($"Reclamation survey seed={seed} accepted={cell} reliefLimit={limit:F2} candidates={examined} cells={surveys.Count} fine={fine} paths={paths} rejects site/parcel/protected/relief/ramp/fine/path/budget={string.Join("/",new[]{rejected[1],rejected[2],rejected[3],rejected[4],rejected[5],rejected[6],rejected[7],rejected[8]})}");
                return true;
            }
            for(int i=0;i<strictCount&&fine<12;i++)
                if(Candidate(candidates[i],ReclamationStrictRelief))return;

            // Road corridors are naturally graded by the existing terrain generator.
            // Survey deterministic parallel offsets far enough away for all five parcels.
            // These are candidates, not road exemptions; ordinary protection is still applied.
            foreach(var route in Sketch.Roads)
            {
                for(int i=1;i<route.Length&&candidates.Count<2400;i++)
                {
                    var a=route[i-1];var v=route[i]-a;float length=v.magnitude;
                    if(length<1)continue;
                    var normal=new Vector2(-v.y,v.x)/length;
                    int slices=Mathf.Max(1,Mathf.CeilToInt(length/96));
                    for(int j=0;j<slices&&candidates.Count<2400;j++)
                    {
                        var p=a+v*((j+.5f)/slices);
                        foreach(float distance in new[]{120f,168f,216f})
                        for(int side=-1;side<=1;side+=2)
                        {
                            var q=p+normal*(distance*side);
                            Add(new Vector2Int(Mathf.FloorToInt(q.x/Size),Mathf.FloorToInt(q.y/Size)));
                        }
                    }
                }
            }
            // Unique modular permutation avoids repeat random cells and surveys a broad
            // deterministic sample of the map with a hard work cap.
            int width=maxX-minX,total=width*(maxZ-minZ);
            int index=random.Next(total),stride=random.Next(1,total);
            while(ReclamationGcd(stride,total)!=1){stride++;if(stride>=total)stride=1;}
            for(int i=0;i<total&&candidates.Count<6000;i++)
            {
                Add(new Vector2Int(minX+index%width,minZ+index/width));
                index=(index+stride)%total;
            }
            // Stepped foundations can safely tolerate up to 4m natural total relief
            // provided the real 4.1m ramp stays under grade .82 and its whole width and
            // inter-parcel route pass exact checks. No grade/occupancy rule is waived.
            foreach(var cell in candidates)
            {
                if(surveys.Count>=ReclamationSurveyBudget||fine>=ReclamationFineBudget)break;
                if(Candidate(cell,ReclamationEngineeredRelief))return;
            }
            Debug.LogWarning($"Reclamation survey seed={seed} no safe candidate; candidates={examined} cells={surveys.Count} fine={fine} paths={paths} rejects site/parcel/protected/relief/ramp/fine/path/budget={string.Join("/",new[]{rejected[1],rejected[2],rejected[3],rejected[4],rejected[5],rejected[6],rejected[7],rejected[8]})}");
        }


        int ReclamationParcel(Vector2Int cell)
        {
            PrepareReclamation();
            if(!reclaimerAvailable)return -1;
            for(int i=0;i<ReclamationOffsets.Length;i++)if(cell==reclaimerCell+ReclamationOffsets[i])return i;
            return -1;
        }
        bool ReclamationAvoidAnnex(Vector2 p,float margin)
        {
            if(WorldLayoutVersion<ReclamationLayout)return false;
            PrepareRadtownProposals();
            foreach(var pair in radtownPlans)
            {
                var d=p-(new Vector2(pair.Key.x*Size,pair.Key.y*Size)+pair.Value.Center);
                if(Mathf.Abs(d.x)<pair.Value.Size.x*.5f+margin&&Mathf.Abs(d.y)<pair.Value.Size.y*.5f+margin)return true;
            }
            return false;
        }
        bool ReclamationReserved(Vector2 position,float margin=0)
        {
            PrepareReclamation();if(!reclaimerAvailable)return false;
            foreach(var d in ReclamationOffsets)
            {
                var delta=position-ReclaimCenter(reclaimerCell+d);
                if(Mathf.Abs(delta.x)<=22+margin&&Mathf.Abs(delta.y)<=22+margin)return true;
                if(Mathf.Abs(delta.x)<=3+margin&&delta.y>=-22.8f-margin&&delta.y<=-18+margin)return true;
            }
            return false;
        }
        void AddReclamationDestination(RtCatalog catalog)
        {
            if(TryReclamationSite(out var center,out var gate))
                catalog.Add("rt_reclamation","Комплекс переработки",center,gate,"rt_reclamation_plant");
        }
        static readonly string[] ReclaimLabels={"Диспетчерский корпус","Защищённое хранилище","Ремонтный склад","Электрощитовая","Резервуары"};
        void BuildReclamationParcel(Transform holder,Vector2Int cell,Vector3 origin)
        {
            int n=ReclamationParcel(cell);if(n<0)return;
            var p=ReclaimCenter(cell);
            var basePos=new Vector3(p.x-origin.x,reclaimDecks[n]-origin.y,p.y-origin.z);
            var parcel=IndustrialArt.Group(holder,"rt_reclamation_plant_"+n,basePos);
            var puzzle=parcel.gameObject.AddComponent<ReclamationPuzzle>();
            var concrete=art.ArchitecturePaint("CrackedConcrete",art.Concrete);
            var metal=art.ArchitecturePaint("RustSteel",art.Metal);
            var timber=art.ArchitecturePaint("WeatheredPlanks",art.Timber);
            var sheet=art.ArchitecturePaint("CorrugatedRust",art.Beam);
            var mats=new[]{concrete,sheet,timber,RadtownMaterialGenerator.GetMaterials()[3]};
            // Real foundation support and a shallow ramp on each entrance-facing side.
            float thickness=Mathf.Max(.35f,reclaimDecks[n]-reclaimLows[n]+.25f);
            art.Box(parcel,"Подпорная плита",new Vector3(0,-thickness*.5f,0),new Vector3(39,thickness,37),concrete,true);
            float front=Ground(p.x,p.y-22.6f)-reclaimDecks[n];
            var ramp=art.Box(parcel,"Въездной пандус",new Vector3(0,front*.5f-.14f,-20.55f),new Vector3(5,.28f,Mathf.Sqrt(4.1f*4.1f+front*front)),concrete,true);
            ramp.transform.localRotation=Quaternion.Euler(-Mathf.Atan2(-front,4.1f)*Mathf.Rad2Deg,0,0);
            art.Box(parcel,"Ведомственная табличка",new Vector3(-5,1.9f,-18.45f),new Vector3(6,1.05f,.12f),metal,true);
            for(int j=-1;j<=1;j+=2)art.Box(parcel,"Опора таблички",new Vector3(-5+j*2.7f,.9f,-18.45f),new Vector3(.13f,1.8f,.13f),metal,true);
            IndustrialArt.Sign(parcel,ReclaimLabels[n],new Vector3(-5,2,-18.53f),.21f,Color.white);
            if(n==1)
            {
                // A sealed 13x11 store with a real roof and four unbroken wall runs;
                // only the visible gate blocks the walkable entrance. Unlock survives stream-in.
                art.Box(parcel,"Задняя стенка",new Vector3(0,1.9f,5.5f),new Vector3(13,3.8f,.3f),sheet,true);
                for(int side=-1;side<=1;side+=2)
                {
                    art.Box(parcel,"Боковая стенка",new Vector3(side*6.5f,1.9f,0),new Vector3(.3f,3.8f,11.3f),sheet,true);
                    art.Box(parcel,"Фасад",new Vector3(side*3.82f,1.9f,-5.5f),new Vector3(5.36f,3.8f,.3f),sheet,true);
                }
                art.Box(parcel,"Перемычка",new Vector3(0,3.4f,-5.5f),new Vector3(2.28f,.8f,.3f),metal,true);
                art.Box(parcel,"Перекрытие",new Vector3(0,3.92f,0),new Vector3(13.45f,.24f,11.5f),sheet,true);
                // A single omnidirectional lamp 25cm from the ceiling mostly lit
                // the roof. Four genuine downward warm-neutral high-bay luminaires
                // distribute physical light to the vault floor and crates.
                puzzle.AdditionalPowerLights=new Light[5];
                for(int i=0;i<4;i++){
                    float side=i%2==0?-1f:1f, end=i<2?-1f:1f;
                    var position=new Vector3(side*3.25f,3.28f,end*2.65f);
                    art.Box(parcel,"High-bay fixture housing "+i,position+Vector3.up*.16f,
                        new Vector3(.66f,.19f,.44f),metal);
                    var node=IndustrialArt.Group(parcel,"Powered high-bay LED "+i,position);
                    node.localRotation=Quaternion.LookRotation(new Vector3(side*.29f,-1f,end*.20f),Vector3.forward);
                    var light=node.gameObject.AddComponent<Light>();
                    light.type=LightType.Spot;
                    var hd=HdrpWorldLighting.InitPunctual(light);
                    light.enabled=false;light.useColorTemperature=false;
                    light.color=new Color32(255,239,217,255);
                    light.spotAngle=150f;light.innerSpotAngle=125f;light.range=8.5f;
                    light.lightUnit=LightUnit.Lumen;light.enableSpotReflector=true;
                    light.intensity=18000f;light.shadows=LightShadows.Soft;
                    hd.shapeRadius=.12f;hd.volumetricDimmer=.08f;hd.includeForRayTracing=true;
                    hd.SetShadowResolutionOverride(false);hd.SetShadowResolutionLevel(1);
                    if(i==0)puzzle.PowerLight=light;else puzzle.AdditionalPowerLights[i-1]=light;
                }
                // Two lower suspended practical luminaires also illuminate the
                // vertical storage walls and crates, rather than four isolated pools.
                for(int i=0;i<2;i++){
                    var position=new Vector3(i==0?-3.20f:3.20f,2.85f,0);
                    art.Box(parcel,"Suspended utility light mount "+i,position+Vector3.up*.50f,
                        new Vector3(.075f,.81f,.075f),metal);
                    art.Box(parcel,"Suspended utility light shell "+i,position+Vector3.up*.105f,
                        new Vector3(.40f,.13f,.32f),metal);
                    var node=IndustrialArt.Group(parcel,"Powered utility globe "+i,position);
                    var light=node.gameObject.AddComponent<Light>();light.type=LightType.Point;
                    var hd=HdrpWorldLighting.InitPunctual(light);
                    light.enabled=false;light.useColorTemperature=false;light.color=new Color32(255,239,217,255);
                    light.range=5.2f;light.lightUnit=LightUnit.Lumen;light.intensity=6000f;
                    light.shadows=LightShadows.Soft;hd.shapeRadius=.12f;hd.volumetricDimmer=.04f;
                    hd.SetShadowResolutionOverride(false);hd.SetShadowResolutionLevel(0);
                    hd.includeForRayTracing=true;puzzle.AdditionalPowerLights[3+i]=light;
                }
                puzzle.Gate=art.Box(parcel,"Запираемая створка",new Vector3(0,1.5f,-5.5f),new Vector3(2.28f,3f,.23f),metal,true);
                var reader=art.Box(parcel,"Считыватель",new Vector3(1.34f,1.24f,-5.73f),new Vector3(.22f,.33f,.12f),metal,true);
                puzzle.GateUse=game.Attach(parcel,new Vector3(1.34f,1.24f,-5.93f),"Считыватель карты",ActionKind.Reclamation,"reclamation/door","door");
                reclaimerVault=puzzle;
                for(int j=0;j<4;j++)game.PlaceHouseCrate(parcel,new Vector3(j%2==0?-4.5f:4.5f,.04f,1.9f+j/2*2f),"rt_reclamation/v1/vault/"+j,seed^70400^j);
            }
            else if(n==4)
            {
                // Authored panel silhouettes on a circular tank. Bands, supports and pipes use
                // the existing geometry helpers with photographed reusable steel finish.
                for(int i=0;i<3;i++)
                {
                    var bottom=new Vector3(-11+11*i,.65f,3);
                    art.Pipe(parcel,bottom,bottom+Vector3.up*6.5f,7.6f,metal,true);
                    for(int j=0;j<3;j++)
                        art.Pipe(parcel,bottom+Vector3.up*(.35f+j*2.7f),bottom+Vector3.up*(.52f+j*2.7f),7.8f,sheet,false);
                    art.Pipe(parcel,bottom+Vector3.up*6.5f,bottom+Vector3.up*7.1f,5.7f,metal,false);
                    for(int j=-1;j<=1;j+=2)art.Box(parcel,"Бетонная опора",bottom+new Vector3(j*2.5f,-.35f,0),new Vector3(.8f,.7f,7.4f),concrete,true);
                    art.Pipe(parcel,bottom+new Vector3(0,1,-3.5f),bottom+new Vector3(0,1,-10),.38f,metal,true);
                    game.PlaceHouseCrate(parcel,bottom+new Vector3(0,-.59f,-7),"rt_reclamation/v1/tank/"+i,seed^70610^i);
                }
            }
            else
            {
                var hall=RadtownBuildingGenerator.Build(parcel,new RadtownBuildingSettings{
                    Seed=unchecked(seed+17041+n*97),Width=30,Depth=28,Floors=n==0?3:n==3?2:1,Decay=.46f,
                    Kind=n==3?RadtownBuildingKind.Administrative:RadtownBuildingKind.Industrial,
                    Shape=RadtownFootprint.Rectangle,Archetype=n==3?RadtownArchetype.Administration:RadtownArchetype.Factory
                },mats);
                // V7 only: match the ordinary F-ray solid layer without changing
                // trigger, specialized physics or existing interaction layers.
                foreach(var solid in hall.Root.GetComponentsInChildren<MeshCollider>(true))
                    if(solid.enabled&&!solid.isTrigger&&solid.sharedMesh&&solid.gameObject.layer==0)
                        solid.gameObject.layer=8;
                // Actual sockets generated inside rooms/accessible roof, not decorative marker-only loot.
                for(int level=0;level<Mathf.Min(4,hall.FloorCount+1);level++)
                {
                    RadtownLootSocket chosen=null;float best=1e9f;
                    foreach(var socket in hall.LootSockets)
                    {
                        var pt=parcel.InverseTransformPoint(socket.Marker.position);
                        var d=Mathf.Abs(pt.y-level*hall.FloorHeight);
                        if(d<best){best=d;chosen=socket;}
                    }
                    if(chosen!=null&&best<1.6f)game.PlaceHouseCrate(chosen.Marker,Vector3.zero,"rt_reclamation/v1/hall/"+n+"/"+level,
                        unchecked(seed+17333+n*19+level));
                }
                // Place physical key and fuse on the safe public apron, so a player cannot
                // get soft-locked by a procedural room obstacle or a dropped token.
                if(n==0||n==2)
                {
                    bool card=n==0;string item=card?"card":"fuse";
                    var stand=IndustrialArt.Group(parcel,card?"Стойка карты":"Стойка предохранителя",new Vector3(8,0,-15));
                    art.Box(stand,"Стол",new Vector3(0,.84f,0),new Vector3(1.3f,.18f,.8f),timber,true);
                    for(int j=-1;j<=1;j+=2)art.Box(stand,"Нога",new Vector3(j*.52f,.39f,0),new Vector3(.13f,.78f,.62f),metal,true);
                    var itemRoot=IndustrialArt.Group(stand,item,new Vector3(0,.97f,0));
                    art.Box(itemRoot,card?"Карта доступа":"Предохранитель",Vector3.zero,card?new Vector3(.135f,.022f,.086f):new Vector3(.25f,.095f,.095f),art.Green);
                    var use=game.Attach(itemRoot,Vector3.up*.12f,card?"Взять карту доступа":"Взять предохранитель",ActionKind.Reclamation,"reclamation/"+item,item);
                    if(card){puzzle.Card=itemRoot.gameObject;puzzle.CardUse=use;}
                    else {puzzle.Fuse=itemRoot.gameObject;puzzle.FuseUse=use;}
                }
                if(n==3)
                {
                    var cabinet=IndustrialArt.Group(parcel,"Сервисный щит",new Vector3(-8,0,-15));
                    art.Box(cabinet,"Корпус",Vector3.up*.96f,new Vector3(.85f,1.9f,.36f),metal,true);
                    puzzle.PowerLight=art.Lamp(cabinet,new Vector3(0,1.6f,-.5f),Color.green,2.4f,1.6f);
                    puzzle.PowerLamp=art.Box(cabinet,"Зелёный индикатор",new Vector3(0,1.4f,-.19f),new Vector3(.22f,.1f,.02f),art.Green);
                    puzzle.PowerUse=game.Attach(cabinet,new Vector3(0,1.08f,-.28f),"Установить предохранитель",ActionKind.Reclamation,"reclamation/power","power");
                }
            }
            puzzle.Refresh(game);
        }
    }

    internal sealed partial class SectorGame
    {
        static readonly string reclaimCard="rt_reclamation/v1/progress/card",reclaimFuse="rt_reclamation/v1/progress/fuse",reclaimPower="rt_reclamation/v1/progress/power",reclaimDoor="rt_reclamation/v1/progress/door";
        static string ReclaimToken(string part)=>part=="card"?reclaimCard:part=="fuse"?reclaimFuse:part=="power"?reclaimPower:reclaimDoor;
        int reclamationObserved=-1;
        static byte ReclamationBit(string part)=>part=="card"?(byte)1:part=="fuse"?(byte)2:part=="power"?(byte)4:part=="door"?(byte)8:(byte)0;
        internal byte ReclamationMask()
        {
            if(state==null||world==null||world.WorldLayoutVersion<ZoneWorld.ReclamationLayout)return 0;
            byte mask=0;
            if(collected.Contains(ReclaimToken("card")))mask|=1;
            if(collected.Contains(ReclaimToken("fuse")))mask|=2;
            if(collected.Contains(ReclaimToken("power")))mask|=4;
            if(collected.Contains(ReclaimToken("door")))mask|=8;
            return mask;
        }
        internal bool ReclamationMarked(string part)=>lanGuestWorld&&LanActive
            ?(lan.World.ReclamationProgress&ReclamationBit(part))!=0:collected.Contains(ReclaimToken(part));
        void RefreshGuestReclamation()
        {
            if(!lanGuestWorld||!LanActive||reclamationObserved==lan.World.ReclamationProgress||!generated)return;
            reclamationObserved=lan.World.ReclamationProgress;
            foreach(var p in generated.GetComponentsInChildren<ReclamationPuzzle>(true))p.Refresh(this);
        }
        void ActivateReclamation(Interaction action)
        {
            if(lanGuestWorld){Notice("Механизм управляется хозяином мира.");return;}
            if(action==null||world==null||world.WorldLayoutVersion<ZoneWorld.ReclamationLayout||
                action.GetComponentInParent<ReclamationPuzzle>()==null)return;
            string part=action.Code;
            if(part!="card"&&part!="fuse"&&part!="power"&&part!="door")return;
            if(ReclamationMarked(part)){Notice("Уже выполнено.");return;}
            if(part=="power"&&!ReclamationMarked("fuse")){Notice("Нужен предохранитель из ремонтного склада.");return;}
            if(part=="door"&&(!ReclamationMarked("card")||!ReclamationMarked("power")))
            {Notice("Карта доступа и питание обязательны.");return;}
            var key=ReclaimToken(part);
            var oldFound=state.found;
            collected.Add(key);
            state.found=new System.Collections.Generic.List<string>(collected);
            if(!WriteCurrentCheckpoint()){collected.Remove(key);state.found=oldFound;Notice("Не удалось сохранить действие.");return;}
            foreach(var p in generated.GetComponentsInChildren<ReclamationPuzzle>(true))p.Refresh(this);
            Sound("relay",.6f);
            Notice(part=="door"?"Хранилище открыто.":part=="power"?"Питание восстановлено.":part=="fuse"?"Предохранитель получен.":"Карта доступа получена.");
        }
    }
}
