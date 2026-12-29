using System;
using Sector17;
namespace Sector17
{
    // Tests compile the production WorldDayClock.cs. Only RustMorningLight's compile-time
    // sunrise constant is supplied by the script from its actual source; no Unity needed.
    static class TestWorldDayClock
    {
        static int assertions;
        static void Check(bool yes,string message)
        {
            assertions++; if(!yes)throw new Exception(message);
        }
        static bool Near(float a,float b,float eps=.0002f)
            =>Math.Abs((double)a-b)<=eps;
        static int Minute(float clock)=>Math.Min(1439,(int)Math.Floor(clock/WorldDayClock.LegacyUnits*1440f+.0002f));
        static void Main()
        {
            var c=new WorldDayClock();
            Check(c.LegacyClock==0&&c.IsNight,"default midnight");
            c.Seek(WorldDayClock.Dawn);
            Check(!c.IsNight,"day start");
            Check(c.Advance(1199.999)==0&&!c.IsNight,"no early dusk");
            Check(c.Advance(.001001)==0&&c.IsNight&&Near(c.LegacyClock,WorldDayClock.Dusk),"dusk at 20 minutes");
            Check(c.Advance(1199.998998)==1&&c.IsNight,"just before 40 min");
            Check(c.Advance(.001002)==0&&!c.IsNight&&Near(c.LegacyClock,WorldDayClock.Dawn),"40-minute dawn");
            c.Seek(WorldDayClock.Dusk);
            Check(c.Advance(1200)==1&&!c.IsNight&&c.LegacyClock==WorldDayClock.Dawn,"exact 1200 night");
            c.Seek(WorldDayClock.Dawn);
            Check(c.Advance(1200)==0&&c.IsNight&&c.LegacyClock==WorldDayClock.Dusk,"exact 1200 day");
            foreach(var fps in new[]{10,20,24,30,60,120,240})
            {
                c.Seek(WorldDayClock.Dawn);
                int wraps=0;
                for(int i=1;i<=2400*fps;i++)
                {
                    wraps+=c.Advance(1.0/fps);
                    if(i==1200*fps)Check(Near(c.LegacyClock,WorldDayClock.Dusk),"20 min at FPS "+fps);
                }
                Check(wraps==1&&Near(c.LegacyClock,WorldDayClock.Dawn),"40 minute at FPS "+fps);
            }
            // Irregular frame lengths (including stalls above the old 50ms physics cap).
            var rng=new Random(59317);
            for(int i=0;i<101;i++)
            {
                c.Seek(WorldDayClock.Dawn);
                double remaining=2400;int wraps=0;
                while(remaining>1e-9)
                {
                    double dt=Math.Min(remaining,rng.NextDouble()<.15?1.31:.043*rng.NextDouble()+.012);
                    remaining-=dt;wraps+=c.Advance(dt);
                }
                Check(wraps==1&&Near(c.LegacyClock,WorldDayClock.Dawn),"irregular active-frame clock");
            }
            // All 1440 command minute labels and their old persisted float coordinates.
            for(int i=0;i<1440;i++)
            {
                float v=WorldDayClock.LegacyUnits*(i/1440f);
                c.Seek(v);Check(c.LegacyClock==v&&Minute(c.LegacyClock)==i,"legacy HH:MM round trip "+i);
                Check(c.IsNight==(v<WorldDayClock.Dawn||v>=WorldDayClock.Dusk),"old schedule "+i);
                Check(c.Advance(0)==0&&c.LegacyClock==v,"paused/no elapsed time");
                Check(c.Advance(2400)==1&&Near(c.LegacyClock,v),"cycle from any command time "+i);
                c.Seek(v);
                Check(c.Advance(7200)==3&&Near(c.LegacyClock,v),"three full cycles "+i);
            }
            c.Seek(WorldDayClock.LegacyUnits*(1439f/1440f));
            Check(c.Advance(2.4)==1&&Minute(c.LegacyClock)==0,"midnight after console 23:59");
            float half=WorldDayClock.Dawn-.01f;
            c.Seek(half);Check(c.IsNight&&c.Advance(.12)==0&&!c.IsNight,"real dawn relay");
            foreach(float edge in new[]{WorldDayClock.Dawn,WorldDayClock.Dusk})
            {
                c.Seek(edge);float old=c.LegacyClock;c.Advance(.5);float after=c.LegacyClock;
                c.Seek(edge);c.Advance(2399.5);float before=c.LegacyClock;
                Check(Math.Abs((after-old)-(old-before))<.0002,"rate continuous at phase boundary");
            }
            c.Seek(0);Check(c.Advance(double.NaN)==0&&c.Advance(double.PositiveInfinity)==0&&c.Advance(-1)==0&&c.LegacyClock==0,"invalid time deltas");
            Console.WriteLine("WORLD_DAY_CLOCK_PASS assertions="+assertions+" day_s=1200 night_s=1200 full_s=2400 legacy_units=560");
        }
    }
}