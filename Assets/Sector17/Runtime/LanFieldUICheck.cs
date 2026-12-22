using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        void VerifyLanFieldUi()
        {
            Check(LanEndpoint(" 192.168.1.25 ","27817",out var ip,out int port)&&ip=="192.168.1.25"&&port==27817 &&
                  LanEndpoint("127.0.0.1","65535",out _,out _),"LAN UI: IPv4 and explicit ports round trip");
            bool rejected=true;
            foreach(string address in new[]{"","localhost","172.16.0","127.00.0.1","256.1.2.3","224.1.1.1","8.8.8.8","0.0.0.0","1.2.3.4:5"})
                rejected&=!LanEndpoint(address,"27817",out _,out _);
            foreach(string p in new[]{"0","1023","65536","-1","12x",""})
                rejected&=!LanEndpoint("10.0.0.1",p,out _,out _);
            Check(rejected,"LAN UI: invalid IPv4 and ports never trigger join");
            Check(LanPlain("  <b>\r\nПривет\tмир\u202e</b> ",80)=="‹b› Привет мир‹/b›" &&
                  LanPlain("A\U0001F331Z",3)=="A\U0001F331" && LanPlain("A\U0001F331Z",2)=="A" &&
                  LanPlain(" \t\r\n ",8)=="","LAN UI: bounded Unicode text, line/control and markup filtering");
            var old=lanLines.ToArray();bool scroll=lanAutoScroll;
            try{
                lanLines.Clear();
                OnLanChat(1,"x","  \t ");Check(lanLines.Count==0,"LAN UI: empty inbound messages are discarded");
                for(int i=0;i<LanChatHistory+3;i++)OnLanChat(i,"<Имя>","Строка "+i+new string('x',LanChatLimit));
                Check(lanLines.Count==LanChatHistory && lanLines[0].Sender==3 &&
                    lanLines[0].Label=="‹Имя›" && lanLines[lanLines.Count-1].Body.Length==LanChatLimit,
                    "LAN UI: bounded FIFO, names sanitized, received text capped");
            }finally{lanLines.Clear();lanLines.AddRange(old);lanAutoScroll=scroll;}
        }
    }
}
