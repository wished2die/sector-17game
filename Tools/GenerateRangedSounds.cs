// Deterministic game SFX for Sector 17; uses oscillators and shaped noise, no recordings.
using System;
using System.IO;
using System.Text;
public static class SectorRangedSfx {
  const int Rate=44100;
  static double Env(double t,double d) { return Math.Exp(-t/d); }
  static double Tone(double f,double t) { return Math.Sin(2*Math.PI*f*t); }
  static double Rand(Random r) { return 2*r.NextDouble()-1; }
  static void Four(BinaryWriter w,string s) { w.Write(Encoding.ASCII.GetBytes(s)); }
  public static void Generate(string folder) {
    string[] names={"pistol","smg","shotgun","rifle","sniper","machine","bow","crossbow","tool","heavy","dry","reload"};
    for (int id=0;id<names.Length;id++) {
      var r=new Random(129401+619*id);
      bool report=id<=5||id==9, bow=id==6||id==7, reload=id==11, dry=id==10;
      double[] dur={.45,.32,.71,.56,.82,.39,.39,.30,.24,.89,.12,.58};
      double[] bass={117,152,74,108,66,95,170,214,220,53,520,380};
      double[] boomDur={.047,.031,.072,.054,.092,.047,.07,.045,.036,.13,.024,.024};
      double[] edge={.57,.70,.41,.62,.48,.56,.29,.48,.58,.34,.50,.35};
      double[] ground={.13,.09,.19,.15,.23,.13,.03,.025,.02,.25,.0,.0};
      double[] target={.76,.66,.82,.78,.87,.71,.48,.54,.56,.83,.31,.54};
      int n=(int)(Rate*dur[id]);
      double[] wave=new double[n];
      double slow=0, fast=0, peak=0;
      for(int i=0;i<n;i++) {
        double t=(double)i/Rate;
        double w=Rand(r);
        slow+=(w-slow)*.022;fast+=(w-fast)*.32;
        double air=fast-slow, crack=w-fast;
        double val;
        if(report) {
          double early=.011+(id==2||id==9?.006:0);
          double hit=.42*crack*Env(t,early)+.74*air*Env(t,.033)+edge[id]*.35*Tone(410+17*id,t)*Env(t,.007);
          double curve=t*(bass[id]+28*Env(t,.048));
          double lower=.57*Math.Sin(2*Math.PI*curve)*Env(t,boomDur[id])+
            .12*Tone(bass[id]*1.63,t)*Env(t,boomDur[id]*.63);
          double tail=0;
          for(int k=0;k<3;k++){
            double late=t-(.061+.047*k+.003*id);
            if(late>0)tail+=ground[id]*(1-.23*k)*(air*.72+.49*Tone(90-11*k,late))*Env(late,.09+.025*k);
          }
          val=hit+lower+tail;
        } else if(bow) {
          double f=bass[id];
          val=(.34*Tone(f,t)+.16*Tone(f*1.98,t)+.10*Tone(f*3.06,t))*Env(t,boomDur[id])+
            edge[id]*air*Env(t,.026) + .11*Tone(f*4.05,t)*Env(t,.026);
          double ts=t-.044; if(ts>0)val+=.15*air*Env(ts,.079);
        } else if(reload) {
          val=0;
          for(int k=0;k<4;k++){
            double ts=t-(k==0?.006:k==1?.135:k==2?.253:.389);
            if(ts>=0)val+=(.65+.08*k)*(.60*air+.23*crack+.32*Tone(bass[id]+105*k,ts)*Env(ts,.017))*Env(ts,.022+.004*k);
          }
        } else {
          val=(.46*crack + .24*Tone(bass[id],t) + .17*Tone(bass[id]*2.31,t))*Env(t,boomDur[id]);
          double ts=t-(dry?.038:.026);
          if(ts>0)val+=.29*air*Env(ts,.018);
        }
        val=Math.Tanh(val*1.21) * Math.Min(1,t/.0007) * Math.Min(1,(dur[id]-t)/.036);
        wave[i]=val; peak=Math.Max(peak,Math.Abs(val));
      }
      string fpath=Path.Combine(folder,"range-"+names[id]+".wav");
      using(var stream=File.Create(fpath))using(var outp=new BinaryWriter(stream)) {
        Four(outp,"RIFF");outp.Write(36+2*n);Four(outp,"WAVE");Four(outp,"fmt ");outp.Write(16);
        outp.Write((short)1);outp.Write((short)1);outp.Write(Rate);outp.Write(2*Rate);
        outp.Write((short)2);outp.Write((short)16);Four(outp,"data");outp.Write(n*2);
        foreach(var value in wave)outp.Write((short)Math.Round(value*target[id]/peak*32767));
      }
    }
  }
}