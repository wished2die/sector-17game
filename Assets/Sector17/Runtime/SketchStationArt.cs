using UnityEngine;

namespace Sector17
{
    // Physical surface on which the player may wait, board, and safely step out.
    internal sealed class SketchBoardingDeck:MonoBehaviour
    {
        internal int StopIndex;
    }

    internal sealed partial class ZoneWorld
    {
        internal const float BoardingHalfLength=33f;
        const int BoardingSpans=12;
        float BoardingLift=>TerrainVersion>=3?.78f:.64f;
        float BoardingHalfWidth=>TerrainVersion>=3?2.63f:2.37f;

        internal Vector3 StationDeckAt(SketchStop stop,float along)
        {
            float side=Vector2.Dot(stop.Platform-stop.Track,new Vector2(stop.Forward.y,-stop.Forward.x))<0?-1:1;
            float offset=Vector2.Distance(stop.Platform,stop.Track);
            if(RailTraffic==null || RailTraffic.RouteLength<1)
            {
                var point=stop.Platform+stop.Forward*along;
                return new Vector3(point.x,Ground(point.x,point.y)+BoardingLift+.24f,point.y);
            }
            float sample=stop.Along+along;
            var anchor=RailTraffic.PositionAt(sample);
            var tangent=RailTraffic.PositionAt(sample+2.2f)-RailTraffic.PositionAt(sample-2.2f);
            var cross=new Vector3(tangent.z,0,-tangent.x).normalized;
            return anchor+cross*(side*offset)+Vector3.up*BoardingLift;
        }

        bool StationGroundReserved(SketchStop stop,Vector2 p)
        {
            if((p-stop.Platform).sqrMagnitude>62*62)return false;
            var d=p-stop.Platform;float heading=Vector2.Dot(d,stop.Forward);
            if(Mathf.Abs(heading)>BoardingHalfLength+9)return false;
            float lateral=Mathf.Abs(d.x*stop.Forward.y-d.y*stop.Forward.x);
            if(lateral>16f)return false;
            Vector3 at=StationDeckAt(stop,Mathf.Clamp(heading,-BoardingHalfLength,BoardingHalfLength));
            var delta=p-new Vector2(at.x,at.z);
            if(delta.sqrMagnitude<(BoardingHalfWidth+1.6f)*(BoardingHalfWidth+1.6f))return true;
            Vector2 away=(stop.Platform-stop.Track).normalized;var hall=p-(stop.Platform+away*6.4f);
            return Mathf.Abs(Vector2.Dot(hall,stop.Forward))<11f && Mathf.Abs(hall.x*stop.Forward.y-hall.y*stop.Forward.x)<5.4f;
        }

