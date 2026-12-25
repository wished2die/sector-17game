using UnityEngine;

namespace Sector17
{
    // Existing text lure plus optional session-only, consented spatial voice replay.
    internal sealed class Scp939MimicBuffer
    {
        struct Fragment { internal string Text; internal float Until; }
        readonly Fragment[] recent=new Fragment[4];
        int write, clip;
        AudioSource speaker;

        internal void Push(string text)
        {
            if(string.IsNullOrWhiteSpace(text))return;
            int n=Mathf.Min(text.Length,52);
            if(char.IsHighSurrogate(text[n-1]))n--;
            recent[write]=new Fragment{Text=text.Substring(0,n).Replace('<','‹').Replace('>','›'),Until=Time.time+32};
            write=(write+1)%recent.Length;
        }

        string Take()
        {
            for(int i=1;i<=recent.Length;i++)
            {
                int index=(write+recent.Length-i)%recent.Length;
                var fragment=recent[index];
                recent[index]=default;
                if(fragment.Until>Time.time)return fragment.Text;
            }
            return null;
        }

        SectorGame voiceGame;
        internal void Stop(){if(voiceGame&&speaker)voiceGame.Stop939Voice(speaker);if(speaker)speaker.Stop();}
        internal void Clear(){Stop();System.Array.Clear(recent,0,recent.Length);write=0;}

        internal void Play(SectorGame game,Creature actor,int seed)
        {
            if((actor.Position-game.PlayerPosition).sqrMagnitude>=45*45)return;
            if(!speaker)
            {
                clip=seed%3;
                speaker=actor.gameObject.AddComponent<AudioSource>();
                speaker.playOnAwake=false;
                speaker.spatialBlend=1;
                speaker.rolloffMode=AudioRolloffMode.Linear;
                speaker.minDistance=4;
                speaker.maxDistance=45;
                speaker.dopplerLevel=0;
            }
            voiceGame=game;game.Stop939Voice(speaker);
            speaker.pitch=1; speaker.volume=Interior.Clear(actor.Position,game.PlayerPosition)?.84f:.36f;
            if(game.Play939Voice(actor,speaker))return;
            string signal=game.LanActive?Take():null;
            int index=clip++%3;
            speaker.pitch=.92f+index*.046f;
            speaker.volume=(Interior.Clear(actor.Position,game.PlayerPosition)?.84f:.36f)*RustCategoryVolume.Anomaly;
            speaker.clip=game.LureClip(signal==null?index:-1);
            if(speaker.clip)speaker.Play();
            if(signal!=null)game.Notice("Слабый сигнал  ·  «"+signal+"…»");
        }
    }

    internal sealed partial class SectorGame
    {
        internal AudioClip LureClip(int id)
        {
            clips.TryGetValue(id<0?"D939_Radio":"D939_"+id,out var clip);
            return clip;
        }

        void Remember939Signal(int id,string text)
        {
            if(!started || !LanActive || Encounter==null || metroRiding || panel==Panel.Lost)return;
            BindAcoustics();
            foreach(var peer in LanRoster)
            {
                if(peer==null || peer.Id!=id ||
                    !NoiseAcoustics.SameSpace(LanLocalArea,LanLocalSpace,peer.Area,peer.Space))continue;
                var position=id==LanSelfId?PlayerPosition:peer.Position;
                foreach(var c in Encounter.Creatures)
                {
                    if(!c || c.Code!="939" || c.HitPoints<=0 || c.Minion || !c.gameObject.activeInHierarchy)continue;
                    if(Mathf.Abs(c.Position.y-position.y)>10)continue;
                    float range=Interior.Clear(c.Position,position)?45:10;
                    if((c.Position-position).sqrMagnitude<range*range)c.Signal939(text);
                }
                return;
            }
        }
    }
}
