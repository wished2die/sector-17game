# CPU oracle compiles the actual production deterministic reveal layout.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$cs=[IO.File]::ReadAllText((Join-Path $root 'Assets/Sector17/Runtime/NightmareRevealLayout.cs'))
$h=@'
namespace Sector17
{
    public static class NightmareLayoutOracle
    {
        static int checks;
        static void Check(bool yes,string message){checks++;if(!yes)throw new System.Exception(message);}
        public static string Run()
        {
            for(int seed=0;seed<1024;seed++){
                var a=NightmareRevealLayout.Create(seed);var b=NightmareRevealLayout.Create(seed);
                Check(a.Length==16&&b.Length==16,"fixed bounded eye count");
                int left=0,right=0;float low=1000,high=0;
                for(int i=0;i<a.Length;i++){
                    var e=a[i];var repeat=b[i];float r=e.Width*.56f+9;
                    Check(e.X==repeat.X&&e.Y==repeat.Y&&e.Angle==repeat.Angle&&e.Width==repeat.Width&&e.OpenAt==repeat.OpenAt,"deterministic layout");
                    float x=e.X*1280,y=e.Y*720;
                    Check(x-r>=0&&x+r<=1280&&y-r>=0&&y+r<=720,"fully onscreen rotated sprite");
                    if(e.X<.5f){left++;Check(x+r<=405.001f,"left central exclusion");}else{right++;Check(x-r>=874.999f,"right central exclusion");}
                    low=System.Math.Min(low,e.Width);high=System.Math.Max(high,e.Width);
                    for(int j=0;j<i;j++){
                        float dx=x-a[j].X*1280,dy=y-a[j].Y*720,spacing=r+a[j].Width*.56f+9;
                        Check(dx*dx+dy*dy>=spacing*spacing-1f,"nonoverlapping eye layout");
                    }
                    Check(e.OpenAt>=NightmareRevealLayout.EyesBegin&&e.OpenAt+e.Duration<NightmareRevealLayout.ClassAt,"title then all eye openings then class");
                    Check(NightmareRevealLayout.Aperture(e,e.OpenAt)==0f&&NightmareRevealLayout.Aperture(e,NightmareRevealLayout.ClassAt)==1f,"closed to actual full aperture");
                    float prev=0;
                    for(int k=0;k<=20;k++){float q=NightmareRevealLayout.Aperture(e,e.OpenAt+e.Duration*k/20f);Check(q>=prev&&q<=1,"continuous monotone opening");prev=q;}
                }
                Check(left==8&&right==8&&high-low>1,"irregular natural sides and variety");
            }
            Check(NightmareRevealLayout.TitleAlpha(0)==0&&NightmareRevealLayout.TitleAlpha(1)==1&&NightmareRevealLayout.RevealAlpha(4)==0&&NightmareRevealLayout.RevealAlpha(5)==1,"smooth independent title and class phases");
            Check(NightmareRevealLayout.PresentedDelta(-1,4.0)==0,"loading before visible frame cannot consume sequence");
            Check(System.Math.Abs(NightmareRevealLayout.PresentedDelta(4.0,4.016)-.016)<1e-8,"ordinary unscaled frame");
            Check(NightmareRevealLayout.PresentedDelta(4,8)==.15&&NightmareRevealLayout.PresentedDelta(8,4)==0,"stalls and clock changes capped");
            return "NIGHTMARE_LAYOUT_PASS assertions="+checks+" seeds=1024 eyes=16";
        }
    }
}
'@
if(-not ('Sector17.NightmareLayoutOracle' -as [type])){Add-Type -TypeDefinition ($cs+"`n"+$h)}
[Sector17.NightmareLayoutOracle]::Run()
$d=[IO.File]::ReadAllText((Join-Path $root 'Assets/Sector17/Runtime/ClassDossier.cs'))
$e=[IO.File]::ReadAllText((Join-Path $root 'Assets/Sector17/Runtime/ExpeditionUI.cs'))
$p=[IO.File]::ReadAllText((Join-Path $root 'Assets/Sector17/Runtime/SectorGame.cs'))
foreach($x in @(
 ($d.Contains('Time.unscaledTimeAsDouble')),
 ($d.Contains('Event.current.type!=EventType.Repaint||nightmareLastPaintFrame==Time.frameCount')),
 ($d.Contains('NightmareRevealLayout.PresentedDelta(nightmareLastPaintAt,now)')),
 ($d.Contains('Resources.Load<Texture2D>("Sector17/NightmareEye")')),
 ($d.Contains('GUI.DrawTextureWithTexCoords')),
 ($d.Contains('NightmareRevealLayout.Aperture(e,t)')),
 ($d.Contains('SCP-"+RoleName(role)')),
 ($d.Contains('NightmareRevealLayout.RevealAlpha(t)')),
 ($d -notmatch 'dossierSheet|tornFile|dossierHand|Sector17/Dossier|Sector17/TornFile'),
 ($d -notmatch 'UnityEngine.Random'),
 ($e.Contains('if(choice==Panel.Dossier&&panel!=choice)BeginNightmareReveal();')),
 ($e.Contains('if(panel==Panel.Dossier&&choice!=Panel.Dossier)EndNightmareReveal();')),
 ($e.Contains('if (panel == Panel.Dossier && !choice.HasValue) ArrivalNotice();')),
 ($p.Contains('Open(respawn ? (Panel?)null : Panel.Dossier);'))
)){if(!$x){throw 'Nightmare original arrival/skip/role source contract failed'}}
'NIGHTMARE_SOURCE_PASS'