        void BuildPlayableStation(Transform holder,SketchStop stop,Vector3 origin)
        {
            var f=new Vector3(stop.Forward.x,0,stop.Forward.y);
            var land=StationDeckAt(stop,0);
            var station=IndustrialArt.Group(holder,"Платформа · "+stop.Name,land-origin);
            var warning=art.Paint("#AD934A",.7f);
            var concrete=art.Paint("#858377",.69f);
            var support=art.Paint("#66655E",.72f);
            int side=Vector2.Dot(stop.Platform-stop.Track,new Vector2(stop.Forward.y,-stop.Forward.x))>=0?1:-1;
            Vector3 Local(Vector3 p)=>p-land;
            GameObject BeamBetween(string name,Vector3 a,Vector3 b,float width,float depth,Material pigment,bool solid)
            {
                Vector3 p=b-a;
                var go=art.Box(station,name,Local((a+b)*.5f)-Vector3.up*depth*.50f,new Vector3(width,depth,p.magnitude+.11f),pigment,solid);
                go.transform.rotation=Quaternion.LookRotation(p,Vector3.up);
                return go;
            }
            float width=BoardingHalfWidth*2;
            for(int i=0;i<BoardingSpans;i++){
                float s=-BoardingHalfLength+2*BoardingHalfLength*i/BoardingSpans;
                float t=-BoardingHalfLength+2*BoardingHalfLength*(i+1)/BoardingSpans;
                Vector3 a=StationDeckAt(stop,s),b=StationDeckAt(stop,t);
                var deck=BeamBetween("Настил посадки",a,b,width,.31f,concrete,true);
                deck.AddComponent<SketchBoardingDeck>().StopIndex=stop.Index;
                Vector3 tangent=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
                Vector3 cross=Vector3.Cross(Vector3.up,tangent);
                var lip=cross*(-side)*(BoardingHalfWidth-.22f);
                BeamBetween("Посадочная полоса",a+lip+Vector3.up*.016f,b+lip+Vector3.up*.016f,.34f,.018f,i%3==2?support:warning,false);
                var edge=cross*side*(BoardingHalfWidth-.13f);
                BeamBetween("Наружный цоколь",a+edge-Vector3.up*.30f,b+edge-Vector3.up*.30f,.38f,.46f,support,true);
            }
            var farSide=new Vector3(stop.Platform.x-stop.Track.x,0,stop.Platform.y-stop.Track.y).normalized;
            for(int i=-1;i<=1;i+=2){
                var edge=StationDeckAt(stop,i*BoardingHalfLength)+farSide*.72f;
                var direction=Vector3.ProjectOnPlane(edge-StationDeckAt(stop,i*(BoardingHalfLength-1.6f)),Vector3.up).normalized;
                var end=edge+direction*4.85f;
                end.y=Ground(end.x,end.z)+.033f;
                if(Sketch.Water(new Vector2(end.x,end.z))<=-.8f)
                {
                    var ramp=BeamBetween("Пандус платформы",edge,end,2.50f,.23f,support,true);
                    ramp.AddComponent<SketchBoardingDeck>().StopIndex=stop.Index;
                }
            }

            // Supports, seating and signs stay on the rear edge; the train-facing deck is unobstructed.
            for(int i=-1;i<=1;i+=2){
                float at=i*(stop.Index==9?17.2f:16.5f);
                var roofAnchor=StationDeckAt(stop,at)+farSide*(BoardingHalfWidth-1.02f);
                var shell=IndustrialArt.Group(station,"Навес ожидания",Local(roofAnchor));
                shell.rotation=Quaternion.LookRotation(f,Vector3.up);
                for(int n=-1;n<=1;n+=2){
                    art.Box(shell,"Стойка навеса",new Vector3(side*.82f,1.58f,n*2.88f),new Vector3(.135f,3.16f,.14f),art.Beam,true);
                    art.Box(shell,"Задняя стенка павильона",new Vector3(side*.90f,1.72f,n*1.72f),new Vector3(.10f,1.42f,3.35f),art.Paint("#626F69"));
                }
                art.Box(shell,"Навес платформы",new Vector3(-side*.17f,3.05f,0),new Vector3(3.0f,.19f,7.44f),art.Paint("#576558"));
                art.Box(shell,"Лавка ожидания",new Vector3(side*.37f,.54f,0),new Vector3(.63f,.17f,3.81f),art.Timber,true);
                art.Box(shell,"Борт лавки",new Vector3(side*.64f,.82f,0),new Vector3(.13f,.61f,3.79f),art.Timber);
                var lamp=IndustrialArt.Group(shell,"Фонарь платформы",new Vector3(side*.66f,2.73f,1.44f));
                art.Box(lamp,"Светильник",Vector3.zero,new Vector3(.26f,.124f,.36f),art.White);
                if(i==1)art.Lamp(lamp,new Vector3(0,-.17f,0),new Color(.97f,.81f,.46f),9.2f,1.28f);
                Placard(shell,stop.Name.ToUpperInvariant(),new Vector3(0,2.76f,-3.76f),3.7f);
            }
            var boardPlace=StationDeckAt(stop,-3.3f)+farSide*(BoardingHalfWidth-.45f);
            var sign=IndustrialArt.Group(station,"Табло посадки",Local(boardPlace));
            sign.rotation=Quaternion.LookRotation(farSide,Vector3.up);
            art.Box(sign,"Стойка табло",new Vector3(0,.84f,0),new Vector3(.16f,1.68f,.18f),art.Beam,true);
            Placard(sign,"ПОСАДКА   ·   [E]",new Vector3(0,1.89f,0),2.75f);

            var foothill=land+farSide*(BoardingHalfWidth+4.0f);
            var ground=new Vector2(foothill.x,foothill.z);
            if(Sketch.Water(ground)>-7 || Sketch.Rail(ground)>-7 || (TerrainVersion>=3&&SketchUrbanObstacle(ground,1.3f)))return;
            float y=Ground(foothill.x,foothill.z);
            var building=IndustrialArt.Group(station,stop.Index==9?"Узловой вокзал":"Железнодорожный зал ожидания",Local(new Vector3(foothill.x,y,foothill.z)));
            building.rotation=Quaternion.LookRotation(farSide,Vector3.up);
            float w=stop.Index==9?12.4f:8.2f,deep=stop.Index==9?5.4f:4.7f;
            var brick=art.Paint("#746251",.74f);
            art.Box(building,"Пол вокзала",new Vector3(0,.075f,0),new Vector3(w,.16f,deep),concrete,true);
            art.Box(building,"Задняя стена вокзала",new Vector3(0,1.55f,deep*.5f),new Vector3(w,3.10f,.26f),brick,true);
            for(int i=-1;i<=1;i+=2)
            {
                art.Box(building,"Боковая стена вокзала",new Vector3(i*w*.50f,1.55f,0),new Vector3(.24f,3.10f,deep),brick,true);
                float panel=(w-2.67f)*.5f;
                art.Box(building,"Простенок фасада",new Vector3(i*(1.34f+panel*.5f),1.29f,-deep*.5f),new Vector3(panel,2.57f,.23f),brick,true);
                art.Box(building,"Окно ожидания",new Vector3(i*w*.30f,1.69f,-deep*.5f-.135f),new Vector3(panel*.72f,.87f,.035f),art.Paint("#53625D"));
                art.Box(building,"Лавка вокзала",new Vector3(i*w*.274f,.63f,deep*.34f),new Vector3(panel*.81f,.16f,.60f),art.Timber,true);
            }
            art.Box(building,"Перемычка входа",new Vector3(0,2.76f,-deep*.5f),new Vector3(w,.42f,.26f),art.Beam,true);
            art.Box(building,"Кровля вокзала",new Vector3(0,3.12f,0),new Vector3(w+.55f,.29f,deep+.62f),art.Paint("#4A554E"),true);
            Placard(building,stop.Index==9?"ЖЕЛЕЗНОДОРОЖНЫЙ ВОКЗАЛ":"ЗАЛ ОЖИДАНИЯ",new Vector3(0,2.75f,-deep*.50f-.16f),w*.79f);
            var laneA=land+farSide*(BoardingHalfWidth-.56f);
            var laneB=foothill-farSide*(deep*.50f-.38f);laneB.y=y+.18f;
            if(Vector3.Distance(laneA,laneB)<7.8f)
                BeamBetween("Переход к вокзалу",laneA,laneB,2.24f,.21f,concrete,true);
        }
    }
}
