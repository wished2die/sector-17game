using UnityEngine;
using Rng=System.Random;

namespace Sector17
{
    internal sealed partial class SketchUrbanPlan
    {
        const float Block=58;

        // Reserve shops inside a block before the street index is built.
        internal static bool ShopBlock(Vector2 delta,Vector2 axis)
        {
            if(delta.sqrMagnitude>237*237 || delta.sqrMagnitude<68*68)return false;
            bool Clear(float t)=>Mathf.Abs(t-Block*Mathf.Round(t/Block))>(Mathf.Abs(t)<29?19:15);
            return Clear(Vector2.Dot(delta,axis)) && Clear(Vector2.Dot(delta,new Vector2(axis.y,-axis.x)));
        }

        void DistrictCity(int city)
        {
            var cell=sites.Points[city].Cell;
            var center=new Vector2((cell.x+.5f)*Bin,(cell.y+.5f)*Bin);
            var forward=region.Island.CityOut[city];var right=new Vector2(forward.y,-forward.x);
            var rng=new Rng(unchecked((int)WorldLayout.Hash(seed,cell.x,cell.y,99100+city)));
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            float rotation=Mathf.Atan2(forward.x,forward.y)*Mathf.Rad2Deg;
            Vector2 W(float x,float z)=>center+right*x+forward*z;
            float Width(int i)=>i==0?15.6f:i%3==0?10.4f:7.6f;
            float Walk(int i)=>i==0?2.75f:i%3==0?2.18f:1.75f;
            float Margin(int i)=>Width(i)*.5f+Walk(i);
            // Different extents in each direction give the town its own footprint.
            float west=city==2?274:321,east=city==1?291:318;
            float north=city==3?278:320,south=city==2?319:city==3?294:311;
            float X(float sign)=>sign<0?west:east;
            float Z(float sign)=>sign<0?south:north;
            float Span(float t,float span)=>Mathf.Sqrt(Mathf.Max(0,1-t*t/(span*span)));
            void Ring(float r,int count,float width,float walk,bool outer=false){
                var last=W(0,outer?north:r);
                for(int i=1;i<=count;i++){
                    float a=2*Mathf.PI*i/count;
                    float x=Mathf.Sin(a),z=Mathf.Cos(a);
                    var next=W(x*(outer?X(x):r),z*(outer?Z(z):r));
                    AddStreet(last,next,width,city,true,walk);
                    last=next;
                }
            }
            Ring(0,96,10.6f,2,true);
            Ring(32,24,10.2f,2);
            // Clip each avenue to the circular boulevard and leave the civic island intact.
            for(int i=-5;i<=5;i++){
                float t=i*Block,v=Span(t,X(t)),u=Span(t,Z(t));
                for(int j=-6;j<6;j++){
                    float a=j*Block,b=(j+1)*Block;
                    if(i==0){if(j==-1)b=-32;if(j==0)a=32;}
                    void Axis(bool vertical,float start,float end){
                        if(end<=start)return;
                        bool path=i!=0 && i%2!=0 && Mathf.Abs(j)<=2 && (i+3*j+city+(vertical?2:0))%5==0;
                        AddStreet(vertical?W(t,start):W(start,t),vertical?W(t,end):W(end,t),
                            path?3.5f:Width(i),city,i==0,path?0:Walk(i),path);
                    }
                    Axis(true,Mathf.Max(a,-south*v),Mathf.Min(b,north*v));
                    Axis(false,Mathf.Max(a,-west*u),Mathf.Min(b,east*u));
                }
            }
            AddStreet(W(0,north),W(0,354),10.6f,city,true,2);
            void Square(Vector2 p,float width,float depth){
                Index(courts,p,p,Mathf.Max(width,depth)*.75f+8,Squares.Count);
                Squares.Add(new UrbanSquare{Center=p,Size=new Vector2(width,depth),Side=right,
                    Forward=forward,Level=natural(p),City=city});
            }
            if(city!=1 || shops.Count>0)Square(center,29,29);
            int plazaX=rng.Next(2)==0?-2:1,plazaZ=rng.Next(2)==0?-2:1;
            for(int z=-5;z<5;z++)for(int x=-5;x<5;x++){
                float mx=(x+.5f)*Block,mz=(z+.5f)*Block;
                float radius=Mathf.Sqrt(mx*mx+mz*mz);
                if(radius>310)continue;
                if(x==plazaX && z==plazaZ && !Protected(W(mx,mz),22,false)){
                    Square(W(mx,mz),35,30);
                    AddStreet(W(mx,z*Block),W(mx,(z+1)*Block),4,city,false,0,true);
                    continue;
                }
                // Place the front door on the public street. A pair of rows share a service yard.
                bool across=x==-1||x==0 || (z!=-1 && z!=0 && rng.Next(2)==0);
                int ix=across?z:x,iz=across?x:z;
                float start=ix*Block+Margin(ix),end=(ix+1)*Block-Margin(ix+1);
                float low=iz*Block+Margin(iz),high=(iz+1)*Block-Margin(iz+1);
                float mid=(low+high)*.5f;
                Vector2 Lot(float s,float t)=>across?W(t,s):W(s,t);
                bool alley=radius>80&&radius<235&&rng.Next(3)==0;
                if(alley)AddStreet(Lot(ix*Block,mid),Lot((ix+1)*Block,mid),3.7f,city,false,0,true);
                bool core=radius<141,outer=radius>225;
                bool works=outer && (city==2?mz:mx)<-94;
                for(int row=0;row<2;row++){
                    bool wide=radius>65 && radius<264 && rng.Next(100)<(works?47:core?29:17);
                    int count=wide?1:2;
                    float lot=(end-start)/count;
                    for(int j=0;j<count;j++){
                        int roll=rng.Next(100);
                        UrbanBuildingKind type;
                        if(works)type=roll<65?UrbanBuildingKind.Workshop:UrbanBuildingKind.Service;
                        else if(wide && !core && roll<45)type=UrbanBuildingKind.School;
                        else if(core)type=roll<30?UrbanBuildingKind.Office:roll<59?UrbanBuildingKind.PanelTower:UrbanBuildingKind.Apartment;
                        else if(!outer)type=roll<17?UrbanBuildingKind.PanelTower:roll<68?UrbanBuildingKind.Apartment:
                            roll<83?UrbanBuildingKind.Office:UrbanBuildingKind.RowHouse;
                        else type=roll<65?UrbanBuildingKind.RowHouse:roll<85?UrbanBuildingKind.Service:UrbanBuildingKind.Apartment;
                        int levels=type==UrbanBuildingKind.PanelTower?rng.Next(core?8:6,core?13:9):
                            type==UrbanBuildingKind.Office?rng.Next(core?5:3,core?10:6):
                            type==UrbanBuildingKind.Apartment?rng.Next(core?5:3,core?8:6):
                            type==UrbanBuildingKind.School?3:type==UrbanBuildingKind.RowHouse?rng.Next(2,4):1;
                        float setback=Range(1.55f,outer?3.5f:2.4f);
                        float width=lot-Range(2.4f,outer?5.7f:3.9f);
                        float depth=Mathf.Min(Range(outer?12:15,19.5f),(high-low)*.5f-setback-(alley?2.8f:1.5f));
                        float a=start+lot*(j+.5f),b=row==0?low+setback+depth*.5f:high-setback-depth*.5f;
                        float sx=across?b:a,sz=across?a:b;
                        float dx=(Mathf.Abs(sx)+(across?depth:width)*.5f)/(X(sx)-10);
                        float dz=(Mathf.Abs(sz)+(across?width:depth)*.5f)/(Z(sz)-10);
                        if(dx*dx+dz*dz>1)continue;
                        float yaw=rotation+(across?(row==0?90:-90):(row==0?0:180));
                        TryCompactLot(city,x+5,z+5,row*2+j,Lot(a,b),new Vector2(width,depth),yaw,
                            type,levels,rng.Next(),core||rng.Next(100)<55);
                    }
                }
            }
        }
    }
}
