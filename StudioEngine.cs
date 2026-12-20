using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Globalization;
using System.Collections.Generic;

namespace SesStudio {
 public static class Engine {
  public static string Tool(string name){
   var dirs=new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VideoIndirici","tools"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"AppData","Local","VideoIndirici","tools"),AppDomain.CurrentDomain.BaseDirectory}.Concat((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
   foreach(string d in dirs)try{string p=Path.Combine(d.Trim('"'),name);if(File.Exists(p))return p;}catch{}return null;
  }
  public static string Q(string a){return "\""+System.Text.RegularExpressions.Regex.Replace(a,@"(\\*)(""|$)",m=>m.Groups[1].Value+m.Groups[1].Value+(m.Groups[2].Value=="\""? "\\\"":""))+"\"";}
  public static string Join(params string[] a){return String.Join(" ",a.Select(Q));}
  public static string N(double x){return x.ToString("0.000",CultureInfo.InvariantCulture);}
  public static string Decode(string i,string o){return Join("-hide_banner","-loglevel","error","-nostdin","-y","-i",i,"-map","0:a:0","-vn","-ac","2","-ar","48000","-c:a","pcm_s16le",o);}
  public static string Filter(int click,int nr,int floor,int cut,bool hum,bool profile,double start,double sample,bool noiseOnly=false,int rumble=0,bool declip=false,int wavelet=0){
   var pre=new List<string>();if(declip)pre.Add("adeclip=w=55:o=75:a=8:t=10:m=s");if(rumble>0)pre.Add("highpass=f="+rumble+":p=2");if(hum)pre.Add("bandreject=f=50:t=h:w=3,bandreject=f=100:t=h:w=4");
   if(click>0)pre.Add("adeclick=w=35:o=80:a=2:t="+N(6-4.8*click/100.0)+":b="+N(1+3*click/100.0)+":m=s");
   if(wavelet>0)pre.Add("afwtdn=sigma=0.008:levels=5:wavet=sym10:percent="+wavelet+":adaptive=1:softness=2");
   if(noiseOnly&&nr==0)return "[0:a]volume=0[out]";string prefix=pre.Count==0?"anull":String.Join(",",pre), den=nr>0?"afftdn=nr="+nr+":nf="+floor+":nt=white:tn="+(profile?"0":"1")+":gs=12:ad=0.7"+(noiseOnly?":om=noise":""):"anull",post=cut>0&&!noiseOnly?",lowpass=f="+cut+":p=2":"";
   if(profile&&nr>0)return "[0:a]"+prefix+",asplit=2[full][sample];[sample]atrim=start="+N(start)+":duration="+N(sample)+",asetpts=PTS-STARTPTS[n];[full]asetpts=PTS-STARTPTS[m];[n][m]concat=n=2:v=0:a=1,asendcmd=0 afftdn sn start,asendcmd="+N(sample)+" afftdn sn stop,"+den+",atrim=start="+N(sample)+",asetpts=PTS-STARTPTS"+post+"[out]";
   return "[0:a]"+prefix+","+den+post+"[out]";
  }
  public static string Restore(string i,string o,string f){return Join("-hide_banner","-loglevel","warning","-nostdin","-y","-progress","pipe:1","-nostats","-i",i,"-filter_complex",f,"-map","[out]","-c:a","pcm_s16le",o);}
  public static string Residue(string a,string b,string o){return Join("-hide_banner","-loglevel","error","-nostdin","-y","-i",a,"-i",b,"-filter_complex","[0:a][1:a]amix=inputs=2:weights='1 -1':normalize=0:duration=shortest[out]","-map","[out]","-c:a","pcm_s16le",o);}
  static float[] Segment(string p,int start,int count){
   using(var s=File.OpenRead(p))using(var b=new BinaryReader(s)){
    s.Position=12;long data=0,size=0;while(s.Position+8<=s.Length){string tag=new string(b.ReadChars(4));uint n=b.ReadUInt32();long at=s.Position;if(tag=="data"){data=at;size=n;break;}s.Position=at+n+(n%2);}
    if(data==0)throw new IOException("PCM data missing");var a=new float[count];s.Position=data+Math.Min(size,Math.Max(0,start)*4L);byte[] bytes=b.ReadBytes((int)Math.Min(count*4L,Math.Max(0,data+size-s.Position)));for(int i=0;i<bytes.Length/4;i++)a[i]=(BitConverter.ToInt16(bytes,i*4)+BitConverter.ToInt16(bytes,i*4+2))/65536f;return a;
   }
  }
  public static int Lag(string a,string b,double duration){
   int pad=9600,n=(int)Math.Min(96000,Math.Max(0,(duration-.65)*48000)),start=(int)Math.Min(48000*12,Math.Max(pad,(duration*48000-n)/2));
   if(n<12000||duration*48000<start+n+pad)return 0;
   float[] x=Segment(a,start,n),y=Segment(b,start-pad,n+2*pad);int best=0;double score=-1;
   for(int lag=-pad;lag<=pad;lag+=8){double xy=0,xx=0,yy=0;for(int i=0;i<n;i+=12){double u=x[i],v=y[i+pad+lag];xy+=u*v;xx+=u*u;yy+=v*v;}double z=xy/Math.Sqrt(Math.Max(1e-20,xx*yy));if(z>score){score=z;best=lag;}}
   int coarse=best;for(int lag=Math.Max(-pad,coarse-8);lag<=Math.Min(pad,coarse+8);lag++){double xy=0,xx=0,yy=0;for(int i=0;i<n;i+=2){double u=x[i],v=y[i+pad+lag];xy+=u*v;xx+=u*u;yy+=v*v;}double z=xy/Math.Sqrt(Math.Max(1e-20,xx*yy));if(z>score){score=z;best=lag;}}
   return score>.35?best:0;
  }
  public static string Align(string input,string output,int lag,double duration){
   string filter=lag>0?"atrim=start_sample="+lag+",asetpts=PTS-STARTPTS,apad":lag<0?"adelay="+(-lag)+"S:all=1":"anull";
   return Join("-hide_banner","-loglevel","error","-y","-i",input,"-af",filter+",atrim=duration="+N(duration),"-c:a","pcm_s16le",output);
  }
  public static int Run(string file,string args){if(file==null)return 127;using(var p=Process.Start(new ProcessStartInfo{FileName=file,Arguments=args,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})){var o=p.StandardOutput.ReadToEndAsync();var e=p.StandardError.ReadToEndAsync();p.WaitForExit();Task.WaitAll(o,e);if(p.ExitCode!=0)Console.Error.WriteLine(e.Result);return p.ExitCode;}}
  public static int Test(string source,string output){
   string a=Path.Combine(Path.GetTempPath(),"vi_"+Guid.NewGuid().ToString("N")+".wav"),b=Path.Combine(Path.GetTempPath(),"vi_"+Guid.NewGuid().ToString("N")+".wav");
   try{if(Run(Tool("ffmpeg.exe"),Decode(source,a))!=0)return 2;var w=WaveData.Read(a);double st=w.QuietStart;string f=Filter(72,24,-32,7000,false,true,st,Math.Min(.8,w.Seconds-st));if(Run(Tool("ffmpeg.exe"),Restore(a,b,f))!=0)return 4;var z=WaveData.Read(b);if(Math.Abs(w.Seconds-z.Seconds)>.08)return 5;if(Run(Tool("ffmpeg.exe"),Join("-hide_banner","-loglevel","error","-y","-i",b,"-c:a","flac",output))!=0)return 6;File.WriteAllText(output+".test.txt","Duration: "+N(w.Seconds)+" / "+N(z.Seconds)+" s\r\nQuiet interval: "+N(st)+" s\r\nSource RMS: "+N(w.Rms)+" dBFS\r\nClean RMS: "+N(z.Rms)+" dBFS\r\n"+f);return 0;}
   finally{foreach(string p in new[]{a,b})try{if(File.Exists(p))File.Delete(p);}catch{}}
  }
 }
 public sealed class WaveData {
  public float[] Peaks;public double Seconds,QuietStart,Rms;
  public static WaveData Read(string path){
   using(var s=File.OpenRead(path))using(var b=new BinaryReader(s)){
    if(new string(b.ReadChars(4))!="RIFF")throw new IOException("WAV okunamadı");b.ReadUInt32();b.ReadChars(4);int rate=48000,channels=2,bits=16;long data=0,size=0;
    while(s.Position+8<=s.Length){string tag=new string(b.ReadChars(4));uint n=b.ReadUInt32();long p=s.Position;if(tag=="fmt "){b.ReadUInt16();channels=b.ReadUInt16();rate=b.ReadInt32();b.ReadUInt32();b.ReadUInt16();bits=b.ReadUInt16();}if(tag=="data"){data=p;size=Math.Min(n,s.Length-p);break;}s.Position=p+n+(n%2);}
    if(data==0||bits!=16)throw new IOException("PCM WAV bekleniyor.");long frames=size/(channels*2);if(frames<1)throw new IOException("Kayıt boş.");
    float[] peak=new float[1500];int window=Math.Max(1,(int)(rate*.8));double min=Double.MaxValue,quiet=0,sum=0,win=0;long count=0;s.Position=data;int block=16384-(16384%(channels*2));byte[] buf=new byte[block];long f=0;
    while(f<frames){int bytes=s.Read(buf,0,(int)Math.Min(block,(frames-f)*channels*2));if(bytes<=0)break;for(int i=0;i+channels*2<=bytes;i+=channels*2){double e=0;float mx=0;for(int c=0;c<channels;c++){float v=BitConverter.ToInt16(buf,i+c*2)/32768f;mx=Math.Max(mx,Math.Abs(v));e+=v*v/channels;}int k=(int)Math.Min(peak.Length-1,f*peak.Length/frames);peak[k]=Math.Max(peak[k],mx);sum+=e;win+=e;count++;f++;if(count>=window){double rms=win/count,t=(f-count)/(double)rate;if(rms>1e-7&&t>.15&&t+.8<frames/(double)rate-.15&&rms<min){min=rms;quiet=t;}count=0;win=0;}}}
    return new WaveData{Peaks=peak,Seconds=frames/(double)rate,QuietStart=quiet,Rms=10*Math.Log10(Math.Max(1e-12,sum/frames))};
   }
  }
 }
}
