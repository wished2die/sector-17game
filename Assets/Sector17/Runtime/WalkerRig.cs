using UnityEngine;

namespace Sector17
{
    internal sealed partial class Creature
    {
        Transform[] joints;
        Transform mandible;

        void DressWalker(IndustrialArt art,Material skin, float h, float w)
        {
            var black=art.Rubber;
            var iron=art.Paint("#535457");
            var hide=art.Paint("#4D392C",.52f,0,Stock.Hide);
            var bone=art.Paint("#BBB49B",.68f);
            var mold=art.Paint("#293E33",.63f);
            var cloth=art.Paint("#353236",.57f,0,Stock.Canvas);
            bool doctor=Code=="049", echo=Code=="096", old=Code=="106", marsh=Code=="811";
            if(Code=="173") return;
            if(doctor || Code=="008" || Code=="3008-2" || Code=="049-2" || Profile?.form=="armour")
            {
                if(doctor)
                {
                    art.Facet(shell,"Плащ",new Vector3(0,h*.395f,-.062f),new Vector3(.69f,h*.48f,.51f),cloth);
                    art.Facet(shell,"Наплечники",new Vector3(0,h*.754f,0),new Vector3(.87f,h*.16f,.56f),black);
                    art.Round(shell,new Vector3(0,h*.92f,-.089f),new Vector3(.47f,h*.235f,.417f),cloth);
                    art.Facet(shell,"Поля",new Vector3(0,h*.97f,0),new Vector3(.67f,.049f,.635f),black);
                    art.Pipe(shell,new Vector3(-.26f,h*.787f,.187f),new Vector3(.245f,h*.49f,.177f),.084f,hide);
                    art.Facet(shell,"Сумка врача",new Vector3(.31f,h*.471f,.123f),new Vector3(.253f,.265f,.267f),hide);
                    art.Box(shell,"Пряжка",new Vector3(.31f,h*.471f,.277f),new Vector3(.083f,.074f,.034f),art.Amber);
                    for(int i=-1;i<=1;i+=2)
                        art.Round(shell,new Vector3(i*.077f,h*.926f,.19f),new Vector3(.083f,.092f,.046f),black);
                }
                art.Facet(shell,"Пояс",new Vector3(0,h*.52f,0),new Vector3(w*.97f,.093f,.354f),black);
                art.Box(shell,"Пряжка",new Vector3(0,h*.521f,.181f),new Vector3(.09f,.063f,.026f),iron);
                if (Code=="3008-2")
                {
                    for(int side=-1;side<=1;side+=2)
                        art.Box(shell,"Лента",new Vector3(side*.16f,h*.711f,.148f),new Vector3(.065f,h*.18f,.049f),art.Amber);
                    art.Facet(shell,"Ворот",new Vector3(0,h*.805f,.018f),new Vector3(.38f,.087f,.32f),art.Amber);
                }
            }
            if (echo || old || Code=="966" || Code=="049-2" || Code=="020")
            {
                var socket=art.Paint(old?"#161313":"#51403D",.75f);
                art.Round(shell,new Vector3(0,h*.879f,.162f),new Vector3(old?.253f:.139f,h*(echo?.064f:.031f),.071f),black);
                mandible=IndustrialArt.Group(shell,"Челюсть",new Vector3(0,h*.897f,.079f));
                art.Facet(mandible,"Подбородок",new Vector3(0,-h*.049f,.083f),new Vector3(.189f,.059f,.113f),skin);
                for (int i=-1;i<=1;i+=2)
                {
                    art.Round(shell,new Vector3(i*.074f,h*.93f,.144f),new Vector3(.102f,h*.052f,.05f),socket);
                    art.Pipe(shell,new Vector3(i*.137f,h*.922f,.125f),new Vector3(i*.077f,h*.884f,.171f),.041f,skin);
                    art.Pipe(mandible,new Vector3(i*.11f,0,0),new Vector3(i*.075f,-h*.049f,.092f),.048f,skin);
                    for (int j=0;j<4;j++)
                    {
                        float y=h*(.761f-j*.038f);
                        art.Pipe(shell,new Vector3(i*.02f,y,.161f),new Vector3(i*w*.429f,y-.044f,.103f),.037f,old?iron:skin);
                    }
                }
                for(int i=-2;i<=2;i++)
                    art.Cone(shell,new Vector3(i*.027f,h*.894f,.194f),new Vector3(.023f,.038f,.025f),bone)
                        .localRotation=Quaternion.Euler(180,0,0);
                if (old)
                    for(int j=0;j<9;j++)
                        art.Facet(shell,"Нарост",new Vector3(Mathf.Sin(j*3.13f)*.136f,(.52f+j*.034f)*h,-.165f),new Vector3(.146f,.128f,.117f),black);
            }
            if (marsh || Code=="1000" || Code=="053" || Code=="513")
            {
                Material hair=marsh?mold:art.Timber;
                art.Round(shell,new Vector3(0,h*.947f,-.036f),new Vector3(.423f,.148f*h,.364f),hair);
                if(!marsh) for(int j=0;j<11;j++)
                {
                    var p=new Vector3(Mathf.Cos(j*.421f-.5f)*.18f,h*.955f,-Mathf.Sin(j*.421f-.5f)*.13f);
                    var end=p*1.52f;
                    end.y=h*(.63f+.14f*Mathf.Sin(j*3.82f));
                    art.Pipe(shell,p,end,.066f,hair);
                }
                if(marsh)
                {
                    art.DrapeReeds(shell,h);
                    art.Rosette(shell,new Vector3(0,h*.754f,.245f),.085f,false)
                        .localRotation=Quaternion.Euler(0,180,0);
                    for(int i=-1;i<=1;i+=2)
                        art.Round(shell,new Vector3(i*.078f,h*.926f,.181f),new Vector3(.025f,.033f,.025f),art.White);
                }
            }
            if(Code=="015"||Code=="2521"||Code=="027")
            {
                for (int i=0;i<8;i++)
                {
                    float t=i*.7854f;
                    Vector3 p=new Vector3(0,h*(.58f+.14f*Mathf.Sin(i)),0);
                    Vector3 bend=p+new Vector3(Mathf.Sin(t)*w,.35f,Mathf.Cos(t)*w);
                    Vector3 end=bend+new Vector3(Mathf.Sin(t)*.18f,-(.29f+.14f*i),Mathf.Cos(t)*.26f);
                    Material finish=Code=="015"?iron:black;
                    art.Pipe(shell,p,bend,.085f,finish);
                    art.Pipe(shell,bend,end,.076f,finish);
                }
            }
        }

