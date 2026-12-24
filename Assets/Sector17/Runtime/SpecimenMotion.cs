using UnityEngine;

namespace Sector17
{
    internal sealed partial class Creature
    {
        static readonly string[] Coats = { "#4D5856", "#9E683F", "#7C4741", "#676244", "#767F8E", "#A08961" };

        Material Coat(IndustrialArt art)
        {
            switch (Code)
            {
                case "1507": return art.Paint("#CE817F");
                case "538":
                case "023": return art.Rubber;
                case "548":
                case "059-fr": return art.Paint("#71ABC6", .12f, .29f);
                case "2295": return art.Paint("#AB7459");
                case "939": return art.Paint("#9D3727");
                case "682": return art.Paint("#4E5949");
                default:
                    int tint = (int)((uint)WorldLayout.TextSeed(Profile.key) % Coats.Length);
                    return art.Paint(Coats[tint]);
            }
        }

        void DrawSpecimen(IndustrialArt art)
        {
            Material skin = Coat(art);
            var bone = art.Paint("#BEAF94", .53f);
            var eyeColor = Profile.passive ? art.Green : art.Red;
            limbs = System.Array.Empty<Transform>();
            float w = Mathf.Clamp(Profile.width, .4f, 1.26f);
            float h = height;
            switch (Profile.form)
            {
                case "eye":
                    float r = Mathf.Clamp(h * .83f, .37f, .86f);
                    art.Round(shell,new Vector3(0,h*.53f,0), Vector3.one * r,skin);
                    art.Round(shell,new Vector3(0,h*.55f,r*.36f),Vector3.one*r*.55f,bone);
                    art.Round(shell,new Vector3(0,h*.55f,r*.58f),Vector3.one*r*.26f,art.Rubber);
                    art.Round(shell,new Vector3(.031f,h*.58f,r*.68f),Vector3.one*r*.063f,eyeColor);
                    if (Code == "160")
                    {
                        art.Pipe(shell,Vector3.left*.59f+Vector3.up*.39f,Vector3.right*.59f+Vector3.up*.39f,.104f,art.Metal);
                        for (int i = -1; i <= 1; i += 2)
                            art.Facet(shell,"Ротор",new Vector3(i*.53f,.43f,0),new Vector3(.39f,.059f,.39f),art.Beam);
                    }
                    break;
                case "snail":
                    art.Round(shell,new Vector3(0,.15f,0), new Vector3(.44f,.24f,.86f), skin);
                    var spiral = art.Round(shell,new Vector3(0,.39f,-.093f), new Vector3(.50f,.53f,.52f),bone);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Vector3 last=new Vector3(s*.491f,0,0);
                        for(int n=1;n<=29;n++)
                        {
                            float radius=n*.0147f;
                            Vector3 p=new Vector3(s*Mathf.Sqrt(.251f-radius*radius),
                                radius*Mathf.Sin(.416f*n),radius*Mathf.Cos(.416f*n));
                            art.Pipe(spiral,last,p,.043f+n*.0011f,skin);
                            last=p;
                        }
                    }
                    for (int i = -1; i <= 1; i += 2)
                    {
                        var tip = new Vector3(i*.17f,.49f,.41f);
                        art.Pipe(shell,new Vector3(0,.16f,.31f),tip,.043f,skin);
                        art.Round(shell,tip,Vector3.one*.081f,eyeColor);
                    }
                    break;
                case "crawler":
                    art.Round(shell,new Vector3(0,.22f,-.08f),new Vector3(.46f,.31f,.65f),skin);
                    art.Round(shell,new Vector3(0,.24f,.24f),new Vector3(.31f,.22f,.26f),art.Rubber);
                    limbs = new Transform[8];
                    for (int i = 0; i < 8; i++)
                    {
                        int side = i % 2 == 0 ? -1 : 1;
                        var leg = IndustrialArt.Group(shell,"Конечность",new Vector3(side*.14f,.25f,(i/2-1.5f)*.13f));
                        var joint = new Vector3(side*.23f,.16f, (i / 2 - 1.5f) * .11f);
                        art.Pipe(leg, Vector3.zero, joint, .067f, skin);
                        var ankle=joint+new Vector3(side*.173f,-.292f,.025f);
                        art.Round(leg,joint,Vector3.one*.081f,art.Beam);
                        art.Pipe(leg,joint,ankle,.049f,skin);
                        var talon=new Vector3(side*.052f,-.117f,.031f);
                        art.Cone(leg,ankle+talon*.5f,new Vector3(.054f,talon.magnitude,.054f),art.Rubber)
                            .localRotation=Quaternion.FromToRotation(Vector3.up,talon);
                        limbs[i] = leg;
                    }
                    for (int i = -1; i <= 1; i+=2) art.Round(shell,new Vector3(.08f*i,.27f,.34f),Vector3.one*.062f,eyeColor);
                    break;
                case "wing":
                    art.Round(shell,new Vector3(0,.38f,0),new Vector3(.18f,.18f,.67f),skin);
                    limbs = new Transform[2];
                    for (int i = 0; i < 2; i++)
                    {
                        int side = i == 0 ? -1 : 1;
                        var wing = IndustrialArt.Group(shell,"Крыло",new Vector3(0,.41f,0));
                        var wrist=new Vector3(side*.361f,.087f,.167f);
                        var tip=new Vector3(side*.79f,-.013f,.064f);
                        art.Pipe(wing,Vector3.forward*.118f,wrist,.059f,skin);
                        art.Pipe(wing,wrist,tip,.037f,skin);
                        for(int j=0;j<8;j++)
                        {
                            float t=j/7f;
                            var start=t<.5f ? Vector3.Lerp(Vector3.forward*.118f,wrist,2*t)
                                           : Vector3.Lerp(wrist,tip,2*t-1);
                            var blade=new Vector3(side*(.217f-.114f*t),-.063f,-.48f+.272f*t*t);
                            art.Cone(wing,start+blade*.46f,new Vector3(.203f,blade.magnitude,.059f),
                                Code=="553" && j%2==0 ? art.Green : skin).localRotation=Quaternion.LookRotation(Vector3.up,blade);
                        }
                        limbs[i] = wing;
                    }
                    break;
                case "bird":
                    art.Round(shell,new Vector3(0,h*.53f,0),new Vector3(.51f,h*.35f,.7f),skin);
                    art.Pipe(shell,new Vector3(0,h*.53f,.22f),new Vector3(0,h*.88f,.32f),.12f,skin);
                    art.Round(shell,new Vector3(0,h*.88f,.32f),new Vector3(.25f,.31f,.31f),skin);
                    art.Cone(shell,new Vector3(0,h*.875f,.51f),new Vector3(.154f,.33f,.175f),art.Rubber)
                        .localRotation = Quaternion.Euler(102,0,0);
                    for(int side=-1;side<=1;side+=2)
                    {
                        art.Round(shell,new Vector3(side*.105f,h*.896f,.383f),Vector3.one*.046f,eyeColor);
                        for(int j=0;j<5;j++)
                            art.Cone(shell,new Vector3(side*(.16f+.02f*j),h*(.58f-.027f*j),-.148f+.032f*j),
                               new Vector3(.126f,.627f-.032f*j,.177f),j==4?art.Beam:skin)
                               .localRotation=Quaternion.Euler(-102,j*side*3,0);
                    }
                    WalkLegs(art,skin,h*.5f,.14f,0,.057f,2);
                    break;
                default:
                    bool reptile = Profile.form == "reptile";
                    float length = reptile ? w*1.68f : w*1.25f;
                    art.Round(shell,new Vector3(0,h*.49f,0),new Vector3(w*.81f,h*.54f,length),skin);
                    art.Round(shell,new Vector3(0,h*.68f,length*.43f),new Vector3(w*.62f,h*.43f,w*.62f),reptile ? bone : skin);
                    for (int i = -1; i <= 1; i+=2)
                    {
                        art.Round(shell,new Vector3(i*w*.14f,h*.71f,length*.43f+w*.26f),Vector3.one * (.083f * w),eyeColor);
                        if (!reptile) art.Round(shell,new Vector3(i*w*.198f,h*.827f,length*.39f),
                            new Vector3(w*.22f,h*(Code == "524" ? .66f : .22f),w*.16f),skin);
                    }
                    if (reptile)
                    {
                        Vector3 snout=new Vector3(0,h*.656f,length*.43f+w*.301f);
                        art.Round(shell,snout,new Vector3(.45f*w,.169f*h,.397f*w),bone);
                        art.Round(shell,snout-Vector3.up*.067f*h,new Vector3(.418f*w,.077f*h,.371f*w),art.Rubber);
                        art.Round(shell,snout-Vector3.up*.101f*h,new Vector3(.398f*w,.092f*h,.368f*w),skin);
                        for(int s=-1;s<=1;s+=2)
                        {
                            for(int j=0;j<5;j++)
                            {
                                float a=.21f+j*.296f;
                                var tooth=new Vector3(s*.188f*w*Mathf.Sin(a),-.069f*h,.177f*w*Mathf.Cos(a));
                                art.Cone(shell,snout+tooth,new Vector3(.053f*w,h*(j%2==0?.096f:.058f),.042f*w),bone)
                                    .localRotation=Quaternion.Euler(180,0,0);
                            }
                            art.Cone(shell,new Vector3(s*.218f*w,.829f*h,length*.37f),
                                new Vector3(w*.163f,w*.427f,w*.187f),bone).localRotation=Quaternion.Euler(-48,0,-s*28);
                        }
                        art.Cone(shell,new Vector3(0,h*.41f,-length*.64f), new Vector3(w*.42f,length*.84f,w*.38f),skin)
                            .localRotation = Quaternion.Euler(-96,0,0);
                        for (int i = -2; i <= 2; i++)
                            art.Cone(shell,new Vector3(0,h*.723f,i*length*.136f),new Vector3(.19f,h*(.308f-.051f*Mathf.Abs(i)),.21f),bone)
                                .localRotation=Quaternion.Euler(-28,0,0);
                    }
                    WalkLegs(art,skin,h*.48f,w*.245f,length*.26f,w*.18f,Code == "529" ? 2 : 4);
                    break;
            }
        }

