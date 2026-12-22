using System;
using System.Collections;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyDiscordPresence()
        {
            // This fake endpoint has a unique name. No call is made to discord-ipc-* and no activity is published.
            Check(discordPresence==null && !SectorPresence.ValidId("") && !SectorPresence.ValidId("0") &&
                !SectorPresence.ValidId("abcdefghijklmnopqr") && !SectorPresence.ValidId("12345678901234567/"),
                "presence: isolated player never publishes; empty or malformed application IDs are rejected");
            Check(PublicPhase(false,false)==PublicActivity.Menu && PublicPhase(true,false)==PublicActivity.Zone &&
                PublicPhase(true,true)==PublicActivity.Indoors,"presence: menu, expedition and interior map only to broad public states");
            const string fakeId="100000000000000001";
            const long since=1800000000;
            const int pid=17017;
            string prefix="sector17-presence-test-"+Guid.NewGuid().ToString("N")+"-";
            var wire=new SectorPresence(fakeId,pid,since,PublicActivity.Menu,false,prefix,1,100,150);
            bool handshake=false,menu=false,pong=false,zone=false,reconnected=false,inside=false,cleared=false;
            NamedPipeServerStream activePeer=null;
            string failure=null;
            void Write(Stream stream,int op,string s)=>SectorPresence.Send(stream,op,Encoding.UTF8.GetBytes(s));
            string Read(Stream s,out int op){
                var head=new byte[8]; if(!SectorPresence.Whole(s,head))throw new EndOfStreamException();
                op=BitConverter.ToInt32(head,0);int n=BitConverter.ToInt32(head,4);
                if(n<0||n>4096)throw new IOException("frame size");
                var buf=new byte[n];if(!SectorPresence.Whole(s,buf))throw new EndOfStreamException();return Encoding.UTF8.GetString(buf);
            }
            string Activity(Stream s){
                string text=Read(s,out int code);
                while(code==4){pong|=text=="fixture ping";text=Read(s,out code);}
                if(code!=1||!text.Contains("\"cmd\":\"SET_ACTIVITY\""))throw new IOException("expected activity");
                const string key="\"nonce\":\"";int start=text.IndexOf(key,StringComparison.Ordinal)+key.Length;
                string nonce=text.Substring(start,text.IndexOf('"',start)-start);
                Write(s,1,"{\"cmd\":\"SET_ACTIVITY\",\"nonce\":\""+nonce+"\"}");return text;
            }
            bool SafePayload(string s)=>s.Contains("\"pid\":17017") && s.Contains("\"start\":1800000000") &&
                !s.Contains("seed")&&!s.Contains("save")&&!s.Contains("party")&&!s.Contains("secret")&&!s.Contains(":\\") && !s.Contains("username");
            NamedPipeServerStream Make()=>new NamedPipeServerStream(prefix+"0",PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.None,8192,8192);
            void Welcome(Stream s){Write(s,1,"{\"cmd\":\"DISPATCH\",\"evt\":\"READY\",\"data\":{\"v\":1}}");}
            var server=new Thread(()=>{
                try{
                    using(var s=Make()){
                        activePeer=s;s.WaitForConnection();string hello=Read(s,out int op);
                        handshake=op==0&&hello=="{\"v\":1,\"client_id\":\""+fakeId+"\"}";
                        Welcome(s);
                        string a=Activity(s);menu=SafePayload(a)&&a.Contains("Главное меню");
                        Write(s,3,"fixture ping");
                        var echoed=Read(s,out int responseOp);pong=responseOp==4 && echoed=="fixture ping";
                        wire.Update(PublicActivity.Zone,true);
                        a=Activity(s);zone=SafePayload(a)&&a.Contains("Экспедиция")&&a.Contains("В Зоне");
                    }
                    using(var s=Make()){
                        activePeer=s;s.WaitForConnection();Read(s,out int op);Welcome(s);
                        string a=Activity(s);reconnected=op==0&&a.Contains("В Зоне")&&SafePayload(a);
                        wire.Update(PublicActivity.Indoors,true);
                        a=Activity(s);inside=a.Contains("Внутри комплекса")&&SafePayload(a);
                        for(int i=0;i<80&&wire.Acknowledged<3;i++)Thread.Sleep(10);
                        wire.Update(PublicActivity.Indoors,false);
                        // Clearing may close the pipe immediately: no acknowledgement is required.
                        a=Read(s,out op);cleared=op==1&&a.Contains("\"activity\":null");
                    }
                }catch(Exception e){failure=e.GetType().Name;}
            }){IsBackground=true,Name="Sector 17 synthetic presence peer"};
            // First try while no client exists, then create the server and verify reconnect in the same game session.
            try{
                wire.Update(PublicActivity.Menu,true);float until=Time.realtimeSinceStartup+2;
                while(wire.Attempts<1 && Time.realtimeSinceStartup<until)yield return null;
                Check(wire.Attempts>=1 && wire.Acknowledged==0,"presence: missing client does not block the frame loop");
                server.Start();until=Time.realtimeSinceStartup+10;
                while(server.IsAlive && Time.realtimeSinceStartup<until)yield return null;
                if(!server.IsAlive)server.Join();
                Check(handshake&&menu&&pong,"presence: local IPC handshake, two-way ping and minimal menu status");
                Check(zone&&reconnected&&inside&&wire.Acknowledged>=3,"presence: new phase, reconnect, stable clock and acknowledged activity changes");
                Check(cleared&&!server.IsAlive&&failure==null,"presence: opt-out clears the activity without publishing personal data");
                Debug.Log("Presence fixture: "+wire.Diagnostic+" attempts "+wire.Attempts+" acks "+wire.Acknowledged+" peer "+(failure??"none"));
            }finally{wire.Dispose();try{activePeer?.Dispose();}catch(IOException){} }
        }
    }
}
