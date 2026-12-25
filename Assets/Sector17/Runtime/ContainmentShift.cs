using UnityEngine;

namespace Sector17
{
    internal sealed class ContainmentShift : MonoBehaviour
    {
        internal Transform Trolley,Worker;
        internal Renderer Board;
        internal Material On,Off;
        Vector3 home,workerHome; float next;
        internal void StartAt(){home=Trolley.localPosition;workerHome=Worker.localPosition;}
        void Update(){
            if(Time.time<next||!Trolley||!Worker)return;next=Time.time+.12f;
            float phase=(Time.time*.7f+1)%21;float offset=Mathf.Clamp(phase<10.5f?phase-2:19-phase,0,6.6f);
            Trolley.localPosition=home+Vector3.right*offset;
            Worker.localPosition=workerHome+Vector3.right*offset;
            Worker.localRotation=Quaternion.Euler(0,phase<10.5f?90:-90,0);
            if(Board)Board.sharedMaterial=offset<.1f?Off:On;
        }
    }

    internal sealed partial class Interior
    {
        internal Collider PaneLeft,PaneRight;
        void FitDutyStaff(Transform hub){
            var route=Node(hub,"Служебное движение смены",-51,0,7);
            var cart=Node(route,"Тележка снабжения",0,0,0);
            Part(cart,"Платформа",0,.43f,0,1.3f,.19f,.86f,art.Metal);
            foreach(int s in new[]{-1,1})foreach(int t in new[]{-1,1})
                Part(cart,"Колесо тележки",s*.43f,.2f,t*.35f,.2f,.34f,.13f,art.Rubber);
            Part(cart,"Опечатанный ящик",0,.73f,0,.91f,.41f,.59f,art.Green);
            var worker=Node(route,"Дежурный снабжения",-1.1f,0,0);Clerk(worker,false);
            var operatorSeat=Node(hub,"Диспетчер смены",-35,0,20.8f);Clerk(operatorSeat,true);
            var signal=Part(route,"Индикатор приёмки",3,2.1f,1.94f,.33f,.2f,.12f,art.Amber).GetComponent<Renderer>();
            var anim=route.gameObject.AddComponent<ContainmentShift>();anim.Trolley=cart;anim.Worker=worker;
            anim.Board=signal;anim.On=art.Green;anim.Off=art.Amber;anim.StartAt();
        }
        void Clerk(Transform t,bool sitting){
            var coat=art.Paint("#566F71");float h=sitting?-.27f:0;
            art.Facet(t,"Спецовка",CPos(0,1.05f+h,0),CPos(.46f,.64f,.29f),coat);
            art.Round(t,CPos(0,1.58f+h,0),CPos(.26f,.31f,.24f),art.Paint("#A68C74"));
            Part(t,"Каска",0,1.72f+h,0,.31f,.10f,.29f,art.Amber);
            foreach(int s in new[]{-1,1}){
                art.Pipe(t,CPos(s*.12f,.79f+h,0),CPos(s*.12f,.43f,sitting?.29f:0),.14f,art.Beam);
                art.Pipe(t,CPos(s*.12f,.43f,sitting?.29f:0),CPos(s*.12f,.13f,sitting?.32f:.03f),.14f,art.Beam);
                art.Pipe(t,CPos(s*.24f,1.28f+h,0),CPos(s*.27f,.92f+h,.15f),.12f,coat);
            }
        }
        // Batch eligible stationary cube/prop meshes by material and renderer settings on the Unity player.
        // Leave moving leaves, people, interactive props, lights and text out; all colliders remain in place.
        void BatchFixed(Transform t){
            var fixedParts=new System.Collections.Generic.List<GameObject>();
            foreach(var r in t.GetComponentsInChildren<MeshRenderer>(false)){
                if(!r || r.GetComponent<TextMesh>()||r.GetComponentInParent<Creature>()||
                    r.GetComponentInParent<ContainmentShift>()||r==PressureLamp||r==LaserLamp)continue;
                if(r.name=="Камера 173"||r.name=="Шлюз 055"||r.name=="Герметичная дверь 096"||r.name=="Гермодверь D-617")continue;
                if(r.name!="Внешний контур"&&r.name!="Простенок"&&r.name!="Колонна"&&r.name!="Перекрытие периметра"&&
                   r.name!="Изолирующая оболочка"&&r.name!="Наружная стена"&&r.name!="Линия пути"&&
                   r.name!="Стеллаж"&&r.name!="Полка"&&r.name!="Контейнер смены"&&r.name!="Поперечная балка"&&
                   r.name!="Пилон галереи"&&r.name!="Продольная кабельная трасса")continue;
                var mf=r.GetComponent<MeshFilter>();if(mf&&mf.sharedMesh&&mf.sharedMesh.isReadable)fixedParts.Add(r.gameObject);
            }
            if(fixedParts.Count>1)StaticBatchingUtility.Combine(fixedParts.ToArray(),t.gameObject);
        }
    }

