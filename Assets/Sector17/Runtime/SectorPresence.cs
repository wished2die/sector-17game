using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using UnityEngine;

namespace Sector17
{
    // Native desktop RPC, documented at https://docs.discord.com/developers/topics/rpc .
    // No HTTP, OAuth, user lookup, tokens, third-party SDK or game-save data.
    internal enum PublicActivity { Menu, Zone, Indoors }

    internal sealed class SectorPresence : IDisposable
    {
        readonly string app,pipePrefix;
        readonly int pid,slots,interval,firstRetry;
        readonly long start;
        readonly Thread worker;
        volatile bool enabled,stopping;
        volatile int wanted;
        int ack,attempts;
        internal int Acknowledged=>Volatile.Read(ref ack);
        internal int Attempts=>Volatile.Read(ref attempts);
        internal volatile string Diagnostic="idle";

        internal static bool ValidId(string s){
            if(s==null || s.Length<17 || s.Length>20 || s[0]=='0')return false;
            foreach(char c in s)if(c<'0'||c>'9')return false;
            return ulong.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out _);
        }
        internal SectorPresence(string id,int process,long since,PublicActivity initial,bool initialEnabled,
            string prefix="discord-ipc-",int endpoints=10,int intervalMs=15000,int retryMs=2000){
            if(!ValidId(id))throw new ArgumentException("Expected a public Discord application ID.");
            app=id;pid=process;start=since;pipePrefix=prefix;slots=endpoints;interval=intervalMs;firstRetry=retryMs;
            wanted=(int)initial;enabled=initialEnabled;
            worker=new Thread(Run){IsBackground=true,Name="Sector 17 Discord presence"};worker.Start();
        }
        internal void Update(PublicActivity next,bool on){wanted=(int)next;enabled=on;}
        public void Dispose(){stopping=true;worker.Join(180);} // Bounded only on shutdown, never on a frame update.
        internal static string PresenceJson(int process,long since,PublicActivity activity,string nonce,bool clear=false){
            string value="null";
            if(!clear){
                string details=activity==PublicActivity.Menu?"Главное меню":"Экспедиция";
                string state=activity==PublicActivity.Menu?"Подготовка к выходу":activity==PublicActivity.Zone?"В Зоне":"Внутри комплекса";
                value="{\"type\":0,\"details\":\""+details+"\",\"state\":\""+state+"\",\"timestamps\":{\"start\":"+since.ToString(CultureInfo.InvariantCulture)+"}}";
            }
            return "{\"cmd\":\"SET_ACTIVITY\",\"args\":{\"pid\":"+process.ToString(CultureInfo.InvariantCulture)+",\"activity\":"+value+"},\"nonce\":\""+nonce+"\"}";
        }
        internal static void Send(Stream pipe,int opcode,byte[] body){
            var frame=new byte[8+body.Length];
            for(int i=0;i<4;i++){frame[i]=(byte)(opcode>>(8*i));frame[i+4]=(byte)(body.Length>>(8*i));}
            Buffer.BlockCopy(body,0,frame,8,body.Length);pipe.Write(frame,0,frame.Length);pipe.Flush();
        }
        static void SendText(Stream pipe,int op,string data)=>Send(pipe,op,Encoding.UTF8.GetBytes(data));
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool PeekNamedPipe(SafeFileHandle handle,IntPtr buffer,uint n,IntPtr read,out uint available,IntPtr remaining);
        internal static bool Whole(Stream s,byte[] buffer){
            for(int at=0;at<buffer.Length;){int got=s.Read(buffer,at,buffer.Length-at);if(got==0)return false;at+=got;}return true;
        }
        [Serializable] sealed class Reply { public string cmd=null,evt=null,nonce=null; }
        void Run(){
            int wait=firstRetry;
            while(!stopping){
                if(!enabled){wait=firstRetry;Thread.Sleep(60);continue;}
                bool ready=false;
                for(int i=0;i<slots && !stopping && enabled;i++){
                    try{
                        Interlocked.Increment(ref attempts);
                        using(var pipe=DesktopPipe.Open(pipePrefix+i)){
                            if(pipe==null)continue;Diagnostic="connected";Session(pipe,ref ready);
                        }
                    }catch(Exception e){Diagnostic=e.GetType().Name;/* Discord absent, closed, disabled, or unsupported. Never log client data. */}
                    if(ready)break;
                }
                if(ready)wait=firstRetry;
                for(int slept=0;slept<wait && !stopping && enabled;slept+=60)Thread.Sleep(60);
                wait=Math.Min(wait*2,60000);
            }
        }
        // Mono's NamedPipeClientStream differs from the Windows desktop pipe implementation.
        // Open only the documented local endpoints. No enumerating pipes or network connections.
        sealed class DesktopPipe:Stream
        {
            readonly SafeFileHandle handle;
            internal SafeFileHandle Handle=>handle;
            DesktopPipe(SafeFileHandle h){handle=h;}
            [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
            static extern SafeFileHandle CreateFileW(string path,uint access,uint sharing,IntPtr security,uint disposition,uint flags,IntPtr template);
            [DllImport("kernel32.dll",SetLastError=true)]static extern bool ReadFile(SafeFileHandle h,[Out] byte[] bytes,int count,out int actual,IntPtr ov);
            [DllImport("kernel32.dll",SetLastError=true)]static extern bool WriteFile(SafeFileHandle h,byte[] bytes,int count,out int actual,IntPtr ov);
            internal static DesktopPipe Open(string name){
                var h=CreateFileW(@"\\.\pipe\"+name,0xc0000000,0,IntPtr.Zero,3,0,IntPtr.Zero);
                if(!h.IsInvalid)return new DesktopPipe(h);h.Dispose();return null;
            }
            public override int Read(byte[] b,int at,int n){
                byte[] tmp=at==0?b:new byte[n];
                if(!ReadFile(handle,tmp,n,out int got,IntPtr.Zero))throw new IOException("Discord IPC read");
                if(at!=0)Buffer.BlockCopy(tmp,0,b,at,got);return got;
            }
            public override void Write(byte[] b,int at,int n){
                byte[] tmp=b;if(at!=0){tmp=new byte[n];Buffer.BlockCopy(b,at,tmp,0,n);}
                if(!WriteFile(handle,tmp,n,out int sent,IntPtr.Zero)||sent!=n)throw new IOException("Discord IPC write");
            }
            protected override void Dispose(bool disposing){if(disposing)handle.Dispose();base.Dispose(disposing);}
            public override bool CanRead=>true;public override bool CanWrite=>true;public override bool CanSeek=>false;
            public override long Length=>throw new NotSupportedException();
            public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
            public override void Flush(){}public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
            public override void SetLength(long value)=>throw new NotSupportedException();
        }
        void Session(DesktopPipe pipe,ref bool ready){
            var clock=Stopwatch.StartNew();var header=new byte[8];byte[] payload=null;
            int op=0,lastSent=-1;long nextSend=0,deadline=6000;string awaiting=null;
            SendText(pipe,0,"{\"v\":1,\"client_id\":\""+app+"\"}");
            try{
                while(enabled && !stopping){
                    long now=clock.ElapsedMilliseconds;
                    if((!ready||awaiting!=null) && now>deadline)break;
                    if(!PeekNamedPipe(pipe.Handle,IntPtr.Zero,0,IntPtr.Zero,out uint available,IntPtr.Zero))break;
                    if(payload==null && available>=8){
                        if(!Whole(pipe,header))break;
                        op=BitConverter.ToInt32(header,0);int n=BitConverter.ToInt32(header,4);
                        if(n<0||n>65536)break;
                        payload=new byte[n];available-=8;
                    }
                    if(payload!=null && available>=payload.Length){
                        if(!Whole(pipe,payload))break;
                        if(op==2)break;
                        if(op==3)Send(pipe,4,payload);
                        if(op==1){
                            var reply=JsonUtility.FromJson<Reply>(Encoding.UTF8.GetString(payload));
                            if(reply==null || reply.evt=="ERROR")break;
                            if(reply.cmd=="DISPATCH" && reply.evt=="READY"){ready=true;Diagnostic="ready";}
                            if(awaiting!=null && reply.cmd=="SET_ACTIVITY" && reply.nonce==awaiting){
                                Interlocked.Increment(ref ack);awaiting=null;Diagnostic="acknowledged";
                            }
                        }
                        payload=null;
                    }
                    int state=wanted;
                    if(ready && awaiting==null && state!=lastSent && now>=nextSend){
                        awaiting=Guid.NewGuid().ToString("N");deadline=now+6000;
                        SendText(pipe,1,PresenceJson(pid,start,(PublicActivity)state,awaiting));
                        lastSent=state;nextSend=now+interval;
                    }
                    Thread.Sleep(45);
                }
            }finally{
                if(ready && (stopping||!enabled))
                    SendText(pipe,1,PresenceJson(pid,start,PublicActivity.Menu,Guid.NewGuid().ToString("N"),true));
            }
        }
    }

