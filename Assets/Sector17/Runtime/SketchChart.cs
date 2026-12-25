using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static readonly Color32 AtlasGrid=new Color32(223,143,69,255), AtlasRiver=new Color32(85,163,181,255),
            AtlasBank=new Color32(47,94,105,255), AtlasRoad=new Color32(243,168,75,255),AtlasRail=new Color32(195,101,63,255);
        static readonly Color32 AtlasSurveyRoad=new Color32(189,192,193,255);
        readonly System.Collections.Generic.List<Rect> atlasSurveyLabels=new System.Collections.Generic.List<Rect>(32);
        int atlasZoom;
        SketchRegion atlasLast;
        string atlasPinLabel;
        Vector3 atlasPinPosition;
        Vector2 atlasCenter, atlasTargetCenter, atlasImageCenter;
        float atlasScale,atlasTargetScale,atlasImageScale,atlasBakeAt,atlasAnimationAt;
        bool atlasManual,atlasDrag;
        bool BoundedAtlas=>world!=null && WorldBounds.Enabled(world.WorldLayoutVersion);
        Vector2 AtlasOverview=>BoundedAtlas?(WorldBounds.Min+WorldBounds.Max)*.5f:world?.Sketch?.Island!=null?world.Sketch.Island.Center:SketchRegion.FromPixel(504,383);
        float AtlasInitialScale(int zoom)=>zoom==0?(BoundedAtlas?Mathf.Max(WorldBounds.Size.x/338f,WorldBounds.Size.y/224f):world?.Sketch?.Island!=null?52f:3.72f*SketchRegion.MetersPerPixel):zoom==1?3.64f:.86f;

        // Keep the entire physical rectangle visible on overview. At closer zoom,
        // allow a smooth pan up to the edge, never into unplayable terrain.
        Vector2 FrameAtlasCenter(Vector2 requested,float mpp)
        {
            if(!BoundedAtlas)return requested;
            var middle=(WorldBounds.Min+WorldBounds.Max)*.5f;
            var travel=Vector2.Max(Vector2.zero,WorldBounds.Size*.5f-new Vector2(170,113)*mpp);
            return new Vector2(Mathf.Clamp(requested.x,middle.x-travel.x,middle.x+travel.x),
                               Mathf.Clamp(requested.y,middle.y-travel.y,middle.y+travel.y));
        }
        float AtlasMpp => atlasManual?atlasScale:AtlasInitialScale(atlasZoom);
        Vector3 NavigationPoint => TryFactionPinLabel(out _)?landmark:world.Sketch!=null && pinned && atlasPinLabel!=null ? atlasPinPosition : tracked==SiteKind.None ? world.Post:landmark;
        string NavigationText => TryFactionPinLabel(out var warLabel)?warLabel:world.Sketch!=null && pinned && atlasPinLabel!=null ? atlasPinLabel:world.HasHiddenShops && tracked==SiteKind.Store ? world.Sites.Points[1].Name : SiteLabels[(int)tracked];
        readonly struct AtlasSpot
        {
            public readonly string Name,Badge; public readonly Vector2 P,Goal; public readonly Color Color;public readonly SiteKind Kind;public readonly string ShortName;
            public AtlasSpot(string name,string badge,Vector2 xz,Color c,SiteKind k=SiteKind.None,string shortName=null,Vector2? goal=null){
                Name=name;Badge=badge;P=xz;Color=c;Kind=k;ShortName=shortName;Goal=goal??xz;
            }
        }
        AtlasSpot[] atlasSpots;
        Vector2 AtlasTex(Vector2 w) => (w-atlasCenter)/AtlasMpp+new Vector2(170,113);
        Vector2 AtlasGui(Vector2 w) {var p=AtlasTex(w);return new Vector2(MapBox.x+p.x*2,MapBox.yMax-p.y*2);}
        static Vector2 FlatPoint(Vector3 v)=> new Vector2(v.x,v.z);
        static Color PlaceHue(SketchPlace k){
            if(SketchSites.IsCity(k))return new Color32(236,191,143,255);
            if(k==SketchPlace.Village||k==SketchPlace.Refuge||k==SketchPlace.Hamlet||k==SketchPlace.Relay)return new Color32(175,201,146,255);
            if(k==SketchPlace.Halt||k==SketchPlace.Station)return new Color32(199,180,158,255);
            return new Color32(238,200,112,255);
        }
        // The uGUI map renders an optional grid of its own; its baked terrain must stay line-free.
        void SketchChart(bool drawGrid = true)
        {
            var sc=world.Sketch;var urban=world.UrbanPlan;
            if(atlasLast!=sc){atlasLast=sc;atlasZoom=0;atlasPinLabel=null;atlasManual=false;atlasDrag=false;}
            if(mapImage==null)mapImage=new Texture2D(340,226,TextureFormat.RGBA32,false){name="Полевой атлас",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var me=FlatPoint(ExteriorPoint);
            if(!atlasManual)atlasCenter=FrameAtlasCenter(atlasZoom==0?AtlasOverview:me,AtlasMpp);
            int width=mapImage.width,height=mapImage.height;
            var px=new Color32[width*height];float mpp=AtlasMpp;
            atlasImageCenter=atlasCenter;atlasImageScale=mpp;
            Color32 steppe=new Color32(51,37,29,255), forest=new Color32(21,29,26,255), hill=new Color32(153,86,42,255),sea=new Color32(28,70,83,255);
            // Coarse relief and plant cover; fine vector features below use the exact streamed world curves.
            for(int j=0;j<height;j+=2)for(int i=0;i<width;i+=2){
                var pos=atlasCenter+new Vector2(i-170,j-113)*mpp;
                if(BoundedAtlas && !WorldBounds.Contains(pos)){
                    if(pos.x+mpp<WorldBounds.MinX||pos.x>WorldBounds.MaxX||pos.y+mpp<WorldBounds.MinZ||pos.y>WorldBounds.MaxZ)continue;
                    pos=WorldBounds.Clamp(pos);
                }
                float h=world.Height(pos.x,pos.y);
                var color=Color32.Lerp(Color32.Lerp(steppe,forest,sc.Forest(pos)),hill,sc.Mountain(pos));
                if(sc.Island!=null){
                    float climate=sc.Island.Exposure(pos);
                    color=Color32.Lerp(color,climate>0?new Color32(161,134,96,255):new Color32(67,110,91,255),Mathf.Abs(climate)*.45f);
                }
                float noise=(WorldLayout.Hash(state.seed,Mathf.FloorToInt(pos.x/6),Mathf.FloorToInt(pos.y/6),722)%17)-8f;
                float shade=Mathf.Clamp((h-7)*.30f,-7,11)+noise*.16f;
                color=new Color32((byte)Mathf.Clamp(color.r+shade,0,255),(byte)Mathf.Clamp(color.g+shade,0,255),(byte)Mathf.Clamp(color.b+shade,0,255),255);
                if(h>15 && Mathf.Repeat(h,4)<.68f)color=Color32.Lerp(color,hill,.50f);
                int parcel=world.Sites.Parcel(new Vector2Int(Mathf.FloorToInt(pos.x/48),Mathf.FloorToInt(pos.y/48)));
                if(urban!=null && atlasZoom>0 && urban.Footprint(pos,mpp*.5f))
                    color=Color32.Lerp(color,new Color32(255,157,72,255),.76f);
                else if(parcel>=0 && ((urban==null || atlasZoom==0)&&SketchSites.IsCity(world.Sites.Points[parcel].Place)||world.Sites.Points[parcel].Place==SketchPlace.Village))
                    color=Color32.Lerp(color,new Color32(220,120,49,255),.58f);
                if(sc.Water(pos)>0)color=sea;
                float grid=mpp>12?768:mpp>3?192:48;
                if(drawGrid && (Mathf.Repeat(pos.x,grid)<mpp || Mathf.Repeat(pos.y,grid)<mpp))color=Color32.Lerp(color,AtlasGrid,.21f);
                for(int yy=j;yy<Mathf.Min(j+2,height);yy++)for(int xx=i;xx<Mathf.Min(i+2,width);xx++)px[yy*width+xx]=color;
            }
            void Disk(Vector2 v,float rad,Color32 col){
                if(v.x< -rad || v.x>width+rad || v.y< -rad || v.y>height+rad)return;
                int x0=Mathf.Max(0,Mathf.FloorToInt(v.x-rad)),x1=Mathf.Min(width-1,Mathf.CeilToInt(v.x+rad)),
                    y0=Mathf.Max(0,Mathf.FloorToInt(v.y-rad)),y1=Mathf.Min(height-1,Mathf.CeilToInt(v.y+rad));
                for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                    float a=rad+.48f-Vector2.Distance(v,new Vector2(x,y));
                    if(a>0)px[y*width+x]=Color32.Lerp(px[y*width+x],col,Mathf.Clamp01(a));
                }
            }
            void Trace(Vector2 a,Vector2 b,float radius, Color32 col) {
                a=AtlasTex(a);b=AtlasTex(b);
                if(Mathf.Max(a.x,b.x)<-5||Mathf.Min(a.x,b.x)>width+5||Mathf.Max(a.y,b.y)<-5||Mathf.Min(a.y,b.y)>height+5)return;
                int n=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)*1.5f));
                for(int t=0;t<=n;t++)Disk(Vector2.Lerp(a,b,t/(float)n),radius,col);
            }
            void Paths(Vector2[][] lines,Color32 c,float rad) {foreach(var l in lines)for(int t=1;t<l.Length;t++)Trace(l[t-1],l[t],rad,c);}
            if(urban!=null)foreach(var street in urban.Streets)
                if(atlasZoom>0 || street.Main)Trace(street.A,street.B,Mathf.Max(.32f,street.Width/(2*mpp)),sc.WorldLayoutVersion>=4?(street.Main?AtlasSurveyRoad:new Color32(136,142,145,255)):(street.Main?new Color32(187,167,132,255):new Color32(136,128,106,255)));
            Paths(sc.Roads,sc.WorldLayoutVersion>=4?AtlasSurveyRoad:AtlasRoad,Mathf.Max(.53f,1.55f/mpp));Paths(sc.Boundary,AtlasRail,Mathf.Max(.78f,1.05f/mpp));
            foreach(var l in sc.Boundary)for(int t=2;t<l.Length;t+=2){var v=l[t]-l[t-1];var perp=new Vector2(-v.y,v.x).normalized*mpp*1.35f;Trace(l[t]-perp,l[t]+perp,.47f,AtlasRail);}
            for(int k=0;k<sc.Rivers.Length;k++){var l=sc.Rivers[k];float r=sc.RiverWidths[k]/mpp;for(int t=1;t<l.Length;t++){Trace(l[t-1],l[t],Mathf.Max(1,r+.29f),AtlasBank);Trace(l[t-1],l[t],Mathf.Max(.62f,r-.19f),AtlasRiver);}}
            foreach(var span in sc.Crossings){
                var v=span.dir*(span.length*.5f);
                Trace(span.p-v,span.p+v,span.broken?1.0f:1.55f,span.broken?new Color32(105,65,57,255):new Color32(55,59,50,255));
                if(!span.broken)Trace(span.p-v,span.p+v,.72f,new Color32(242,218,168,255));
            }
            DrawMetroAtlasLine(Trace);BuildMetroAtlasStops();
            if(BoundedAtlas){
                // Mask after tracing, so even rivers or roads continuing into the
                // backdrop cannot look like playable land or take a waypoint.
                var lo=AtlasTex(WorldBounds.Min);var hi=AtlasTex(WorldBounds.Max);
                var edge=new Color32(172,159,123,255);var outside=new Color32(16,21,21,255);
                int x0=Mathf.CeilToInt(lo.x),x1=Mathf.FloorToInt(hi.x),y0=Mathf.CeilToInt(lo.y),y1=Mathf.FloorToInt(hi.y);
                for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                    if(x<x0||x>x1||y<y0||y>y1)px[y*width+x]=outside;
                    else if(x==x0||x==x1||y==y0||y==y1)px[y*width+x]=edge;
                }
            }
            mapImage.SetPixels32(px);mapImage.Apply();
            BuildAtlasPlaces(true);
        }

        // Both maps share source locations; only the classic atlas needs IMGUI hit rectangles.
        // The vector survey can index places without rasterizing the entire legacy chart.
        void BuildAtlasPlaces(bool projectGui)
        {
            var sc=world.Sketch;
            int len=world.Sites.Points.Length;
            bool broken=sc.Crossings.Exists(q=>q.broken);
            int originalCount=len+1+(broken?1:0)+world.ResearchSites.Count;
            atlasSpots=new AtlasSpot[originalCount+(sc.WorldLayoutVersion>=4?PrototypeMapPlace.All.Length:0)];
            if(projectGui) chartMarks.Clear();
            for(int i=0;i<len;i++){var pt=world.Sites.Points[i];if(pt.Place==SketchPlace.Base&&!world.HasStarterBase)continue;var w=pt.Place==SketchPlace.Base?world.Post:world.SiteCenter(pt.Cell.x,pt.Cell.y);
                var role=world.HasHiddenShops && pt.Kind==SiteKind.Store ? SiteKind.None : pt.Kind;
                atlasSpots[i]=new AtlasSpot(pt.Name,pt.Badge,FlatPoint(w), PlaceHue(pt.Place),role);
                if(projectGui){var uv=AtlasGui(FlatPoint(w));if(MapBox.Contains(uv))chartMarks.Add(new ChartMark{World=w,Point=uv,Kind=role});}
            }
            foreach(var stop in world.Sites.Stops){
                var pt=world.Sites.Points[stop.Index];atlasSpots[stop.Index]=new AtlasSpot(pt.Name,pt.Badge,stop.Platform,PlaceHue(pt.Place),pt.Kind);
            }
            atlasSpots[len]=new AtlasSpot("Озеро","≈",sc.Lake,AtlasRiver);
            if(broken)atlasSpots[len+1]=new AtlasSpot("Разрушенный мост","×",sc.BrokenBridge,new Color32(244,145,108,255));
            for(int i=0;i<world.ResearchSites.Count;i++)
            {
                var cell=world.ResearchSites[i];
                var w=world.SiteCenter(cell.x,cell.y);
                atlasSpots[len+1+(broken?1:0)+i]=new AtlasSpot("Комплекс "+(i+2).ToString("00"),"Л",FlatPoint(w),Signal,SiteKind.Laboratory);
                if(projectGui){var uv=AtlasGui(FlatPoint(w));if(MapBox.Contains(uv))chartMarks.Add(new ChartMark{World=w,Point=uv,Kind=SiteKind.Laboratory});}
            }
            if(sc.WorldLayoutVersion>=4)for(int i=0;i<PrototypeMapPlace.All.Length;i++){
                var place=PrototypeMapPlace.All[i];var center=sc.PrototypeAnchor(place.Anchor);
                atlasSpots[originalCount+i]=new AtlasSpot(place.Name,place.Badge,center,place.Ink,SiteKind.None,place.ShortName,PrototypeMapPlace.Approach(center));
            }
            if(!world.HasStarterBase)atlasSpots=System.Array.FindAll(atlasSpots,s=>s.Name!=null);
        }

        // Try adjacent positions without painting a new caption over a station, an older
        // location or an existing caption. If crowded, the badge still has a full hover name.
        void SurveyCaption(AtlasSpot spot,Vector2 pin,float r)
        {
            float w=8.6f*spot.ShortName.Length+9f;
            for(int side=0;side<4;side++){
                var pos=side==0?new Vector2(pin.x+r+3,pin.y-9):side==1?new Vector2(pin.x-r-w-3,pin.y-9):
                    side==2?new Vector2(pin.x-w*.5f,pin.y-r-20):new Vector2(pin.x-w*.5f,pin.y+r+2);
                var rect=new Rect(pos,new Vector2(w,18));
                if(rect.xMin<MapBox.x+3||rect.xMax>MapBox.xMax-3||rect.yMin<MapBox.y+3||rect.yMax>MapBox.yMax-3)continue;
                bool free=true;
                foreach(var prior in atlasSurveyLabels)if(rect.Overlaps(prior)){free=false;break;}
                if(!free)continue;
                foreach(var other in atlasSpots){
                    var p=AtlasGui(other.P);if(rect.Overlaps(new Rect(p.x-10,p.y-10,20,20))){free=false;break;}
                }
                if(!free)continue;
                foreach(var metro in atlasMetroSpots){
                    var p=AtlasGui(metro.Position);if(rect.Overlaps(new Rect(p.x-27,p.y-25,54,50))){free=false;break;}
                }
                if(!free)continue;
                atlasSurveyLabels.Add(rect);Fill(rect,new Color(.07f,.09f,.08f,.86f));Label(rect.x+3,rect.y-3,rect.width-3,24,spot.ShortName,small,Ink);break;
            }
        }

        void SetAtlasView(Vector2 center,float scale)
        {
            if(!atlasManual)
            {
                atlasScale=AtlasInitialScale(atlasZoom);
                atlasTargetCenter=atlasCenter;
                atlasTargetScale=atlasScale;
                atlasManual=true;
            }
            atlasTargetCenter=FrameAtlasCenter(center,scale);
            atlasTargetScale=scale;
            atlasZoom=scale>12?0:scale>1.8f?1:2;
            atlasBakeAt=Time.unscaledTime+.18f;
        }

        Vector2 AtlasWorld(Vector2 point,float scale)=>new Vector2(point.x-MapBox.center.x,MapBox.center.y-point.y)*(scale*.5f);

        void SetAtlasPin(Vector2 point,string name,SiteKind kind)
        {
            if(BoundedAtlas && !WorldBounds.Contains(point))return;
            pinnedWarBase=-1;atlasPinLabel=name;
            atlasPinPosition=new Vector3(point.x,world.Height(point.x,point.y),point.y);
            landmark=atlasPinPosition;tracked=kind;pinned=true;
            Sound("relay",.27f);
        }

        void HandleAtlasView()
        {
            var e=Event.current;
            if(e.type==EventType.ScrollWheel && MapBox.Contains(e.mousePosition))
            {
                float previous=AtlasMpp;
                float next=Mathf.Clamp((atlasManual?atlasTargetScale:previous)*Mathf.Pow(1.13f,e.delta.y),.56f,AtlasInitialScale(0));
                SetAtlasView(atlasCenter+AtlasWorld(e.mousePosition,previous-next),next);
                e.Use();
            }
            else if(e.type==EventType.MouseDown && e.button==2 && MapBox.Contains(e.mousePosition))
            {
                atlasDrag=true;e.Use();
            }
            else if(e.type==EventType.MouseDrag && e.button==2 && atlasDrag)
            {
                SetAtlasView((atlasManual?atlasTargetCenter:atlasCenter)+new Vector2(-e.delta.x,e.delta.y)*(AtlasMpp*.5f),AtlasMpp);
                e.Use();
            }
            else if(e.type==EventType.MouseUp && e.button==2 && atlasDrag){atlasDrag=false;e.Use();}
            else if(e.type==EventType.MouseDown && e.button==1 && MapBox.Contains(e.mousePosition))
            {
                SetAtlasPin(atlasCenter+AtlasWorld(e.mousePosition,AtlasMpp),"Полевая метка",SiteKind.None);
                e.Use();
            }
            if(e.type!=EventType.Repaint || !atlasManual)return;
            float now=Time.unscaledTime;
            float blend=1-Mathf.Exp(-16*Mathf.Clamp(now-atlasAnimationAt,.008f,.065f));
            atlasAnimationAt=now;
            atlasScale=Mathf.Lerp(atlasScale,atlasTargetScale,blend);
            atlasCenter=FrameAtlasCenter(Vector2.Lerp(atlasCenter,atlasTargetCenter,blend),atlasScale);
            bool redraw=Mathf.Abs(atlasScale-atlasImageScale)>atlasScale*.05f ||
                (atlasCenter-atlasImageCenter).sqrMagnitude>atlasScale*atlasScale*12;
            if(redraw && now>=atlasBakeAt){SketchChart();atlasBakeAt=now+.26f;}
        }

        void SketchMapScreen()
        {
            if(atlasSpots==null) SketchChart();
            Frame("Карта Зоны","ПОЛЕВОЙ АТЛАС   /   СИД "+state.seed);
            HandleAtlasView();
            Fill(MapBox,new Color(.064f,.044f,.04f));
            float ratio=atlasImageScale/AtlasMpp;
            Vector2 tileCenter=AtlasGui(atlasImageCenter)-MapBox.position;
            Vector2 tileSize=MapBox.size*ratio;
            GUI.BeginGroup(MapBox);
            GUI.DrawTexture(new Rect(tileCenter-tileSize*.5f,tileSize),mapImage);
            if(pinned)
            {
                var a=AtlasGui(FlatPoint(ExteriorPoint))-MapBox.position;
                var b=AtlasGui(FlatPoint(NavigationPoint))-MapBox.position;
                var dir=(b-a).normalized;
                float distance=Vector2.Distance(a,b);
                float mid=Vector2.Dot(MapBox.size*.5f-a,dir);
                for(float d=Mathf.Max(0,mid-420);d<Mathf.Min(distance,mid+420);d+=13)
                    Segment(a+dir*d,a+dir*Mathf.Min(distance,d+7),1.6f,Signal);
            }
            GUI.EndGroup();
            for(int tick=0;tick<34;tick++)
                Fill(new Rect(MapBox.x+tick*20,MapBox.y,1,tick%5==0?11:5),Signal);
            string[] major={"Стартовый пост","Город 1","Город 2","Город 3","Деревня",null,null,"Лаборатория","Энергостанция"};
            var me=FlatPoint(ExteriorPoint);
            int hover=-1;bool survey=world.WorldLayoutVersion>=4;
            if(survey){
                atlasSurveyLabels.Clear();int count=LayoutWarMarkers(true);
                for(int i=0;i<count;i++)atlasSurveyLabels.Add(warMarkerRect[i]);
            }
            for(int i=0;i<atlasSpots.Length;i++){
                var spot=atlasSpots[i];if(BoundedAtlas&&!WorldBounds.Contains(spot.P))continue;
                var p=AtlasGui(spot.P);if(!MapBox.Contains(p)) continue;
                bool majorMark=i<=4||i==7||i==8;
                bool facility=spot.Kind==SiteKind.Laboratory;
                float radius=majorMark||facility||spot.ShortName!=null?9.5f:6.7f;
                var area=new Rect(p.x-radius,p.y-radius,2*radius,2*radius);
                bool highlight=area.Contains(Event.current.mousePosition);if(highlight)hover=i;
                Fill(area,highlight?Color.white:spot.Color); Fill(new Rect(area.x+1.4f,area.y+1.4f,area.width-2.8f,area.height-2.8f),new Color(.12f,.15f,.14f,.97f));
                if(majorMark||facility||highlight||spot.ShortName!=null||spot.Badge=="×"||atlasZoom>0)Label(p.x-13,p.y-13,26,26,spot.Badge,centered,spot.Color);
                if(!highlight && ((majorMark && (atlasZoom>0 || major[i]!=null)) || facility && atlasZoom>0)){
                    string label=majorMark?(major[i]??spot.Name):spot.Name;float w=8.6f*label.Length+9;
                    float left=p.x+radius+2; if(left+w>MapBox.xMax-4)left=p.x-radius-w-2;
                    var box=new Rect(left,p.y-9,w,18);if(survey)atlasSurveyLabels.Add(box);Fill(box,new Color(.07f,.09f,.08f,.82f));Label(box.x+3,box.y-3,box.width-3,24,label,small,Ink);
                }
                if(spot.ShortName!=null && !highlight)SurveyCaption(spot,p,radius);
                if(GUI.Button(area,GUIContent.none,GUIStyle.none)){
                    SetAtlasPin(spot.Goal,spot.Name,spot.Kind);
                }
            }
            // Locomotives come from the live simulation; the atlas texture itself is not regenerated here.
            var traffic=world.RailTraffic;
            if(traffic!=null)for(int train=0;train<SketchRailTraffic.TrainCount;train++){
                var engine=traffic.Engine(train);if(engine==null||(BoundedAtlas&&!WorldBounds.Contains(engine.position)))continue;var at=AtlasGui(FlatPoint(engine.position));if(!MapBox.Contains(at))continue;
                Color light=new Color32(109,232,218,255);
                Fill(new Rect(at.x-4,at.y-3,8,7),Dark);Fill(new Rect(at.x-3,at.y-2,6,4),light);
                var dir=engine.forward;var tip=at+new Vector2(dir.x,-dir.z).normalized*6;
                Segment(at,tip,1.5f,light);
            }
            string hoverMetro=DrawMetroAtlasStops(out var metroHoverPosition);
            DrawWarBaseMarkers(true);
            var player=AtlasGui(me);
            if(pinned && atlasPinLabel!=null)
            {
                var pin=AtlasGui(FlatPoint(atlasPinPosition));
                if(MapBox.Contains(pin))
                {
                    Fill(new Rect(pin.x-4,pin.y-13,8,8),Signal);
                    Segment(pin+Vector2.up*6,pin,2,Signal);
                    Fill(new Rect(pin.x-1,pin.y-1,2,2),Color.white);
                }
            }
            if(MapBox.Contains(player)){
                float ang=(previous.Count==0?yaw:previous[0].Yaw)*Mathf.Deg2Rad;
                var f=new Vector2(Mathf.Sin(ang),-Mathf.Cos(ang));var b=new Vector2(-f.y,f.x);
                for(int i=-1;i<=1;i+=2){Segment(player+f*10,player-f*5+b*(i*5),2.5f,Ink);}
                Fill(new Rect(player.x-1.6f,player.y-1.6f,3.2f,3.2f),Ink);
            }
            Fill(new Rect(MapBox.x+8,MapBox.y+8,26,26),Dark);Label(MapBox.x+9,MapBox.y+7,24,28,"С",centered,Ink);
            int scale=Mathf.Max(10,Mathf.RoundToInt(AtlasMpp*50/10)*10);
            float bar=scale/AtlasMpp*2; Fill(new Rect(132,589,bar,2),Ink);Label(130,589,91,24,scale+" м",small,Ink);
            Fill(new Rect(820,163,335,1),Signal);
            Label(825,167,326,28,"X "+Mathf.RoundToInt(me.x)+"   Z "+Mathf.RoundToInt(me.y)+"   /   "+(atlasZoom==0?"ЗОНА":"РАЙОН"),small,Signal);
            if(Button(825,199,324,37,"Ближайшая лаборатория SCP"))
            {
                var dest=FlatPoint(world.Nearest(ExteriorPoint,SiteKind.Laboratory));
                SetAtlasPin(dest,"Ближайший комплекс",SiteKind.Laboratory);
                SetAtlasView(dest,AtlasInitialScale(1));
            }
            Label(825,240,330,28,hoverMetro??(hover>=0?atlasSpots[hover].Name:NavigationText),text,Ink);
            int km=Mathf.RoundToInt(Vector2.Distance(me,hoverMetro!=null?metroHoverPosition:hover>=0?atlasSpots[hover].Goal:FlatPoint(NavigationPoint)));
            Label(825,270,328,26,(hoverMetro!=null||hover>=0?"До метки: ":"До цели: ")+km+" м",small,Signal);
            Label(825,301,330,42,"Колесо — масштаб · СКМ — сдвиг\nЛКМ по объекту / ПКМ по карте — метка",small,Ink);
            const float legendTop=351;float spacing=survey&&atlasMetroSpots.Length>0?18:atlasMetroSpots.Length>0?20:22;
            void Key(int row,Color c,string note){float y=legendTop+row*spacing;Fill(new Rect(828,y+9,22,3),c);Label(860,y-2,273,27,note,small,Ink);}
            Key(0,AtlasRiver,"Реки и озеро");Key(1,survey?AtlasSurveyRoad:AtlasRoad,"Дороги и тропы");Key(2,AtlasRail,"Железная дорога");
            Key(3,new Color32(242,218,168,255),"Переправа");Key(4,new Color32(244,145,108,255),"×    Разрушенный мост");Key(5,new Color32(109,232,218,255),"Поезд на линии");
            if(atlasMetroSpots.Length>0){
                Key(6,MetroAtlasInk,survey?"М   Входы и другие линии метро":"Метро и входы [М]");
                if(survey){
                    float y=legendTop+7*spacing;
                    Fill(new Rect(828,y+9,22,3),MetroYellow);Label(860,y-2,103,23,"К горам",small,Ink);
                    Fill(new Rect(955,y+9,22,3),MetroBlue);Label(987,y-2,162,23,"К лаборатории",small,Ink);
                }
            }
            Key(atlasMetroSpots.Length>0?(survey?8:7):6,Signal,"Л    Лаборатория SCP");
            for(int i=0;i<3;i++){
                string s=i==0?"Вся Зона":i==1?"Район":"Вблизи";
                if(Button(826+i*110,523,102,34,s,atlasZoom==i))
                    SetAtlasView(i==0?AtlasOverview:pinned?FlatPoint(NavigationPoint):me,AtlasInitialScale(i));
            }
            if(Button(826,569,154,46,$"Планшет [{GameKeys.Label(KeyCode.K)}]"))Open(Panel.Tablet);
            if(Button(990,569,158,46,$"Закрыть [{GameKeys.Label(KeyCode.N)}]"))Open(null);
        }
    }
}