    internal sealed partial class SectorGame
    {
        // The usual network room is under its own origin. An attached physical lift instead belongs
        // to an exact site: look it up from the previous authenticated position, not the new claim.
        // Avatar, voice and physics keep the same absolute positions; no coordinate conversion.
        internal bool AcceptCampusLift(LanPeer prior,LanPeer next){
            if(world==null||prior==null||next==null)return false;
            int wing=(int)Location.Wing,vault=(int)Location.Vault;
            bool into=prior.Area==0&&prior.Space=="0"&&next.Area==wing;
            bool down=prior.Area==wing&&next.Area==vault,up=prior.Area==vault&&next.Area==wing;
            if(!into&&!down&&!up || (!into&&!prior.HadOutside))return false;
            Vector3 lastStreet=into?prior.Position:prior.Outside;
            var cell=world.Coordinate(lastStreet);
            if(world.IsSketch){
                if(!world.ResearchSites.Contains(cell)&&world.Sites.CellFor(SiteKind.Laboratory)!=cell)return false;
            }else if(WorldLayout.Site(state.seed,cell.x,cell.y)!=SiteKind.Laboratory)return false;
            Vector3 basePoint=world.SiteCenter(cell.x,cell.y);
            string b1="zone/"+WorldLayout.Key(cell.x,cell.y),b2=b1+"/lower",b3=b2+"/Wing/"+WorldLayout.Key(0,0)+"/vault";
            string Hash(int area,params string[] keys){unchecked{uint h=2166136261;foreach(var k in keys)foreach(var ch in k)h=(h^ch)*16777619;return area.ToString()+":"+h.ToString("x8");}}
            string w=Hash(wing,"0",((int)Location.Laboratory).ToString(),b1,b2);
            string v=Hash(vault,"0",((int)Location.Laboratory).ToString(),b1,wing.ToString(),b2,b3);
            // 4 m allows standing within the actual interact ray plus the client's normal pose cadence.
            bool At(Vector3 p,Vector3 socket)=>Mathf.Abs(p.y-socket.y)<1.9f &&
                new Vector2(p.x-socket.x,p.z-socket.z).sqrMagnitude<4.2f*4.2f;
            Vector3 b1Panel=basePoint+ResearchBlock.Anchor+Hv(0,Interior.DeckRise*3,-9.78f);
            basePoint=world.ResearchLowerDatum(basePoint);
            Vector3 wingSpawn=basePoint+Hv(0,-11.87f,-5),freight=basePoint+Hv(3.9f,-12,ExpandedScpWorld?36.74f:-.57f);
            Vector3 vaultSpawn=basePoint+Hv(0,-22.87f,-12),vaultExit=basePoint+Hv(0,-23,-14.4f);
            if(into)return next.Space==w&&At(prior.Position,b1Panel)&&At(next.Position,wingSpawn);
            if(down&&ExpandedScpWorld&&!ExpandedScpMarked(b2,"gate-hcz"))return false;
            return down?prior.Space==w&&next.Space==v&&At(prior.Position,freight)&&At(next.Position,vaultSpawn):
                prior.Space==v&&next.Space==w&&At(prior.Position,vaultExit)&&At(next.Position,freight);
        }
        readonly RaycastHit[] statuePaneHits=new RaycastHit[12];
        internal bool WatchesThrough173Pane(Creature who){
            if(blinkClock>.04f||interior==null||interior.Resident173!=who||!who||!eye)return false;
            Vector3 from=eye.transform.position,d=who.Eyes-from;float len=d.magnitude;
            if(len<.08f||len>35||Vector3.Dot(eye.transform.forward,d/len)<=.66f)return false;
            int n=Physics.RaycastNonAlloc(from,d/len,statuePaneHits,len,1<<8,QueryTriggerInteraction.Ignore);
            if(n>=statuePaneHits.Length)return false;
            bool pane=false;for(int i=0;i<n;i++){var c=statuePaneHits[i].collider;
                if(c!=interior.PaneLeft&&c!=interior.PaneRight)return false;pane=true;}
            return pane;
        }
    }
}
