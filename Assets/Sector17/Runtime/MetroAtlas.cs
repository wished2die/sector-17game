using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        internal static readonly Color32 MetroYellow=new Color32(250,211,61,255);
        internal static readonly Color32 MetroBlue=new Color32(64,152,255,255);
        static readonly Color32 MetroAtlasInk=new Color32(209,140,246,255);
        static readonly Color32 MetroAtlasShade=new Color32(72,49,89,255);
        static readonly Vector2[] MetroBadgeChoices=
        {
            new Vector2(0,-21),new Vector2(20,-16),new Vector2(-20,-16),new Vector2(0,21),
            new Vector2(21,17),new Vector2(-21,17),new Vector2(25,1),new Vector2(-26,1)
        };
        readonly struct MetroAtlasSpot
        {
            internal readonly int Site;
            internal readonly string Name;
            internal readonly Vector3 Entry;
            internal Vector2 Position=>new Vector2(Entry.x,Entry.z);
            internal MetroAtlasSpot(int site,string name,Vector3 entry){Site=site;Name=name;Entry=entry;}
        }
        MetroAtlasSpot[] atlasMetroSpots=Array.Empty<MetroAtlasSpot>();
        readonly System.Collections.Generic.List<Rect> usedMetroBadges=new System.Collections.Generic.List<Rect>(8);

        void BuildMetroAtlasStops()
        {
            if(!world.MetroAvailable){atlasMetroSpots=Array.Empty<MetroAtlasSpot>();return;}
            var markers=new System.Collections.Generic.List<MetroAtlasSpot>();
            foreach(int id in SketchMetro.Route(world.WorldLayoutVersion))
            {
                if(!world.TryMetroEntry(id,out var entry)||(BoundedAtlas&&!WorldBounds.Contains(entry)))continue;
                markers.Add(new MetroAtlasSpot(id,"Метро · "+world.MetroStopName(id),entry));
            }
            atlasMetroSpots=markers.ToArray();
        }

        void DrawMetroAtlasLine(Action<Vector2,Vector2,float,Color32> mark)
        {
            if(!world.MetroAvailable)return;
            var line=world.MetroLine;
            if(line==null||line.Length<2)return;
            // The real alignment is much more finely sampled than a diagram: draw the dark casing
            // in a complete pass, otherwise each short span paints over the previous violet dash.
            for(int pass=0;pass<2;pass++){
                float phase=0;
                for(int i=1;i<line.Length;i++){
                    if(!world.Metro.HasSpine || i<=world.Metro.SpineFirst || i>world.Metro.SpineLast)
                        TraceMetroLink(line[i-1],line[i],mark,phase,pass==0);
                    phase=Mathf.Repeat(phase+Vector2.Distance(line[i-1],line[i])/AtlasMpp,7.6f);
                }
            }
            if(world.Metro.HasSpine)DrawMetroSpine(line,world.Metro.SpineFirst,world.Metro.SpineLast,mark);
        }

        // Two timetable directions share one physical tunnel; offset just the ink (in atlas pixels).
        void DrawMetroSpine(Vector2[] line,int first,int last,Action<Vector2,Vector2,float,Color32> mark)
        {
            float scale=AtlasMpp,offset=1.38f*scale;
            Vector2 Side(int i){
                var prev=(line[i]-line[Mathf.Max(first,i-1)]).normalized;
                var next=(line[Mathf.Min(last,i+1)]-line[i]).normalized;
                var tangent=(prev+next).normalized;return new Vector2(-tangent.y,tangent.x);
            }
            for(int pass=0;pass<2;pass++){
                bool casing=pass==0;
                for(int sign=-1;sign<=1;sign+=2){
                    Color32 col=casing?MetroAtlasShade:(sign>0?MetroYellow:MetroBlue);
                    float radius=casing?1.44f:.89f;
                    Vector2 a=line[first]+Side(first)*(sign*offset);
                    float untilArrow=(sign>0?15f:32f)*scale;
                    for(int i=first+1;i<=last;i++){
                        var b=line[i]+Side(i)*(sign*offset);
                        mark(a,b,radius,col);
                        var delta=b-a;float len=delta.magnitude;
                        if(len>.01f && !casing){
                            var forward=delta/len*sign;var side=new Vector2(-forward.y,forward.x);
                            while(untilArrow<len){
                                var tip=a+delta*(untilArrow/len);
                                var basePoint=tip-forward*(3.25f*scale);
                                mark(tip,basePoint+side*1.6f*scale,.69f,col);
                                mark(tip,basePoint-side*1.6f*scale,.69f,col);
                                untilArrow+=44f*scale;
                            }
                            untilArrow-=len;
                        }
                        a=b;
                    }
                }
            }
        }

        void TraceMetroLink(Vector2 a,Vector2 b,Action<Vector2,Vector2,float,Color32> trace,float phase,bool casing)
        {
            Vector2 x=AtlasTex(a),v=AtlasTex(b)-x;
            float limit0=0,limit1=1;
            bool Clip(float coord,float delta,float edgeMin,float edgeMax)
            {
                if(Mathf.Abs(delta)<.00001f)return coord>=edgeMin&&coord<=edgeMax;
                float lo=(edgeMin-coord)/delta,hi=(edgeMax-coord)/delta;
                if(lo>hi){float swap=lo;lo=hi;hi=swap;}
                limit0=Mathf.Max(limit0,lo);limit1=Mathf.Min(limit1,hi);
                return limit0<=limit1;
            }
            if(!Clip(x.x,v.x,-1,341)||!Clip(x.y,v.y,-1,227))return;
            float length=v.magnitude;
            if(length<.0001f)return;
            if(casing){trace(Vector2.Lerp(a,b,limit0),Vector2.Lerp(a,b,limit1),1.25f,MetroAtlasShade);return;}
            const float stride=7.6f;
            float start=limit0*length,end=limit1*length;
            for(float q=Mathf.Floor((start+phase)/stride)*stride-phase;q<end;q+=stride){
                float from=Mathf.Max(start,q),to=Mathf.Min(end,q+4.4f);
                if(to>from)trace(Vector2.Lerp(a,b,from/length),Vector2.Lerp(a,b,to/length),.65f,MetroAtlasInk);
            }
        }

        string DrawMetroAtlasStops(out Vector2 hoverPosition)
        {
            string hovered=null;hoverPosition=Vector2.zero;
            if(atlasMetroSpots.Length==0)return null;
            usedMetroBadges.Clear();
            int warCount=world.WorldLayoutVersion>=4?LayoutWarMarkers(true):0;
            foreach(var spot in atlasMetroSpots)
            {
                var onMap=AtlasGui(spot.Position);
                if(!MapBox.Contains(onMap))continue;
                Vector2 badge=onMap;
                float chosen=float.PositiveInfinity;
                for(int i=-1;i<MetroBadgeChoices.Length;i++){
                    var p=onMap+(i<0?Vector2.zero:MetroBadgeChoices[i]);
                    if(p.x<MapBox.x+8||p.y<MapBox.y+8||p.x>MapBox.xMax-8||p.y>MapBox.yMax-8)continue;
                    float score=i<0?0:1+i*.11f;
                    foreach(var ordinary in atlasSpots){
                        var d=AtlasGui(ordinary.P)-p;float radius=18.4f;
                        if(d.sqrMagnitude<radius*radius)score+=9.6f;
                    }
                    if((p-AtlasGui(FlatPoint(ExteriorPoint))).sqrMagnitude<121)score+=6;
                    var box=new Rect(p.x-10,p.y-10,20,20);
                    foreach(var other in usedMetroBadges)if(other.Overlaps(box))score+=34;
                    for(int j=0;j<warCount;j++)if(warMarkerRect[j].Overlaps(box))score+=45;
                    if(score<chosen){chosen=score;badge=p;}
                    if(score<.01f)break;
                }
                var area=new Rect(badge.x-7.5f,badge.y-7.5f,15,15);usedMetroBadges.Add(area);
                bool highlight=area.Contains(Event.current.mousePosition);
                if(highlight){hovered=spot.Name;hoverPosition=spot.Position;}
                bool selected=pinned && (atlasPinPosition-spot.Entry).sqrMagnitude<.3f && atlasPinLabel==spot.Name;
                if((onMap-badge).sqrMagnitude>4f){Segment(onMap,badge,1.3f,MetroAtlasInk);Fill(new Rect(onMap.x-1.6f,onMap.y-1.6f,3.2f,3.2f),MetroAtlasInk);}
                Fill(area,highlight?Color.white:(Color)MetroAtlasInk);
                if(!selected)Fill(new Rect(area.x+1.5f,area.y+1.5f,12,12),new Color(.14f,.086f,.19f,.99f));
                Label(badge.x-11,badge.y-12,22,23,"М",centered,selected?Dark:(Color)MetroAtlasInk);
                if(GUI.Button(area,GUIContent.none,GUIStyle.none)){
                    pinnedWarBase=-1;atlasPinLabel=spot.Name;atlasPinPosition=spot.Entry;
                    landmark=spot.Entry;tracked=SiteKind.None;pinned=true;Sound("relay",.27f);
                }
            }
            return hovered;
        }
    }
}