using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static readonly Color RadioCase=new Color(.09f,.115f,.112f,.97f);
        static readonly Color RadioGlass=new Color(.025f,.062f,.047f,.98f);
        static readonly Color RadioAmber=new Color(1f,.66f,.25f);
        static readonly Color RadioOxide=new Color(.40f,.45f,.37f);
        static string RadioTime(float seconds){int n=Mathf.Max(0,Mathf.FloorToInt(seconds));return (n/60).ToString("00")+":"+(n%60).ToString("00");}
        void DrawFieldRadio()
        {
            if(!driving || drivenCar.Wrecked || LanTyping)return;
            var deck=cabinRadio;
            bool menu=radioMenu && GameKeys.Held(KeyCode.LeftShift) && GameKeys.Held(KeyCode.U) && Application.isFocused;
            if(!menu && (!deck || !deck.Active))return;
            // Small field instrument, above the hotbar, left of the reticle.
            float x=34f,y=menu?226f:390f,w=348f,h=menu?252f:112f;
            Fill(new Rect(x+4,y+5,w,h),new Color(0,0,0,.60f));
            Fill(new Rect(x,y,w,h),RadioCase);
            Fill(new Rect(x,y,w,2),RadioOxide);
            Fill(new Rect(x,y+2,3,h-2),RadioOxide);
            Fill(new Rect(x+w-3,y+2,3,h-2),new Color(.018f,.026f,.024f));
            Fill(new Rect(x+11,y+8,w-22,26),new Color(.16f,.18f,.15f));
            Fill(new Rect(x+12,y+12,4,17),RadioAmber);
            Label(x+22,y+8,208,24,"S17 / ПОЛЕВОЙ ПРИЁМНИК",small,RadioAmber);
            Label(x+242,y+8,93,24,"ЛОКАЛЬНО",small,RadioOxide);
            Fill(new Rect(x+11,y+37,w-22,h-49),RadioGlass);
            for(int i=0;i<4;i++){
                float sx=i%2==0?x+4:x+w-8,sy=i<2?y+4:y+h-8;
                Fill(new Rect(sx,sy,4,4),RadioOxide);Fill(new Rect(sx+1,sy+1,2,2),Color.black);
            }
            if(!deck)return;
            if(menu){
                int n=deck.OptionCount;
                Label(x+20,y+39,w-40,20,"ВЫБОР ЗАПИСИ   ·   КОЛЕСО",small,RadioOxide);
                if(n==0){
                    Label(x+22,y+89,w-44,28,"РАДИОТЕКА ПУСТА",text,RadioAmber);
                    Label(x+22,y+117,w-44,28,"MP3 / OGG / WAV → Radio",small,Muted);
                }else{
                    for(int row=-2;row<=2;row++){
                        if(n<5 && (row<-(n/2)||row>(n-1)/2))continue;
                        int idx=((radioChoice+row)%n+n)%n;
                        float yy=y+59+(row+2)*27;
                        bool selected=row==0;
                        if(selected){Fill(new Rect(x+17,yy,w-34,26),new Color(.28f,.19f,.075f));Fill(new Rect(x+17,yy,3,26),RadioAmber);}
                        Label(x+24,yy,40,26,idx==n-1?"ALL":(idx+1).ToString("00"),small,selected?RadioAmber:RadioOxide);
                        Label(x+67,yy,w-91,26,deck.OptionTitle(idx),text,selected?RadioAmber:Muted);
                    }
                    Label(x+22,y+200,w-44,20,(radioChoice+1).ToString("00")+" / "+n.ToString("00")+"   ·   ОТПУСТИТЬ: ВЫБРАТЬ",small,RadioAmber);
                }
                Label(x+22,y+221,w-44,20,"Shift+U  ·  коротко: вкл / выкл",small,RadioOxide);
            }else{
                Label(x+21,y+39,w-42,24,deck.CurrentTitle,text,RadioAmber);
                string mode=deck.Status==CarLocalRadio.Mode.Loading?"ЗАГРУЗКА":deck.Jam?"ДЖЕМ":"ПОВТОР";
                Label(x+22,y+65,148,20,mode,small,Muted);
                Label(x+177,y+65,154,20,RadioTime(deck.PlaybackSeconds)+" / "+RadioTime(deck.Duration),small,RadioAmber);
                float progress=deck.Duration>0?Mathf.Clamp01(deck.PlaybackSeconds/deck.Duration):0;
                Fill(new Rect(x+22,y+87,w-44,4),new Color(.16f,.22f,.16f));
                Fill(new Rect(x+22,y+87,(w-44)*progress,4),RadioAmber);
            }
        }
    }
}