        void DrawLimb(int index, IndustrialArt art, float reach, Material fabric, Material skin)
        {
            if (joints==null) joints=new Transform[4];
            bool arm=index<2;
            int side=index%2==0?-1:1;
            var joint=limbs[index];
            bool gaunt=Code=="096"||Code=="966"||Code=="106";
            float girth=(arm?.164f:.192f) * (gaunt?.70f:Code=="1000"?1.43f:1)*Mathf.Min(1,height/1.49f);
            float part=reach*.515f;
            bool plated=Profile?.form=="armour";
            bool workwear=Code=="008" || Code=="3008-2";
            art.Facet(joint,arm?"Плечо":"Бедро",Vector3.down*(part*.46f),
                new Vector3(girth*1.21f,part*1.23f,girth*1.14f),fabric,profile:art.Calf);
            var distal=IndustrialArt.Group(joint,arm?"Локоть":"Колено",Vector3.down*part);
            joints[index]=distal;
            art.Round(distal,Vector3.zero,Vector3.one*(girth*.93f),fabric);
            art.Facet(distal,arm?"Предплечье":"Голень",Vector3.down*part*.466f,
                new Vector3(girth*.96f,part*1.014f,girth),arm && gaunt?skin:fabric,profile:art.Calf);
            if(plated || workwear || Code=="049")
            {
                var trim=plated ? art.Paint("#A6804F",.73f) : Code=="049" ? art.Beam : art.Amber;
                var pad=arm?Vector3.back:Vector3.forward;
                art.Round(distal,pad*girth*.36f,new Vector3(.92f,1.16f,.52f)*girth,art.Rubber);
                art.Round(distal,pad*girth*.48f,new Vector3(.74f,.91f,.38f)*girth,plated?trim:art.Metal);
                art.Facet(distal,"Манжета",Vector3.down*part*.698f,new Vector3(girth,.132f,girth),art.Rubber);
                art.Facet(distal,"Кант",Vector3.down*part*.58f,new Vector3(girth*1.027f,.032f,girth*1.027f),trim);
                if(arm)
                {
                    art.Round(joint,Vector3.down*.023f,new Vector3(1.47f,1.37f,1.57f)*girth,plated?art.Metal:fabric);
                    art.Facet(joint,"Обод",Vector3.down*.091f,new Vector3(girth*1.38f,.04f,girth*1.38f),trim);
                }
                else art.Round(distal,Vector3.forward*girth*.315f,new Vector3(.82f,1.1f,.57f)*girth,art.Beam);
            }
            if(!arm)
            {
                var foot=new Vector3(0,-part*.901f,.055f);
                art.Facet(distal,"Стопа",foot,new Vector3(girth,.125f,girth*1.71f),gaunt?skin:art.Rubber);
                if (plated || workwear)
                {
                    art.Box(distal,"Подошва",foot-Vector3.up*.053f,new Vector3(girth,.046f,girth*1.56f),art.Rubber);
                    art.Round(distal,foot+Vector3.forward*girth*.547f,new Vector3(.924f,.683f,.84f)*girth,art.Beam);
                }
                return;
            }
            var glove=Code=="049" || plated || workwear ? art.Rubber : skin;
            var palm=new Vector3(0,-part*.987f,.015f);
            art.Round(distal,palm,new Vector3(girth*.685f,girth*1.26f,girth),glove);
            if (height<1.38f || Code=="173") return;
            art.Pipe(distal,palm+Vector3.forward*.048f,palm+new Vector3(-side*.076f,-.087f,.099f),.048f,glove);
            for(int i=0;i<4;i++)
            {
                float offset=i-1.5f;
                Vector3 p=palm+new Vector3(0,-girth*.33f,girth*.21f*offset);
                float len=(gaunt?.24f:.113f)*(1.07f-.139f*Mathf.Abs(offset-.28f));
                var knuckle=p+new Vector3(-side*.012f,-len*.62f,offset*.015f);
                var tip=knuckle+new Vector3(-side*.044f,-len*.38f,offset*.006f);
                art.Pipe(distal,p,knuckle,.036f,glove);
                art.Pipe(distal,knuckle,tip,.031f,glove);
                if(gaunt || Code=="811")
                    art.Cone(distal,tip+new Vector3(-side*.016f,-.015f,0),new Vector3(.033f,.081f,.032f),art.Beam)
                        .localRotation=Quaternion.Euler(0,0,180-48*side);
            }
        }

