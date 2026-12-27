# CPU-only oracle exercising the exact production completion certificate, no Unity/GPU launch.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$helper=[IO.File]::ReadAllText((Join-Path $root 'Assets/Sector17/Runtime/SectorRingCompletion.cs'))
$oracle=@"
namespace Sector17
{
    public static class SectorRingOracle
    {
        static long Key(int x,int z) => ((long)x<<32)|(uint)z;
        static bool Allowed(bool bounded,int x,int z) => !bounded || (x>=-133 && x<107 && z>=-55 && z<156);
        static int Scan(System.Collections.Generic.HashSet<long> cells,bool bounded,int x,int z,ref long visits)
        {
            int missing=0;
            for(int dz=-6;dz<=6;dz++) for(int dx=-6;dx<=6;dx++)
            {
                visits++;
                if(!cells.Contains(Key(x+dx,z+dz)) && Allowed(bounded,x+dx,z+dz)) missing++;
            }
            return missing;
        }
        public static string Run()
        {
            var rng=new System.Random(731923);long baseline=0,candidate=0;int skipped=0,checks=0;
            foreach(bool bounded in new[]{false,true})
            {
                var cache=new SectorRingCompletion();var resident=new System.Collections.Generic.HashSet<long>();
                int x=-133,z=-55;
                for(int n=0;n<30000;n++)
                {
                    bool stationary=n%400<100;
                    if(!stationary && n%317==0){resident.Clear();cache.Invalidate();}
                    if(!stationary && n%113==0){x=rng.Next(-134,108);z=rng.Next(-56,157);}
                    if(!stationary && n%19==0){x+=rng.Next(-1,2);z+=rng.Next(-1,2);}
                    if(!stationary && n%7==0)
                    {
                        if(resident.Remove(Key(x+rng.Next(-6,7),z+rng.Next(-6,7))))cache.Invalidate();
                    }
                    if(n%400==0 || (!stationary && (n%41==0 || n%113==0)))
                    {
                        for(int dz=-6;dz<=6;dz++) for(int dx=-6;dx<=6;dx++)
                            if(Allowed(bounded,x+dx,z+dz))resident.Add(Key(x+dx,z+dz));
                    }
                    if(!stationary && n%11==0)resident.Add(Key(x+rng.Next(-6,7),z+rng.Next(-6,7)));
                    if(!stationary && n%691==0)cache.Invalidate(); // Show(false) reset even if no cells retired.
                    int old=Scan(resident,bounded,x,z,ref baseline),next;
                    if(cache.IsComplete(x,z)){next=0;skipped++;}
                    else {next=Scan(resident,bounded,x,z,ref candidate);if(next==0)cache.MarkComplete(x,z);}
                    if(old!=next)throw new System.Exception("pending mismatch "+bounded+" "+n+" "+old+" "+next);
                    checks++;
                }
            }
            if(skipped<10000)throw new System.Exception("Insufficient cache hit coverage");
            return "PASS: "+checks+" original/candidate checks; "+skipped+" complete-ring cache hits; "+baseline+" -> "+candidate+" cell probes";
        }
    }
}
"@
Add-Type -TypeDefinition ($helper+"`n"+$oracle)
[Sector17.SectorRingOracle]::Run()
