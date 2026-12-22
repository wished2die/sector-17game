using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        Texture2D talentDisc, talentBackdrop;
        Texture2D talentArt, talentIcons;
        GUIStyle talentCaption, talentNumber, talentGlyph, talentRank, talentSector, talentStatus;
        static readonly Color Bronze = new Color32(213,166,97,255);
        static readonly Color Plate = new Color32(12,16,19,255);

        void TalentAssets()
        {
            if (talentDisc != null) return;
            talentArt=Resources.Load<Texture2D>("Sector17/TalentBackdrop");
            talentIcons=Resources.Load<Texture2D>("Sector17/TalentIcons");
            talentDisc = new Texture2D(96,96,TextureFormat.RGBA32,false);
            talentDisc.hideFlags=HideFlags.DontSave;
            for(int y=0;y<96;y++) for(int x=0;x<96;x++)
            {
                float radius=Vector2.Distance(new Vector2(x,y),new Vector2(47.5f,47.5f))/47;
                // Smooth just the last pixels of the rim. The centre masks the connection lines.
                float alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.95f,1,radius));
                talentDisc.SetPixel(x,y,new Color(1,1,1,alpha));
            }
            talentDisc.wrapMode=TextureWrapMode.Clamp;
            talentDisc.Apply(false,true);
            talentBackdrop=new Texture2D(320,180,TextureFormat.RGB24,false);
            talentBackdrop.hideFlags=HideFlags.DontSave;
            for(int y=0;y<180;y++) for(int x=0;x<320;x++)
            {
                float noise=Mathf.PerlinNoise(x*.11f,y*.11f)*.017f+Mathf.PerlinNoise(x*.8f,y*.8f)*.009f;
                float vignette=Mathf.Clamp01(1-Vector2.Distance(new Vector2(x,y),new Vector2(192,90))/210);
                talentBackdrop.SetPixel(x,y,new Color(.016f+noise+vignette*.022f,.019f+noise+vignette*.024f,.019f+noise+vignette*.023f));
            }
            talentBackdrop.Apply();
            talentCaption=new GUIStyle(small){fontSize=12,alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Clip};
            talentCaption.normal.textColor=Color.white;
            talentNumber=new GUIStyle(header){fontSize=42,alignment=TextAnchor.MiddleCenter};
            talentSector=new GUIStyle(talentNumber){fontSize=26};
            talentRank=new GUIStyle(talentCaption){
                fontSize=13,fontStyle=FontStyle.Bold,padding=new RectOffset(),
                wordWrap=false,clipping=TextClipping.Overflow
            };
            talentStatus=new GUIStyle(small){fontSize=12,wordWrap=true};
            talentStatus.normal.textColor=Color.white;
            talentGlyph=new GUIStyle(centered){fontSize=18,fontStyle=FontStyle.Bold};
        }

        void Disc(Vector2 p,float radius,Color color)
        {
            var old=GUI.color;
            GUI.color=color;
            GUI.DrawTexture(new Rect(p.x-radius,p.y-radius,radius*2,radius*2),talentDisc,ScaleMode.StretchToFill,true);
            GUI.color=old;
        }

        void Medal(Vector2 p,float radius,int sides,Color color)
        {
            for(int n=0;n<sides;n++)
            {
                float a=n*Mathf.PI*2/sides-Mathf.PI*.5f;
                float b=(n+1)*Mathf.PI*2/sides-Mathf.PI*.5f;
                Segment(p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,
                    p+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,1.4f,color);
            }
        }

        Vector2 TalentPoint(int index)
        {
            // Preserve all prerequisites and saved node IDs while spreading the three paths across the canvas.
            Vector2 v=Skills[index].Pos;
            return new Vector2(482,310)+skillPan+new Vector2(v.x*1.50f,v.y*1.06f)*skillZoom;
        }

        void AttributePanel()
        {
            Fill(new Rect(44,134,228,429),Plate);
            for(int side=0;side<2;side++)
            {
                float x=44+227*side, y=134+428*side;
                Fill(new Rect(x,134,1,429),Bronze*.60f);
                Fill(new Rect(44,y,228,1),Bronze);
                Fill(new Rect(48,y+(side==0?4:-4),220,1),Bronze*.40f);
                for(int tick=0;tick<27;tick++)
                    Fill(new Rect(x-1,151+tick*15,3,1),Bronze*.6f);
            }
            if(talentCrest!=null) GUI.DrawTexture(new Rect(50,86,216,96),talentCrest);
            Label(127,111,62,46,"17",talentSector,Bronze);
            Label(60,183,196,24,"ОЧКИ ТАЛАНТОВ",talentCaption,Ink);
            Label(60,203,196,54,state.points.ToString(),talentNumber,Signal);
            Fill(new Rect(60,263,196,1),Bronze*.55f);
            Label(60,270,196,22,"АТРИБУТЫ",talentCaption,Bronze);
            for(int b=0;b<BranchNames.Length;b++)
            {
                float y=327+b*64;
                var p=new Vector2(83,y);
                Color channel=BranchColor[b];
                Disc(p,26,Color.Lerp(Plate,channel,.09f));
                DrawIcon(visorDial,p,55,channel);
                DrawIcon(attributeIcons[b],p,37,Color.white);
                Label(119,y-23,110,30,BranchNames[b],text,Ink);
                Label(219,y-23,38,31,Stat(b).ToString("0"),talentSector,channel);
                for(int rank=0;rank<AttributeRanks;rank++)
                    Fill(new Rect(122+26*rank,y+12,23,4),rank<state.ranks[b] ? channel : Color.Lerp(Plate,channel,.22f));
            }
            Fill(new Rect(60,491,196,1),Bronze*.55f);
            Label(60,500,196,25,"ОПЫТ  "+state.experience+" / 100",talentCaption,Muted);
            Meter(67,533,182,4,state.experience/100f,Bronze);
        }

        void AttributeNode(Talent node,Vector2 p,float r,bool bought,bool available,bool highlighted)
        {
            Color channel=BranchColor[node.Branch];
            // The break in the instrument ring leaves the rank visible without covering the symbol.
            Color rim=highlighted ? Color.white : bought || available ? channel : Color.Lerp(Plate,channel,.55f);
            Disc(p,r+2,Plate);
            Disc(p,r-2,Color.Lerp(Plate,channel,bought ? .29f : available ? .12f : .045f));
            DrawIcon(visorDial,p,2.1f*r,rim);
            DrawIcon(attributeIcons[node.Branch],p,1.42f*r,
                bought || available || highlighted ? Color.white : new Color(.71f,.71f,.71f));
            var tag=p+new Vector2(.79f,.75f)*Mathf.Max(15,r);
            Disc(tag,8.4f,Plate);
            if(bought) Disc(tag,7.3f,channel);
            // Reserve a full text line even at minimum zoom and non-integer screen scales.
            Label(tag.x-16,tag.y-15,32,30,node.RankLabel,talentRank,bought ? Plate : channel);
        }

        void TalentScreen()
        {
            TalentAssets();
            GUI.DrawTexture(new Rect(-uiPadX/uiScale,-uiPadY/uiScale,Screen.width/uiScale,Screen.height/uiScale),talentBackdrop);
            Color steel=new Color(.40f,.43f,.40f), gold=Bronze;
            Fill(new Rect(22,18,1236,1),steel);
            Fill(new Rect(22,69,1236,1),steel);
            Label(40,29,220,27,"СЕКТОР 17  /  "+RoleName(state.role),small);
            Label(490,27,340,29,"ТАЛАНТЫ ИССЛЕДОВАТЕЛЯ",centered,Ink);
            Fill(new Rect(533,67,252,3),gold);
            if(Button(1115,28,119,29,$"Закрыть [{GameKeys.Label(KeyCode.J)}]")) Open(null);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side<0?22:1257;
                Segment(new Vector2(x,82),new Vector2(x,675),1,steel*.48f);
                for(int end=0;end<2;end++)
                {
                    float y=end==0?83:675;
                    Medal(new Vector2(x,y),12,8,gold);
                    Segment(new Vector2(x,y),new Vector2(x-side*30,y),2,steel);
                }
            }
            AttributePanel();
            var canvas=new Rect(285,85,945,584);
            GUI.BeginGroup(canvas);
            if(talentArt!=null)
            {
                var previous=GUI.color;
                GUI.color=new Color(.79f,.79f,.79f,.82f);
                GUI.DrawTexture(new Rect(0,0,945,584),talentArt,ScaleMode.ScaleAndCrop);
                GUI.color=previous;
                Fill(new Rect(0,0,945,584),new Color(.01f,.018f,.016f,.22f));
            }
            var e=Event.current;
            if(new Rect(0,0,945,584).Contains(e.mousePosition))
            {
                if(e.type==EventType.ScrollWheel)
                {
                    float old=skillZoom;
                    skillZoom=Mathf.Clamp(skillZoom-e.delta.y*.045f,.65f,1.65f);
                    var aim=e.mousePosition-new Vector2(482,310);
                    skillPan=aim-(aim-skillPan)*(skillZoom/old);
                    e.Use();
                }
                else if(e.type==EventType.MouseDrag && e.button==0){skillPan+=e.delta; e.Use();}
                else if(e.type==EventType.MouseDown && e.button==1){skillZoom=1;skillPan=Vector2.zero;e.Use();}
            }
            // A subdued central insignia echoes the character illustration in the reference.
            var origin=TalentPoint(0);
            for(int ring=0;ring<4;ring++) Medal(origin,71+ring*19,12,new Color(.19f,.22f,.19f,.32f));
            for(int ring=0;ring<3;ring++)
            {
                float radius=54+ring*28;
                for(int n=0;n<24;n++)
                {
                    float a=n*Mathf.PI/12;
                    var direction=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    Segment(origin+direction*(radius-3),origin+direction*(radius+3),1,new Color(.38f,.34f,.25f,.42f));
                }
            }
            for(int i=1;i<Skills.Length;i++)
            {
                bool active=state.skills[Skills[i].Parent];
                var a=TalentPoint(Skills[i].Parent);var b=TalentPoint(i);
                Segment(a,b,3,new Color(.006f,.009f,.009f));
                Color wire=BranchColor[Skills[i].Branch];
                Segment(a,b,state.skills[i]?2:1, state.skills[i]?wire:active?Color.Lerp(Plate,wire,.68f):new Color(.31f,.34f,.33f));
            }
            int hovered=-1;
            for(int i=0;i<Skills.Length;i++)
            {
                var node=Skills[i];var p=TalentPoint(i);
                bool main=node.Perk==Perk.Attribute, root=i==0;
                float r=(root?25:main?19:20)*Mathf.Min(1.15f,skillZoom);
                bool hover=new Rect(0,0,canvas.width,canvas.height).Contains(e.mousePosition)
                    && Vector2.Distance(e.mousePosition,p)<r+Mathf.Min(5,5*skillZoom);
                if(hover) hovered=i;
                bool bought=state.skills[i],available=Available(i);
                Color color=root?gold:BranchColor[node.Branch];
                if(hover || i==focusSkill)
                {
                    Disc(p,r+8,new Color(color.r,color.g,color.b,.12f));
                    Medal(p,r+5,main?16:8,color);
                }
                if(main) AttributeNode(node,p,r,bought,available,hover || i==focusSkill);
                else
                {
                    Disc(p,r+3,Plate);
                    Disc(p,r,bought?gold:available?color:steel);
                    Disc(p,r-1.6f,Color.black);
                    Medal(p,r+3,node.Branch==0?6:node.Branch==1?4:8,color*(bought || available?1:.7f));
                    if(talentIcons!=null)
                    {
                        int sprite=root?13:Mathf.Clamp((int)node.Perk-2,0,12);
                        var previous=GUI.color;
                        GUI.color=bought || hover?Color.white:available?new Color(.93f,.93f,.93f):new Color(.62f,.62f,.62f);
                        GUI.DrawTextureWithTexCoords(new Rect(p.x-r*.70f,p.y-r*.70f,r*1.4f,r*1.4f),talentIcons,
                            new Rect((sprite%4)*.25f, .75f-(sprite/4)*.25f,.25f,.25f),true);
                        GUI.color=previous;
                    }
                    else Label(p.x-r,p.y-r,2*r,2*r,root?"★":Glyph(node.Perk),talentGlyph,color);
                }
                if(bought) Disc(p+Vector2.up*r,2.4f,gold);
                if(hover && e.type==EventType.MouseDown && e.button==0)
                {
                    focusSkill=i;
                    if(available) BuyTalent(i);
                    e.Use();
                }
            }
            GUI.EndGroup();
            if(Time.unscaledTime<=noticeUntil) Toast(670);
            else Label(322,680,850,24,"ЛКМ изучить     ·     Перетаскивание — обзор     ·     Колесо — масштаб     ·     ПКМ — центр",talentCaption,Muted);
            int detail=hovered>=0?hovered:focusSkill;
            var chosen=Skills[detail];
            var tip=new Rect(48,575,219,93);
            bool attribute=chosen.Perk==Perk.Attribute;
            float indent=attribute?37:0;
            if(attribute) DrawIcon(attributeIcons[chosen.Branch],new Vector2(63,590),30,Color.white);
            Label(tip.x+indent,tip.y,tip.width-indent,30,chosen.Name,text,Ink);
            string status=state.skills[detail]?"ИЗУЧЕНО":Available(detail)?detail==0?"БЕСПЛАТНО":"ЦЕНА  1 ОЧКО":"ТРЕБУЕТСЯ "+Skills[chosen.Parent].Name;
            Label(48,611,219,49,status,talentStatus,gold);
            if(hovered>=0)
            {
                var pointer=Event.current.mousePosition;
                float x=Mathf.Clamp(pointer.x+27,290,931),y=Mathf.Clamp(pointer.y+24,104,475);
                float h=body.CalcHeight(new GUIContent(chosen.Text),282)+98;
                Fill(new Rect(x,y,308,h),new Color(.022f,.03f,.027f,.98f));
                Fill(new Rect(x,y,308,2),attribute?BranchColor[chosen.Branch]:gold);
                if(attribute) DrawIcon(attributeIcons[chosen.Branch],new Vector2(x+28,y+27),30,Color.white);
                Label(x+13+indent,y+12,282-indent,31,chosen.Name,text,Ink);
                Label(x+13,y+48,282,h-80,chosen.Text,body);
                Label(x+13,y+h-30,282,24,status,talentStatus,gold);
            }
        }

        static string Glyph(Perk perk)
        {
            switch(perk)
            {
                case Perk.Might:return "†";
                case Perk.Care:return "✚";
                case Perk.Armor:return "◈";
                case Perk.Anchor:return "⊥";
                case Perk.Dash:return "»";
                case Perk.Roll:return "↻";
                case Perk.Reach:return "↗";
                case Perk.Parry:return "×";
                case Perk.Pulse:return "◉";
                case Perk.Study:return "✧";
                case Perk.Frequency:return "≋";
                case Perk.Range:return "⊕";
                default:return "⌁";
            }
        }
    }
}