        void WalkLegs(IndustrialArt art, Material surface, float reach, float spread, float stride, float width, int count)
        {
            limbs = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                var hip = IndustrialArt.Group(shell,"Лапа",new Vector3(side * spread,reach,i < 2 ? stride : -stride));
                var knee = new Vector3(side*.045f, -reach*.51f, -.084f);
                art.Pipe(hip,Vector3.zero,knee,width*1.22f,surface);
                art.Round(hip,knee,Vector3.one*width*1.316f,surface);
                art.Pipe(hip,knee,Vector3.down*reach,width,surface);
                art.Round(hip,new Vector3(0,-reach+.025f,.034f),new Vector3(width*1.3f,.095f,width*1.86f),art.Rubber);
                for(int toe=-1;toe<=1;toe++)
                    art.Cone(hip,new Vector3(toe*width*.409f,-reach+.031f,.034f+width*.812f),
                        new Vector3(width*.337f,width*.757f,.076f),art.Beam).localRotation=Quaternion.Euler(101,toe*17,0);
                limbs[i] = hip;
            }
        }

        void SpecimenEffects(SectorGame game, float distance, float dt)
        {
            // SCP-682 regeneration is owned by the dedicated boss state machine.
            // 966 visibility is now maintained by its dedicated sleep-hunter path.
            if (Code == "178")
            {
                phaseHidden = !game.Wearing178;
                if (shell.gameObject.activeSelf == phaseHidden) shell.gameObject.SetActive(!phaseHidden);
            }
            if (distance > 8 || Time.time < specialAt || !Interior.Clear(Position, game.PlayerPosition)) return;
            if (Code == "2295" && game.Hurt && distance < 2.4f)
            {
                game.TreatWound();
                specialAt = Time.time + 4;
            }
            if ((Code == "939" || Code == "049-2" || Code == "106") && distance < 7)
            {
                if(!RosterVisual||!RosterVisual.HasVoice)
                    game.Spatial("patient_breath" + Random.Range(0,3),Position,.37f,11);
                specialAt = Time.time + 5.2f;
            }
            if (Code == "594" && distance < 2)
            {
                game.Spatial("relay",Position,.46f,8);
                specialAt = Time.time + 8;
            }
        }
    }
}
