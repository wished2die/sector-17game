using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Sector17
{
    internal sealed class RtDestination
    {
        internal readonly string Id,Label;
        internal readonly Vector3 Position,Approach;
        internal readonly bool Subsurface;
        internal readonly Interior Room;
        internal readonly ZoneWorld World;
        internal bool Indoor=>Room!=null;
        internal RtDestination(string id,string label,Vector3 position,Vector3 approach,ZoneWorld world,Interior room,bool below){
            Id=id;Label=label;Position=position;Approach=approach;World=world;Room=room;Subsurface=below;
        }
    }

    // A logical catalogue entry is independent of the lifetime of a chunk's GameObjects.
    internal sealed class RtCatalog
    {
        internal readonly Dictionary<string,RtDestination> Entries=new Dictionary<string,RtDestination>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> represented=new HashSet<string>(StringComparer.Ordinal);
        internal readonly ZoneWorld World;
        internal readonly Interior Room;
        internal RtCatalog(ZoneWorld w,Interior room=null){World=w;Room=room;}
        internal static string Loc(Vector3 p)=>Mathf.RoundToInt(p.x*10)+"_"+Mathf.RoundToInt(p.z*10);
        internal static string Slug(string s){
            unchecked{uint h=2166136261;foreach(char ch in s)h=(h^(uint)ch)*16777619;return h.ToString("x8",CultureInfo.InvariantCulture);}
        }
        static string Signature(string raw,Vector3 p)=>raw+"|"+Loc(p);
        internal void Mark(string raw,Vector3 p)=>represented.Add(Signature(raw,p));
        internal bool Represents(string raw,Vector3 p)=>represented.Contains(Signature(raw,p));
        internal void Add(string id,string label,Vector3 position,Vector3 approach,string raw=null,bool below=false){
            // No exterior destination advertises a place outside the playable map.
            // Interior rooms have their own coordinate space and are unaffected.
            if(Room==null && WorldBounds.Enabled(World.WorldLayoutVersion) &&
               (!WorldBounds.Contains(approach) || !WorldBounds.Contains(position)))return;
            Entries[id]=new RtDestination(id,label,position,approach,World,Room,below);
            if(raw!=null)represented.Add(Signature(raw,position));
        }
    }

    // Only the three new physical landmarks. The western city and SCP laboratory
    // are existing places with their own markers and travel commands.
    internal readonly struct PrototypeMapPlace
    {
        internal readonly int Anchor;
        internal readonly string Raw, Name, ShortName, Badge;
        internal readonly Color32 Ink;
        PrototypeMapPlace(int anchor,string raw,string name,string shortName,string badge,Color32 ink){
            Anchor=anchor;Raw=raw;Name=name;ShortName=shortName;Badge=badge;Ink=ink;
        }
        internal static readonly PrototypeMapPlace[] All={
            new PrototypeMapPlace(1,"proto_depot","Западный грузовой склад","Склад","Ск",new Color32(233,196,141,255)),
            new PrototypeMapPlace(3,"proto_forest","Восточный лесной кордон","Кордон","К",new Color32(158,207,167,255)),
            new PrototypeMapPlace(4,"proto_ridge","Горный наблюдательный пост","Горный пост","Г",new Color32(207,217,225,255))
        };
        // Map routes and console travel both end outside the southern opening.
        internal static Vector2 Approach(Vector2 center)=>center+Vector2.down*20f;
    }

    // Added only to an rt_ group; there are no per-frame callbacks or scene-wide searches.
    internal sealed class RtSpawnMarker : MonoBehaviour {}
    internal sealed class RtTrackingRoot : MonoBehaviour {internal ZoneWorld World;}
    internal sealed partial class ZoneWorld
    {
        struct RtSeen {internal string Raw;internal Vector3 Position;internal RtSeen(string s,Vector3 p){Raw=s;Position=p;}}
        readonly Dictionary<string,RtSeen> rtSeen=new Dictionary<string,RtSeen>(StringComparer.Ordinal);
        internal void SawRt(Transform node){
            // A physically attached research interior belongs to the interior layer, not the outdoor pad.
            if(node.GetComponentInParent<ResearchBlock>()!=null)return;
            string raw=node.name.Substring(StructureNames.Prefix.Length);
            if(raw.StartsWith("Полевой штаб ")||raw.StartsWith("Field base / ")||raw=="Courtyard and entrance"||
                raw=="Intake bunker"||raw=="Survey module"||raw=="Salvage workshop"||raw=="Wayfarer archive")return;
            var p=node.position;
            if(rtStatic==null||!rtStatic.Represents(raw,p))rtSeen[raw+"|"+RtCatalog.Loc(p)]=new RtSeen(raw,p);
        }

        static string CellId(Vector2Int c)=>c.x+"_"+c.y;
        RtCatalog rtStatic;
        readonly HashSet<Vector2Int> rtChecked=new HashSet<Vector2Int>();
        internal RtCatalog RtDirectory(Vector3 near){
            if(rtStatic==null){
                var c=new RtCatalog(this);
                AddRtSite(c,Vector2Int.zero,SiteKind.None);
                if(IsSketch){
                    foreach(var pt in Sites.Points)if(pt.Kind!=SiteKind.None)AddRtSite(c,pt.Cell,pt.Kind);
                    if(Sketch.Island!=null && Sketch.Island.Districts)for(int i=1;i<=3;i++){
                        var cell=Sites.Points[i].Cell;var axis=Sketch.Island.CityOut[i];
                        var pos=new Vector3((cell.x+.5f)*Size,0,(cell.y+.5f)*Size);
                        c.Add("rt_city_"+i,"Площадь · "+Sites.Points[i].Name,pos,pos+new Vector3(axis.x,0,axis.y)*41);
                    }
                    foreach(var cell in ResearchSites)AddRtSite(c,cell,SiteKind.Laboratory);
                    foreach(var kv in Sites.RtParcels){
                        var site=Sites.Points[kv.Value];if(site.Place==SketchPlace.Thermal)continue;
                        var pos=new Vector3(kv.Key.x*Size,0,kv.Key.y*Size);
                        c.Add("rt_district_"+CellId(kv.Key),"Район · "+site.Name+" ["+kv.Key.x+", "+kv.Key.y+"]",pos,pos+new Vector3(20,0,20),"Район · "+site.Name);
                    }
                    var indexed=new HashSet<Vector2Int>();
                    if(UrbanPlan!=null)foreach(var lot in UrbanPlan.Buildings){
                        var pt=Sites.Points[lot.City];var cell=lot.Parcel;
                        if(indexed.Add(cell)){
                            var origin=new Vector3(cell.x*Size,0,cell.y*Size);
                            c.Add("rt_block_"+CellId(cell),"Квартал · "+pt.Name+" ["+cell.x+", "+cell.y+"]",origin,origin+new Vector3(23,0,23),"Квартал V3 · "+pt.Name);
                        }
                        if(lot.Kind==UrbanBuildingKind.Rubble)continue;
                        var p=new Vector3(lot.Center.x,lot.Base+.015f,lot.Center.y);
                        var door=p+Quaternion.Euler(0,lot.Yaw,0)*new Vector3(0,0,-lot.Size.y*.5f-1.6f);
                        string name="Дом V3 · "+lot.Kind+" · "+lot.Id;
                        c.Add("rt_urban_"+lot.City+"_"+lot.Id,name+" ("+pt.Name+")",p,door,name);
                    }
                    if(HasHiddenShops)foreach(var plot in CityShops){
                        c.Add("rt_shop_"+CellId(plot.Cell),"Торговый павильон · "+retailTitles[plot.Variant]+" ("+Sites.Points[plot.SiteIndex].Name+")",plot.Center,plot.Front,"Торговый павильон");
                    }
                    foreach(var stop in Sites.Stops){
                        var at=StationDeckAt(stop,0);var side=new Vector3(stop.Platform.x-stop.Track.x,0,stop.Platform.y-stop.Track.y).normalized;
                        var raw="Платформа · "+stop.Name;
                        c.Add("rt_platform_"+stop.Index,raw,at,at+side*.7f,raw);
                        var hall=at+side*(BoardingHalfWidth+4f);var p=new Vector2(hall.x,hall.z);
                        if(Sketch.Water(p)>-7||Sketch.Rail(p)>-7||(TerrainVersion>=3&&SketchUrbanObstacle(p,1.3f)))continue;
                        hall.y=Ground(hall.x,hall.z);raw=stop.Index==9?"Узловой вокзал":"Железнодорожный зал ожидания";
                        c.Add("rt_station_"+stop.Index,raw+" · "+stop.Name,hall,hall-side*3,raw);
                    }
                    if(MetroAvailable){
                        PlanMetroSurface();foreach(var kv in metroSurface){
                            var stop=kv.Value;string place=MetroStopName(stop.Id),raw=(MetroWalkable?"МЕТРО • ":"Метро · ")+place;
                            c.Add("rt_metro_"+stop.Id,"Метро · "+place+" (вход)",stop.Center,stop.Street,raw);
                        }
                        if(MetroWalkable){
                            InitTube();var nodes=Metro.Nodes;
                            foreach(var b in tunnelIndex){
                                int n=b.Value[b.Value.Count/2];var a=nodes[n-1];var v=nodes[n]-a;var side=new Vector3(v.z,0,-v.x).normalized;
                                var walk=a+v*.5f+side*2.52f;var origin=new Vector3((b.Key.x+.5f)*TubeBlock,0,(b.Key.y+.5f)*TubeBlock);
                                c.Add("rt_tunnel_"+CellId(b.Key),"Перегон метро · "+b.Key,origin,walk,"Перегон метро · "+b.Key,true);
                            }
                        }
                    }
                    if(WorldLayoutVersion>=4)foreach(var place in PrototypeMapPlace.All){
                        var center=Sketch.PrototypeAnchor(place.Anchor);var approach=PrototypeMapPlace.Approach(center);
                        var origin=new Vector3(center.x,Ground(center.x,center.y),center.y);
                        var gate=new Vector3(approach.x,Ground(approach.x,approach.y),approach.y);
                        c.Add("rt_"+place.Raw,place.Name,origin,gate,place.Raw);
                    }
                    AddRtBridges(c);
                }
                AddAdditionalRt(c);
                AddRadtownAnnexDestinations(c);
                AddFreightTerminal(c);
                AddStorageDepot(c);
                AddReclamationDestination(c);
                rtStatic=c;
            }
            // Unbounded legacy and wilderness generators: index nearby real cells and retain every
            // previously discovered entry. A distant coordinate lookup can request its own cell below.
            var here=Coordinate(near);
            for(int z=-4;z<=4;z++)for(int x=-4;x<=4;x++)AddRtCell(here+new Vector2Int(x,z));
            foreach(var pair in rtSeen){var seen=pair.Value;
                if(rtStatic.Represents(seen.Raw,seen.Position))continue;
                // Older streamed cells may have been retired before the first console query.
                // Recover the same seed-based ID a remote host will resolve, not a local fallback.
                AddRtCell(Coordinate(seen.Position));
                if(rtStatic.Represents(seen.Raw,seen.Position))continue;
                string id="rt_obj_"+RtCatalog.Slug(seen.Raw)+"_"+RtCatalog.Loc(seen.Position);
                rtStatic.Add(id,seen.Raw,seen.Position,seen.Position,seen.Raw);
            }
            rtSeen.Clear();
            return rtStatic;
        }
        internal void AddRtCell(Vector2Int cell){
            if(rtStatic==null || (WorldBounds.Enabled(WorldLayoutVersion)&&!WorldBounds.ContainsCell(cell)) || !rtChecked.Add(cell))return;
            if(!IsSketch){var kind=WorldLayout.Site(seed,cell.x,cell.y);if(kind!=SiteKind.None)AddRtSite(rtStatic,cell,kind);}
            if(TerrainVersion>=4&&TryWildernessRuin(cell,out var s)){
                string label=WildernessArt.Title(s.Kind);
                if(!StructureNames.ForGroup(label).StartsWith(StructureNames.Prefix,StringComparison.Ordinal))return;
                var p=new Vector3(s.Center.x,Ground(s.Center.x,s.Center.y),s.Center.y);
                rtStatic.Add("rt_wild_"+CellId(cell),label,p,p+Quaternion.Euler(0,s.Yaw,0)*new Vector3(0,0,-s.Radius-.8f),label);
            }
        }
        void AddRtSite(RtCatalog c,Vector2Int cell,SiteKind kind){
            bool home=HasStarterBase && cell==Vector2Int.zero;
            if(!home&&(kind==SiteKind.None||kind==SiteKind.Thermal||(kind==SiteKind.Store&&HasHiddenShops)))return;
            var p=SiteCenter(cell.x,cell.y);string raw=home?"Пост Сектора 17":kind.ToString();
            string label=home?raw:kind==SiteKind.Laboratory?"Лаборатория SCP":kind==SiteKind.Store?"Магазин":kind==SiteKind.Factory?"Энергостанция":kind==SiteKind.Outpost?"Аванпост":"Насосная станция";
            var approach=home?Base:p+Vector3.back*(kind==SiteKind.Laboratory?16.8f:9f);
            c.Add(home?"rt_home":"rt_site_"+raw.ToLowerInvariant()+"_"+CellId(cell),label,p,approach,raw);
        }
        void AddRtBridges(RtCatalog c){
            for(int j=0;j<Sketch.Crossings.Count;j++){
                var bridge=Sketch.Crossings[j];
                var label=bridge.broken?"Разрушенный мост":bridge.rail?"Железнодорожный мост":"Мост";
                var span=bridge.span;var id="rt_bridge_"+(j+1);
                if(TerrainVersion<3){
                    var at=new Vector3(bridge.p.x,SketchRegion.WaterLevel+1.55f,bridge.p.y);
                    var dir=new Vector3(bridge.dir.x,0,bridge.dir.y);var land=at-dir*(bridge.broken?bridge.length*.36f:0);
                    c.Add(id,label+" №"+(j+1),at,land,label);continue;
                }
                if(span==null)continue;
                // BuildWideBridges emits one tagged root in each participating chunk, including ramps.
                // Use a real deck point in that chunk, never the chunk origin or the destroyed middle.
                var used=new HashSet<Vector2Int>();var first=true;
                void Run(float start,float end,bool deck){
                    if(end-start<.1f)return;
                    int count=Mathf.Max(1,Mathf.CeilToInt((end-start)/(deck?9f:6f)));
                    var a=span.At(start);
                    for(int i=1;i<=count;i++){
                        float hi=Mathf.Lerp(start,end,(float)i/count),lo=Mathf.Lerp(start,end,(float)(i-1)/count);
                        var b=span.At(hi);var center=(a+b)*.5f;a=b;var cell=SketchUrbanPlan.Cell(center);
                        if(!used.Add(cell))continue;
                        float t=(lo+hi)*.5f;
                        var at=new Vector3(center.x,WideDeckHeight(span,t,center),center.y);
                        var origin=new Vector3(cell.x*Size,0,cell.y*Size);
                        c.Add(first?id:id+"_"+CellId(cell),label+" №"+(j+1)+" ["+cell.x+", "+cell.y+"]",at,at);
                        // Mark the renderer's cell-origin alias without advertising a phantom destination.
                        c.Mark(label,origin);
                        first=false;
                    }
                }
                float half=BridgeStyleVersion>0?bridge.gapHalf:3;
                if(bridge.broken){Run(span.Low,bridge.midArc-half,true);Run(bridge.midArc+half,span.High,true);}else Run(span.Low,span.High,true);
                Run(span.Low-span.Ramp,span.Low,false);Run(span.High,span.High+span.Ramp,false);
            }
        }
    }
}