        void PoseLimb(int index,float pose,bool moving,bool chasing,float distance)
        {
            bool arm=index<2;
            int side=index%2==0?-1:1;
            float twist=0, spread=0;
            float bend=arm?-17:7;
            bool cry=Code=="096" && windup!=0;
            if (arm)
            {
                spread=side*(chasing?12:5);
                if (cry)
                {
                    pose=-36;
                    spread=side*17;
                    twist=side*27;
                    bend=-133;
                }
                else if (chasing)
                {
                    float strike=attackTimer<.25f && distance<2.1f ? .95f : 0;
                    pose=pose*.56f-24-strike*55;
                    bend=-25+strike*19;
                }
                else if(Code=="049" || Code=="049-2" || Code=="966") { pose-=13; bend=-34; }
            }
            else if (moving) bend=4+Mathf.Max(0,-pose*.65f);
            if (Code=="173") { bend=arm?-37:0; pose=arm?-11:pose; }
            limbs[index].localRotation=Quaternion.Euler(pose,twist,spread);
            joints[index].localRotation=Quaternion.Euler(bend,0,0);
            if(index!=0) return;
            float idle=Code=="173"?0:Mathf.Sin(Time.time*1.91f+Home.x);
            if (mandible!=null)
            {
                float gape=Code=="096" && windup==0? -42 : -8;
                mandible.localRotation=Quaternion.Euler(gape+idle*6,0,0);
            }
            float lean=Code=="173"?0:cry?11:chasing?7:2;
            shell.localRotation=Quaternion.Euler(lean+idle,0,0);
            shell.localPosition=Vector3.up*(moving?.032f*Mathf.Abs(Mathf.Sin(walkClock)):.008f*idle);
        }
    }
}