    internal sealed partial class SectorGame
    {
        SectorPresence discordPresence;
        bool discordShare;string discordAppId;
        static PublicActivity PublicPhase(bool running,bool interior)=>!running?PublicActivity.Menu:interior?PublicActivity.Indoors:PublicActivity.Zone;
        void InitDiscordPresence(){
            if(Application.platform!=RuntimePlatform.WindowsPlayer)return;
            // Portable public deployment setting beside the executable, independent of saves and credentials.
            var path=Path.Combine(Path.GetDirectoryName(Application.dataPath),"DiscordApplicationId.txt");
            try{
                var file=new FileInfo(path);
                if(file.Exists && file.Length<=80)discordAppId=File.ReadAllText(path).Trim();
            }catch(IOException){}catch(UnauthorizedAccessException){}
            discordShare=PlayerPrefs.GetInt("s17.discordPresence",1)!=0;
            // Smoke fixtures and non-interactive launches must not publish a real person's activity.
            var args=Environment.GetCommandLineArgs();
            bool explicitLive=Array.IndexOf(args,"-sector17-presence-live-only")>=0 && Array.IndexOf(args,"-sector17-check")>=0;
            if(!SectorPresence.ValidId(discordAppId) || (!explicitLive && (Application.isBatchMode || Array.IndexOf(args,"-sector17-check")>=0)))return;
            using(var p=Process.GetCurrentProcess()){
                discordPresence=new SectorPresence(discordAppId,p.Id,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),PublicActivity.Menu,discordShare);
            }
        }
        void UpdateDiscordPresence()=>discordPresence?.Update(PublicPhase(started,Indoor),discordShare);
        void DrawDiscordPresence(){
            if(!SectorPresence.ValidId(discordAppId)){Label(361,576,446,31,"Статус Discord: не настроен",small);return;}
            if(Button(351,567,443,48,discordShare?"Статус в Discord: включён":"Статус в Discord: выключен",discordShare)){
                discordShare=!discordShare;UpdateDiscordPresence();PlayerPrefs.SetInt("s17.discordPresence",discordShare?1:0);PlayerPrefs.Save();
            }
        }
    }
}
