using System;
using System.IO;
using System.Linq;
using System.Globalization;

namespace SesStudio {
 // PCM16 working format; seekable and block-based (no whole-file arrays).
 public sealed class Pcm16 : IDisposable {
  readonly FileStream stream; readonly long offset; public readonly int Rate, Channels; public readonly long Frames;
  public Pcm16(string path){
   stream=File.OpenRead(path);try{using(var b=new BinaryReader(stream,System.Text.Encoding.ASCII,true)){
    if(new string(b.ReadChars(4))!="RIFF")throw new IOException("RIFF WAV gerekli");b.ReadUInt32();if(new string(b.ReadChars(4))!="WAVE")throw new IOException("WAV gerekli");int rate=0,ch=0,bits=0,format=0;long pos=0,bytes=0;
    while(stream.Position+8<=stream.Length){string tag=new string(b.ReadChars(4));uint len=b.ReadUInt32();long p=stream.Position;if(tag=="fmt "){format=b.ReadUInt16();ch=b.ReadUInt16();rate=b.ReadInt32();b.ReadUInt32();b.ReadUInt16();bits=b.ReadUInt16();}if(tag=="data"){pos=p;bytes=Math.Min(len,stream.Length-p);break;}stream.Position=p+len+(len&1);}
    if(pos==0||format!=1||bits!=16||rate<=0||ch!=2)throw new IOException("16-bit stereo PCM gerekli");Rate=rate;Channels=ch;offset=pos;Frames=bytes/4;if(Frames==0)throw new IOException("Ses boş");
   }}catch{stream.Dispose();throw;}
  }
  public float[] Read(long start,int frames){var result=new float[frames*2];long at=Math.Max(0,start),end=Math.Min(Frames,start+frames);if(end<=at)return result;int count=(int)(end-at)*4;var data=new byte[count];stream.Position=offset+at*4;int got=0;while(got<count){int n=stream.Read(data,got,count-got);if(n==0)break;got+=n;}int dst=(int)(at-start)*2;for(int i=0;i<got/2;i++)result[dst+i]=BitConverter.ToInt16(data,i*2)/32768f;return result;}
  public void Dispose(){stream.Dispose();}
  public static BinaryWriter Writer(string path,int rate,long frames){if(frames<1||frames*4>UInt32.MaxValue-36)throw new IOException("WAV çalışma dosyası boyutu sınırı");var w=new BinaryWriter(File.Create(path));w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write((uint)(36+frames*4));w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)2);w.Write(rate);w.Write(rate*4);w.Write((short)4);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write((uint)(frames*4));return w;}
  public static int Sample(float x){return (int)Math.Max(-32768,Math.Min(32767,Math.Round(x*32768.0)));}
  public static void Write(BinaryWriter w,float[] data,int frame,int count){byte[] buf=new byte[count*4];for(int i=0;i<count*2;i++){int v=Sample(data[frame*2+i]);buf[2*i]=(byte)(v&255);buf[2*i+1]=(byte)((v>>8)&255);}w.Write(buf);}
  public static void Slice(string input,string output,long start,long count){using(var a=new Pcm16(input))using(var w=Writer(output,a.Rate,count)){for(long i=0;i<count;i+=65536){int n=(int)Math.Min(65536,count-i);Write(w,a.Read(start+i,n),0,n);}}}
  public static void GainCopy(string input,string output,double db){double g=Math.Pow(10,db/20);using(var a=new Pcm16(input))using(var w=Writer(output,a.Rate,a.Frames)){for(long i=0;i<a.Frames;i+=65536){int n=(int)Math.Min(65536,a.Frames-i);var x=a.Read(i,n);for(int j=0;j<x.Length;j++)x[j]=(float)(x[j]*g);Write(w,x,0,n);}}}
 }
 sealed class FastFft {
  public readonly int N;readonly int[] rev;readonly double[] c,p;
  public FastFft(int n){N=n;rev=new int[n];c=new double[n/2];p=new double[n/2];for(int i=1,j=0;i<n;i++){int bit=n>>1;for(;(j&bit)!=0;bit>>=1)j^=bit;j^=bit;rev[i]=j;}for(int k=0;k<n/2;k++){double a=2*Math.PI*k/n;c[k]=Math.Cos(a);p[k]=-Math.Sin(a);}}
  public void Run(double[] re,double[] im,bool inverse=false){for(int i=0;i<N;i++){int j=rev[i];if(j>i){double a=re[i];re[i]=re[j];re[j]=a;a=im[i];im[i]=im[j];im[j]=a;}}for(int l=2;l<=N;l*=2){int step=N/l,h=l/2;for(int a=0;a<N;a+=l)for(int j=0;j<h;j++){int u=a+j,v=u+h,k=j*step;double wr=c[k],wi=inverse?-p[k]:p[k],r=re[v]*wr-im[v]*wi,s=re[v]*wi+im[v]*wr;re[v]=re[u]-r;im[v]=im[u]-s;re[u]+=r;im[u]+=s;}}if(inverse)for(int i=0;i<N;i++){re[i]/=N;im[i]/=N;}}
 }
 public sealed class DspOptions {
  public int Click=40,Crackle=15,Reduction=12,Floor=-45,BandStart=0;public bool Protect=true,Adaptive=false;public double ProfileStart;
 }
 public sealed class DspResult {public long Clicks,Crackles; public double Seconds;public double MedianNoiseDb;}
 public sealed class NoiseDiagnosis {
  public double QuietRms,HighRatio; public bool Adaptive;public int Reduction,Band;
  public static NoiseDiagnosis Inspect(string file,double quiet,double wholeRms){using(var src=new Pcm16(file)){var n=new NoiseDiagnosis();int frames=(int)Math.Min(src.Frames,src.Rate*.8);long start=Math.Max(0,Math.Min(src.Frames-frames,(long)(quiet*src.Rate)));float[] x=src.Read(start,frames);double power=0;foreach(float v in x)power+=v*v;n.QuietRms=10*Math.Log10(Math.Max(1e-14,power/x.Length));var fft=new FastFft(2048);double[] re=new double[2048],im=new double[2048];double hi=0,total=0;for(int pos=0;pos+2048<=frames;pos+=1024){for(int j=0;j<2048;j++){double w=.5-.5*Math.Cos(2*Math.PI*j/2048);re[j]=x[(pos+j)*2]*w;im[j]=x[(pos+j)*2+1]*w;}fft.Run(re,im);for(int k=1;k<1024;k++){double e=re[k]*re[k]+im[k]*im[k]+re[2048-k]*re[2048-k]+im[2048-k]*im[2048-k];total+=e;if(k*src.Rate/2048.0>=3000)hi+=e;}}n.HighRatio=hi/Math.Max(1e-20,total);n.Adaptive=n.QuietRms<-72||wholeRms-n.QuietRms<10;n.Reduction=n.Adaptive?8:12;n.Band=n.HighRatio>.55?2000:0;return n;}}
 }
 public static class MusicDsp {
  const int N=2048,Hop=1024,Pad=Hop*16,Chunk=Hop*640;static readonly double[] Win=Window(); static double[] Window(){var x=new double[N];for(int i=0;i<N;i++)x[i]=.5-.5*Math.Cos(2*Math.PI*i/N);return x;}
  static double Db(double e){return 10*Math.Log10(Math.Max(1e-14,e));}
  static void Check(Func<bool> cancel){if(cancel!=null&&cancel())throw new OperationCanceledException();}
  // Stereo packed FFT: a single complex FFT, one common real symmetric gain preserves stereo balance.
  static void Spectrum(float[] samples,int pos,FastFft fft,double[] re,double[] im,double[] power){for(int i=0;i<N;i++){int f=pos+i;if(f>=0&&f<samples.Length/2){re[i]=samples[2*f]*Win[i];im[i]=samples[2*f+1]*Win[i];}else re[i]=im[i]=0;}fft.Run(re,im);for(int k=0;k<=N/2;k++){int j=(N-k)%N;double lr=(re[k]+re[j])*.5,li=(im[k]-im[j])*.5,rr=(im[k]+im[j])*.5,ri=(re[j]-re[k])*.5;power[k]=.5*(lr*lr+li*li+rr*rr+ri*ri);}}
  static double[] NoiseProfile(Pcm16 src,DspOptions opts,FastFft fft,Func<bool> cancel){int count=opts.Adaptive?120:36;var bins=new double[N/2+1][];for(int k=0;k<bins.Length;k++)bins[k]=new double[count];var re=new double[N];var im=new double[N];var p=new double[N/2+1];double start=Math.Max(0,Math.Min(src.Frames/(double)src.Rate-.8,opts.ProfileStart));
   for(int f=0;f<count;f++){Check(cancel);long center=opts.Adaptive?(long)((f+.5)*src.Frames/count):(long)((start+.8*(f+.5)/count)*src.Rate);Spectrum(src.Read(center-N/2,N),0,fft,re,im,p);for(int k=0;k<p.Length;k++)bins[k][f]=p[k];}
   var result=new double[p.Length];double cap=Math.Pow(10,opts.Floor/10.0)*N*N/16.0;for(int k=0;k<result.Length;k++){Array.Sort(bins[k]);result[k]=Math.Min(cap,bins[k][(int)((count-1)*(opts.Adaptive?.18:.5))]*(opts.Adaptive?1.8:1.35));}
   // Avoid treating narrow tonal peaks in an imperfect profile as removable noise.
   if(opts.Protect){var safe=(double[])result.Clone();var nearby=new double[13];for(int k=6;k<result.Length-6;k++){for(int j=-6;j<=6;j++)nearby[j+6]=result[k+j];Array.Sort(nearby);safe[k]=Math.Min(result[k],Math.Max(1e-10,nearby[6]*3));}result=safe;}return result;
  }
  // Regularized local AR(4) estimated by autocorrelation / Levinson-Durbin.
  static void Ar(float[] x,int ch,int lo,int hi,double[] a){var r=new double[5];Array.Clear(a,0,a.Length);for(int i=lo+4;i<hi;i++){double y=x[i*2+ch];for(int j=0;j<=4;j++)r[j]+=y*x[(i-j)*2+ch];}double e=r[0]*1.005+1e-9;var next=new double[4];for(int order=1;order<=4;order++){double z=r[order];for(int j=1;j<order;j++)z-=a[j-1]*r[order-j];double k=Math.Max(-.94,Math.Min(.94,z/e));for(int j=1;j<order;j++)next[j-1]=a[j-1]-k*a[order-j-1];next[order-1]=k;Array.Copy(next,a,order);e=Math.Max(1e-10,e*(1-k*k));}}
  static long Repair(float[] x,int strength,bool fine,Func<bool> cancel,int first,int count){if(strength<=0)return 0;int frames=x.Length/2;long total=0;int stride=1024;var err=new double[stride];var sorted=new double[stride];var coeff=new double[4];var marks=new bool[frames];
   for(int ch=0;ch<2;ch++){Array.Clear(marks,0,marks.Length);for(int lo=4;lo<frames-4;lo+=stride){Check(cancel);int hi=Math.Min(frames-4,lo+stride),n=hi-lo;Ar(x,ch,Math.Max(0,lo-128),Math.Min(frames,hi+128),coeff);for(int i=lo;i<hi;i++){double f=0,b=0;for(int j=1;j<=4;j++){f+=coeff[j-1]*x[(i-j)*2+ch];b+=coeff[j-1]*x[(i+j)*2+ch];}double v=x[i*2+ch];err[i-lo]=sorted[i-lo]=Math.Min(Math.Abs(v-f),Math.Abs(v-b));}Array.Sort(sorted,0,n);double mad=sorted[n/2],threshold=Math.Max(fine?.00085:.002,Math.Max(1e-6,mad)*(fine?8.5-4.0*strength/100.0:14-8.0*strength/100.0));for(int i=lo;i<hi;i++)if(err[i-lo]>threshold)marks[i]=true;}
    // Reject wide attacks; repair only compact outlier groups, bounded cubic interpolation.
    for(int i=4;i<frames-4;){if(!marks[i]){i++;continue;}int a=i,b=i;while(b+1<frames-4&&(marks[b+1]||(b+2<frames-4&&marks[b+2])))b++;i=b+1;int width=b-a+1;if(width>(fine?5:16))continue;if(fine&&width>3&&!(marks[a]&&marks[b]))continue;int l=a-1,r=b+1;double y0=x[l*2+ch],y1=x[r*2+ch],span=r-l,m0=y0-x[(l-1)*2+ch],m1=x[(r+1)*2+ch]-y1,peak=Math.Max(Math.Abs(y0),Math.Abs(y1));for(int k=1;k<=3;k++)peak=Math.Max(peak,Math.Max(Math.Abs(x[(l-k)*2+ch]),Math.Abs(x[(r+k)*2+ch])));double bound=peak*1.2+.0001;
     // Avoid treating the natural edge of a sustained steep attack as a click.
     if(Math.Abs(y1-y0)>Math.Max(.025,peak*.85)&&width>2)continue;for(int k=a;k<=b;k++){double t=(k-l)/span,t2=t*t,t3=t2*t;double v=(2*t3-3*t2+1)*y0+(t3-2*t2+t)*span*m0+(-2*t3+3*t2)*y1+(t3-t2)*span*m1;float repaired=(float)Math.Max(-bound,Math.Min(bound,v));x[k*2+ch]=repaired;}if(a>=first&&a<first+count)total++;
    }
   }return total;
  }
  static float[] Reduce(float[] x,FastFft fft,double[] noise,DspOptions opts,int rate,Func<bool> cancel){if(opts.Reduction<=0)return x;int len=x.Length/2;var output=new float[x.Length];var norm=new float[len];var re=new double[N];var im=new double[N];var p=new double[N/2+1];var prev=new double[p.Length];var target=new double[p.Length];var gains=new double[p.Length];for(int k=0;k<prev.Length;k++)prev[k]=1;double gmin=Math.Pow(10,-opts.Reduction/20.0),prevEnergy=0;
   for(int at=-N+Hop;at<len;at+=Hop){Check(cancel);Spectrum(x,at,fft,re,im,p);double energy=0;for(int k=1;k<p.Length;k++)energy+=p[k];bool attack=opts.Protect&&prevEnergy>1e-10&&energy>2.3*prevEnergy;prevEnergy=energy;
    for(int k=0;k<p.Length;k++){double q=p[k],f=k*rate/(double)N,g=Math.Sqrt(Math.Max(gmin*gmin,1-1.25*noise[k]/Math.Max(1e-18,q)));if(opts.BandStart>0){double mix=Math.Max(0,Math.Min(1,(f-opts.BandStart+250)/500));g=1-(1-g)*mix;}
     if(opts.Protect){int l=Math.Max(0,k-3),r=Math.Min(p.Length-1,k+3);double side=(p[l]+p[r])*.5;if(q>side*5&&q>noise[k]*2)g=Math.Max(g,.92);if(attack&&q>noise[k]*2)g=Math.Max(g,.78);}target[k]=g;}
    for(int k=0;k<p.Length;k++){double g=target[k];if(k>0&&k<p.Length-1)g=Math.Max(g*.92,(target[k-1]+2*g+target[k+1])*.25);g=prev[k]+(g-prev[k])*(g>prev[k]?.85:.38);prev[k]=g;gains[k]=g;}
    for(int k=0;k<N;k++){double g=gains[Math.Min(k,N-k)];re[k]*=g;im[k]*=g;}fft.Run(re,im,true);for(int i=0;i<N;i++){int z=at+i;if(z<0||z>=len)continue;double w=Win[i];output[z*2]+=(float)(re[i]*w);output[z*2+1]+=(float)(im[i]*w);norm[z]+=(float)(w*w);}
   }for(int i=0;i<len;i++){float w=norm[i];if(w>1e-8){output[2*i]/=w;output[2*i+1]/=w;}}return output;
  }
  public static DspResult Process(string input,string output,DspOptions opts,Func<bool> cancel=null,Action<int> progress=null,string profilePath=null,long start=0,long length=-1){using(var src=new Pcm16(input))using(var profile=new Pcm16(profilePath??input)){
   if(src.Rate!=profile.Rate)throw new IOException("Örnekleme hızları eşit değil");start=Math.Max(0,Math.Min(src.Frames-1,start));long frames=length<0?src.Frames-start:Math.Min(length,src.Frames-start);var result=new DspResult{Seconds=frames/(double)src.Rate};var fft=new FastFft(N);double[] noise=opts.Reduction>0?NoiseProfile(profile,opts,fft,cancel):new double[N/2+1];var sorted=(double[])noise.Clone();Array.Sort(sorted);result.MedianNoiseDb=Db(sorted[sorted.Length/2]*16/(N*(double)N));using(var w=Pcm16.Writer(output,src.Rate,frames)){for(long i=0;i<frames;i+=Chunk){Check(cancel);int n=(int)Math.Min(Chunk,frames-i);float[] x=src.Read(start+i-Pad,n+2*Pad);result.Clicks+=Repair(x,opts.Click,false,cancel,Pad,n);result.Crackles+=Repair(x,opts.Crackle,true,cancel,Pad,n);x=Reduce(x,fft,noise,opts,src.Rate,cancel);Pcm16.Write(w,x,Pad,n);if(progress!=null)progress((int)((i+n)*100/frames));}}return result;
  }}
 }
 public sealed class QualityStats { public string EngineName;
  public double OriginalRms,CleanRms,DeltaRms,QuietReduction,Correlation,PeakOriginal,PeakClean,PeakDelta;public long Clipped,DeltaClipped,Frames;public double[] BandChange;public DspResult Dsp;public int Lag;public bool Trimmed;
  public double AuditionGain{get{return DeltaRms<=-120?0:Math.Max(0,Math.Min(36,Math.Min(-2-PeakDelta,-24-DeltaRms)));}}
  static double Db(double x){return 10*Math.Log10(Math.Max(1e-14,x));}
  public static QualityStats Compare(string a,string b,string delta,double quiet,Func<bool> cancel=null){using(var x=new Pcm16(a))using(var y=new Pcm16(b)){if(x.Rate!=y.Rate||x.Frames!=y.Frames)throw new IOException("Karşılaştırma için aynı süre ve örnekleme gerekli");var s=new QualityStats{Frames=x.Frames};long from=(long)(quiet*x.Rate),to=from+(long)(.8*x.Rate);double xx=0,yy=0,dd=0,xy=0,qx=0,qy=0;using(var w=Pcm16.Writer(delta,x.Rate,x.Frames)){for(long i=0;i<x.Frames;i+=65536){if(cancel!=null&&cancel())throw new OperationCanceledException();int n=(int)Math.Min(65536,x.Frames-i);float[] u=x.Read(i,n),v=y.Read(i,n);var d=new float[n*2];for(int j=0;j<n*2;j++){double p=u[j],q=v[j],r=p-q;d[j]=(float)r;xx+=p*p;yy+=q*q;dd+=r*r;xy+=p*q;s.PeakOriginal=Math.Max(s.PeakOriginal,Math.Abs(p));s.PeakClean=Math.Max(s.PeakClean,Math.Abs(q));s.PeakDelta=Math.Max(s.PeakDelta,Math.Abs(r));if(Math.Abs(q)>=32767/32768.0)s.Clipped++;if(r<-1||r>32767/32768.0)s.DeltaClipped++;long at=i+j/2;if(at>=from&&at<to){qx+=p*p;qy+=q*q;}}Pcm16.Write(w,d,0,n);}}
   double size=x.Frames*2.0;s.OriginalRms=Db(xx/size);s.CleanRms=Db(yy/size);s.DeltaRms=Db(dd/size);s.QuietReduction=Db(qx)-Db(qy);s.Correlation=xy/Math.Sqrt(Math.Max(1e-30,xx*yy));s.PeakOriginal=Db(s.PeakOriginal*s.PeakOriginal);s.PeakClean=Db(s.PeakClean*s.PeakClean);s.PeakDelta=Db(s.PeakDelta*s.PeakDelta);
   // Approximate frequency-band energy change, sampled across the recording (same windows).
   var fft=new FastFft(2048);double[] u1=new double[5],u2=new double[5],re=new double[2048],im=new double[2048];for(int t=0;t<64;t++){if(cancel!=null&&cancel())throw new OperationCanceledException();long at=(long)((t+.5)*x.Frames/64)-1024;foreach(int mode in new[]{0,1}){float[] v=(mode==0?x:y).Read(at,2048);for(int j=0;j<2048;j++){double win=.5-.5*Math.Cos(2*Math.PI*j/2048);re[j]=win*v[j*2];im[j]=win*v[j*2+1];}fft.Run(re,im);for(int k=1;k<1024;k++){double hz=k*x.Rate/2048.0;int z=hz<200?0:hz<1000?1:hz<3000?2:hz<6000?3:4;(mode==0?u1:u2)[z]+=re[k]*re[k]+im[k]*im[k]+re[2048-k]*re[2048-k]+im[2048-k]*im[2048-k];}}}s.BandChange=new double[5];for(int j=0;j<5;j++)s.BandChange[j]=Db(u2[j])-Db(u1[j]);return s;
  }}
  public string Report(){var c=CultureInfo.InvariantCulture;return (String.IsNullOrEmpty(EngineName)?"":EngineName+"\r\n\r\n")+String.Format(c,"A RMS: {0:0.0} dBFS\r\nB RMS: {1:0.0} dBFS\r\nC RMS (A-B): {2:0.0} dBFS\r\nSessiz aralıkta azalma (0,8 sn): {3:0.0} dB\r\nDalga benzerliği (korelasyon): {4:0.00000}\r\nTepe A / B: {5:0.0} / {6:0.0} dBFS\r\nB tam ölçek örnekleri: {7}\r\nC taşan örnekler: {8}\r\nHizalama düzeltmesi: {9} örnek\r\nFrekans bölgesi enerji değişimi (yaklaşık):\r\n0–200 Hz: {10:0.0} dB\r\n200 Hz–1 kHz: {11:0.0} dB\r\n1–3 kHz: {12:0.0} dB\r\n3–6 kHz: {13:0.0} dB\r\n6 kHz üstü: {14:0.0} dB\r\n",OriginalRms,CleanRms,DeltaRms,QuietReduction,Correlation,PeakOriginal,PeakClean,Clipped,DeltaClipped,Lag,BandChange[0],BandChange[1],BandChange[2],BandChange[3],BandChange[4])+(Dsp==null?"":String.Format(c,"AR onarım grupları (iki kanal toplamı): {0}\r\nİnce çıtırtı onarım grupları: {1}\r\n",Dsp.Clicks,Dsp.Crackles))+"\r\nBu ölçümler işitsel kalite puanı değildir; C'de müzik varsa azaltımı düşür.\r\n";}
 }
}
