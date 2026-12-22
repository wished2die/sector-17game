using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;

namespace Sector17
{
    // One authenticated, game-only WSS connection; exactly one reader and one writer.
    // No listener or IP is exposed to friends. Unity's game thread only touches bounded queues.
    internal sealed class OnlineTransport:IDisposable
    {
        internal const string Base="https://13.143.162.15/sector17-api/v1";
        static readonly Uri Play=new Uri("wss://13.143.162.15/sector17-api/v1/play");
        const int Max=16391,QueueLimit=384*1024;
        readonly object gate=new object();
        readonly Queue<byte[]> incoming=new Queue<byte[]>(),outgoing=new Queue<byte[]>();
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly SemaphoreSlim signal=new SemaphoreSlim(0);
        readonly ClientWebSocket ws=new ClientWebSocket();
        int inBytes,outBytes;internal volatile bool Open,Closed;internal volatile string Failure="";
        internal OnlineTransport(string ticket){
            ws.Options.SetRequestHeader("Authorization","Bearer "+ticket);ws.Options.KeepAliveInterval=TimeSpan.FromSeconds(10);
            Task.Run((Func<Task>)Run);
        }
        async Task Run(){
            try{
                using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop.Token)){
                    timeout.CancelAfter(12000);await ws.ConnectAsync(Play,timeout.Token).ConfigureAwait(false);
                }
                Open=true;var send=Write();var recv=Read();
                await Task.WhenAny(send,recv).ConfigureAwait(false);stop.Cancel();ws.Abort();
                try{await Task.WhenAll(send,recv).ConfigureAwait(false);}catch(Exception){}
            }catch(Exception e){Failure=e.GetBaseException().GetType().Name;}finally{Open=false;Closed=true;try{ws.Dispose();}catch(Exception){}}
        }
        async Task Read(){
            var buffer=new byte[Max];
            while(!stop.IsCancellationRequested){
                int offset=0;WebSocketReceiveResult result;
                do{if(offset>=buffer.Length)throw new FormatException();result=await ws.ReceiveAsync(new ArraySegment<byte>(buffer,offset,buffer.Length-offset),stop.Token).ConfigureAwait(false);
                    if(result.MessageType!=WebSocketMessageType.Binary)return;offset+=result.Count;}while(!result.EndOfMessage);
                if(offset<5||!Valid(buffer,offset))throw new FormatException();
                var msg=new byte[offset];Buffer.BlockCopy(buffer,0,msg,0,offset);
                lock(gate){if(inBytes+offset>QueueLimit||incoming.Count>=768)throw new InvalidOperationException();incoming.Enqueue(msg);inBytes+=offset;}
            }
        }
        static bool Valid(byte[] m,int len){
            switch(m[0]){case 1:case 2:case 4:return len==5;
                case 3:return len>=8&&len<=Max&&(m[5]|(m[6]<<8))==len-7;
                default:return false;}
        }
        async Task Write(){
            while(!stop.IsCancellationRequested){await signal.WaitAsync(stop.Token).ConfigureAwait(false);byte[] m;
                lock(gate){if(outgoing.Count==0)continue;m=outgoing.Dequeue();outBytes-=m.Length;}
                await ws.SendAsync(new ArraySegment<byte>(m),WebSocketMessageType.Binary,true,stop.Token).ConfigureAwait(false);}
        }
        internal static int Channel(byte[] m)=>m[1]|(m[2]<<8)|(m[3]<<16)|(m[4]<<24);
        internal bool Send(byte kind,int channel,byte[] lan=null){
            if(!Open||Closed||channel<0||kind!=4&&kind!=3)return false;int n=5+(lan?.Length??0);if(n>Max)return false;
            var m=new byte[n];m[0]=kind;m[1]=(byte)channel;m[2]=(byte)(channel>>8);m[3]=(byte)(channel>>16);m[4]=(byte)(channel>>24);
            if(lan!=null)Buffer.BlockCopy(lan,0,m,5,lan.Length);
            if(!Valid(m,n))return false;
            lock(gate){
                if(outBytes+n>QueueLimit||outgoing.Count>=768)return false;
                outgoing.Enqueue(m);outBytes+=n;
            }signal.Release();return true;
        }
        internal bool TryRead(out byte[] m){lock(gate){if(incoming.Count==0){m=null;return false;}m=incoming.Dequeue();inBytes-=m.Length;return true;}}
        public void Dispose(){Closed=true;Open=false;try{stop.Cancel();ws.Abort();}catch(ObjectDisposedException){}}
    }
}
