using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Forms;

namespace SesStudio {
 public sealed class SpectralData : IDisposable {
  public Bitmap Image; public double Start,Length; public int MaxHz;
  public void Dispose(){if(Image!=null){Image.Dispose();Image=null;}}
  static readonly int N=2048;
  static readonly double[] Window=MakeWindow();
  static double[] MakeWindow(){var w=new double[N];for(int i=0;i<N;i++)w[i]=.5-.5*Math.Cos(2*Math.PI*i/(N-1));return w;}
  static void FFT(double[] re,double[] im){
   for(int i=1,j=0;i<N;i++){int bit=N>>1;for(; (j&bit)!=0;bit>>=1)j^=bit;j^=bit;if(i<j){double t=re[i];re[i]=re[j];re[j]=t;t=im[i];im[i]=im[j];im[j]=t;}}
   for(int len=2;len<=N;len<<=1){double ang=-2*Math.PI/len,wr0=Math.Cos(ang),wi0=Math.Sin(ang);for(int i=0;i<N;i+=len){double wr=1,wi=0;for(int j=0;j<len/2;j++){int a=i+j,b=a+len/2;double r=re[b]*wr-im[b]*wi,z=re[b]*wi+im[b]*wr;re[b]=re[a]-r;im[b]=im[a]-z;re[a]+=r;im[a]+=z;double v=wr*wr0-wi*wi0;wi=wr*wi0+wi*wr0;wr=v;}}}
  }
  static readonly Color[] ramp={Color.FromArgb(12,18,38),Color.FromArgb(32,44,94),Color.FromArgb(31,118,153),Color.FromArgb(52,188,161),Color.FromArgb(253,201,82),Color.FromArgb(255,246,218)};
  public static Color ColorAt(double db){
   double t=Math.Max(0,Math.Min(1,(db+100)/80));
   double f=t*(ramp.Length-1);int i=Math.Min(ramp.Length-2,(int)f);double u=f-i;return Color.FromArgb((int)(ramp[i].R*(1-u)+ramp[i+1].R*u),(int)(ramp[i].G*(1-u)+ramp[i+1].G*u),(int)(ramp[i].B*(1-u)+ramp[i+1].B*u));
  }
  public static SpectralData Read(string path,double start,double length,int maxHz,int width=920,int height=220,CancellationToken ct=default(CancellationToken)){
   using(var stream=File.OpenRead(path))using(var reader=new BinaryReader(stream)){
    if(new string(reader.ReadChars(4))!="RIFF")throw new IOException("PCM WAV gerekli.");reader.ReadUInt32();reader.ReadChars(4);int channels=0,rate=0,bits=0;long offset=0,size=0;
    while(stream.Position+8<=stream.Length){string tag=new string(reader.ReadChars(4));uint n=reader.ReadUInt32();long p=stream.Position;if(tag=="fmt "){reader.ReadUInt16();channels=reader.ReadUInt16();rate=reader.ReadInt32();reader.ReadUInt32();reader.ReadUInt16();bits=reader.ReadUInt16();}if(tag=="data"){offset=p;size=Math.Min(n,stream.Length-p);break;}stream.Position=p+n+(n%2);}
    if(offset==0||rate==0||channels<1||bits!=16)throw new IOException("16-bit PCM gerekli.");long frames=size/(channels*2);double duration=frames/(double)rate;start=Math.Max(0,Math.Min(start,duration));length=Math.Max(.001,Math.Min(length,duration-start));maxHz=Math.Min(maxHz,rate/2);
    var pixels=new int[width*height];var re=new double[N];var im=new double[N];var energy=new double[N/2+1];byte[] buf=new byte[N*channels*2];int frameBytes=channels*2;double norm=16/Math.Pow(N-1,2);
    // Three windows per column for wide views, one for detail. Average channel power without summing stereo phases.
    int windows=length/width>N/(double)rate?3:1;
    for(int x=0;x<width;x++){
     ct.ThrowIfCancellationRequested();Array.Clear(energy,0,energy.Length);
     for(int k=0;k<windows;k++){
      double t=start+length*(x+(k+.5)/windows)/width;long frame=Math.Max(0,Math.Min(Math.Max(0,frames-N),(long)(t*rate)-N/2));stream.Position=offset+frame*frameBytes;Array.Clear(buf,0,buf.Length);int count=stream.Read(buf,0,(int)Math.Min(buf.Length,(frames-frame)*frameBytes));int valid=count/frameBytes;
      for(int ch=0;ch<channels;ch++){Array.Clear(im,0,N);for(int j=0;j<N;j++)re[j]=j<valid?BitConverter.ToInt16(buf,j*frameBytes+2*ch)/32768.0*Window[j]:0;FFT(re,im);for(int b=0;b<=N/2;b++)energy[b]+=(re[b]*re[b]+im[b]*im[b])*norm/(channels*windows);}
     }
     for(int y=0;y<height;y++){double hz=(height-1-y)/(double)(height-1)*maxHz;double k=hz*N/rate;int i=Math.Min(N/2-1,(int)k);double p=energy[i]+(energy[i+1]-energy[i])*(k-i);pixels[y*width+x]=ColorAt(10*Math.Log10(Math.Max(1e-14,p))).ToArgb();}
    }
    Bitmap bmap=new Bitmap(width,height,PixelFormat.Format32bppArgb);var bd=bmap.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);try{for(int y=0;y<height;y++)Marshal.Copy(pixels,y*width,IntPtr.Add(bd.Scan0,y*bd.Stride),width);}finally{bmap.UnlockBits(bd);}
    return new SpectralData{Image=bmap,Start=start,Length=length,MaxHz=maxHz};
   }
  }
 }
 sealed class SpectrumCanvas:Control {
  public SpectralData Data;public double Marker;public string Title;public Color Tint;public Action<double> SelectAt;
  readonly Font labelFont=new Font("Segoe UI",9),headFont=new Font("Segoe UI Semibold",11);
  public SpectrumCanvas(string name,Color tint){Title=name;Tint=tint;DoubleBuffered=true;BackColor=Color.FromArgb(30,40,53);Cursor=Cursors.Cross;}
  Rectangle Chart(){return new Rectangle(62,34,Math.Max(1,Width-125),Math.Max(1,Height-60));}
  protected override void OnMouseDown(MouseEventArgs e){var r=Chart();if(Data!=null&&r.Contains(e.Location)&&SelectAt!=null)SelectAt(Data.Start+Data.Length*(e.X-r.X)/(double)r.Width);}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(BackColor);var r=Chart();using(var b=new SolidBrush(Tint))g.DrawString(Title,headFont,b,12,8);
   if(Data==null){using(var b=new SolidBrush(Color.FromArgb(160,172,190)))g.DrawString("Henüz veri yok / hesaplanıyor",labelFont,b,70,55);return;}
   g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;g.DrawImage(Data.Image,r);
   using(var br=new SolidBrush(Color.FromArgb(185,196,212)))using(var pen=new Pen(Color.FromArgb(66,255,255,255))){
    for(int i=0;i<=6;i++){int y=r.Bottom-r.Height*i/6;g.DrawLine(pen,r.Left,y,r.Right,y);g.DrawString((Data.MaxHz*i/6000.0).ToString("0.#")+" k",labelFont,br,9,y-8);}
    for(int i=0;i<=5;i++){int x=r.Left+r.Width*i/5;g.DrawLine(pen,x,r.Top,x,r.Bottom);string v=(Data.Start+Data.Length*i/5).ToString("0.0")+" s";g.DrawString(v,labelFont,br,Math.Min(x,r.Right-40),r.Bottom+3);}
    int px=r.Left+(int)((Marker-Data.Start)/Data.Length*r.Width);if(px>=r.Left&&px<=r.Right){int end=Math.Min(r.Right,px+Math.Max(1,(int)(.8/Data.Length*r.Width)));using(var shade=new SolidBrush(Color.FromArgb(90,255,198,90)))g.FillRectangle(shade,px,r.Top,Math.Max(1,end-px),r.Height);using(var mark=new Pen(Color.White,2))g.DrawLine(mark,px,r.Top,px,r.Bottom);}
    int lx=r.Right+10;for(int y=0;y<r.Height;y++)using(var p=new Pen(SpectralData.ColorAt(-20-80.0*y/Math.Max(1,r.Height-1))))g.DrawLine(p,lx,r.Top+y,lx+12,r.Top+y);
    g.DrawString("-20",labelFont,br,lx+16,r.Top-1);g.DrawString("-60",labelFont,br,lx+16,r.Top+r.Height/2-7);g.DrawString("-100",labelFont,br,lx+16,r.Bottom-15);
   }
  }
  protected override void Dispose(bool d){if(d){if(Data!=null)Data.Dispose();labelFont.Dispose();headFont.Dispose();}base.Dispose(d);}
 }
 public sealed class SpectralWindow:Form{
  readonly string a,b,c;readonly double duration;readonly SpectrumCanvas first=new SpectrumCanvas("A  ORİJİNAL",Color.FromArgb(81,154,242)),second=new SpectrumCanvas("B  TEMİZLENMİŞ",Color.FromArgb(70,210,165));
  readonly ComboBox zoom=new ComboBox(),hz=new ComboBox(),compare=new ComboBox();readonly TrackBar position=new TrackBar();readonly Label status=new Label(),range=new Label();readonly Button use=new Button(),go=new Button();CancellationTokenSource cancel;int revision;bool closing;
  public double Marker{get;private set;}public bool UseProfile{get;private set;}
  public bool TestReady{get{return first.Data!=null&&(b==null||second.Data!=null);}}
  static Color Bg=Color.FromArgb(17,24,34),Fg=Color.FromArgb(232,238,246),Card=Color.FromArgb(39,50,65);
  public SpectralWindow(string aPath,string bPath,string cPath,double seconds,double cursor){
   a=aPath;b=bPath;c=cPath;duration=seconds;Marker=Math.Max(0,Math.Min(cursor,duration));Text="Ses Studio | Spektral analiz";ClientSize=new Size(1100,720);MinimumSize=new Size(850,590);StartPosition=FormStartPosition.CenterParent;BackColor=Bg;ForeColor=Fg;Font=new Font("Segoe UI",10);
   var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(14),BackColor=Bg};foreach(int h in new[]{42,42,36})root.RowStyles.Add(new RowStyle(SizeType.Absolute,h));root.RowStyles.Add(new RowStyle(SizeType.Percent,50));root.RowStyles.Add(new RowStyle(SizeType.Percent,50));root.RowStyles.Add(new RowStyle(SizeType.Absolute,50));Controls.Add(root);
   var title=new Label{Text="SPEKTRAL ANALİZ   •   STFT / sabit dBFS ölçeği",ForeColor=Fg,Font=new Font("Segoe UI Semibold",17),Dock=DockStyle.Fill};root.Controls.Add(title,0,0);
   var opts=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4};for(int i=0;i<4;i++)opts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));root.Controls.Add(opts,0,1);Combo(zoom,new[]{"Tam kayıt","30 saniye","10 saniye","2 saniye"});Combo(hz,new[]{"0 – 12 kHz","0 – 6 kHz","0 – 24 kHz"});Combo(compare,c!=null?new[]{"A / B karşılaştır","A / C fark"}:new[]{"A / B karşılaştır"});opts.Controls.Add(zoom,0,0);opts.Controls.Add(hz,1,0);opts.Controls.Add(compare,2,0);range.Dock=DockStyle.Fill;range.TextAlign=ContentAlignment.MiddleRight;opts.Controls.Add(range,3,0);
   position.Dock=DockStyle.Fill;position.Minimum=0;position.Maximum=1000;position.TickStyle=TickStyle.None;position.AutoSize=false;position.Value=(int)(Marker/Math.Max(.001,duration)*1000);root.Controls.Add(position,0,2);
   first.Dock=second.Dock=DockStyle.Fill;first.Margin=second.Margin=new Padding(0,4,0,4);first.SelectAt=second.SelectAt=t=>{Marker=t;UpdateMarker();};root.Controls.Add(first,0,3);root.Controls.Add(second,0,4);
   var buttons=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3};buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,200));buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,245));root.Controls.Add(buttons,0,5);
   status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;buttons.Controls.Add(status,0,0);ButtonStyle(go,"İmleci buraya getir");ButtonStyle(use,"0,8 sn gürültü profili seç");buttons.Controls.Add(go,1,0);buttons.Controls.Add(use,2,0);
   go.Click+=(s,e)=>{UseProfile=false;DialogResult=DialogResult.OK;Close();};use.Click+=(s,e)=>{UseProfile=true;Marker=Math.Max(0,Math.Min(Marker,duration-.8));DialogResult=DialogResult.OK;Close();};
   zoom.SelectedIndexChanged+=async(s,e)=>await Render();hz.SelectedIndexChanged+=async(s,e)=>await Render();compare.SelectedIndexChanged+=async(s,e)=>await Render();position.MouseUp+=async(s,e)=>await Render();position.KeyUp+=async(s,e)=>await Render();Shown+=async(s,e)=>await Render();FormClosing+=(s,e)=>{closing=true;if(cancel!=null)cancel.Cancel();};UpdateMarker();
  }
  static void Combo(ComboBox x,string[] values){x.Dock=DockStyle.Fill;x.DropDownStyle=ComboBoxStyle.DropDownList;x.Items.AddRange(values);x.SelectedIndex=0;}
  static void ButtonStyle(Button x,string name){x.Text=name;x.Dock=DockStyle.Fill;x.BackColor=Card;x.ForeColor=Fg;x.FlatStyle=FlatStyle.Flat;x.Margin=new Padding(4);}
  void UpdateMarker(){first.Marker=second.Marker=Marker;first.Invalidate();second.Invalidate();status.Text="İmleç: "+Marker.ToString("0.000")+" s   |   Örnek: 0,8 saniye";}
  async Task Render(){
   if(closing)return;if(cancel!=null)cancel.Cancel();var tokenSource=new CancellationTokenSource();cancel=tokenSource;var token=tokenSource.Token;int rev=++revision;double length=Math.Min(duration,new[]{duration,30,10,2}[zoom.SelectedIndex]);double start=Math.Max(0,Math.Min(duration-length,position.Value/1000.0*duration-length/2));int max=new[]{12000,6000,24000}[hz.SelectedIndex];string other=compare.SelectedIndex==1?c:b;range.Text=start.ToString("0.0")+" – "+(start+length).ToString("0.0")+" s";second.Title=compare.SelectedIndex==1?"C  ÇIKARILAN FARK":"B  TEMİZLENMİŞ";status.Text="Spektrum hesaplanıyor…";SpectralData aa=null,bb=null;
   try{aa=await Task.Run(()=>SpectralData.Read(a,start,length,max,920,220,token));if(other!=null)bb=await Task.Run(()=>SpectralData.Read(other,start,length,max,920,220,token));if(closing||rev!=revision)return;if(first.Data!=null)first.Data.Dispose();if(second.Data!=null)second.Data.Dispose();first.Data=aa;aa=null;second.Data=bb;bb=null;UpdateMarker();}
   catch(OperationCanceledException){}catch(Exception e){if(!closing&&rev==revision)status.Text="Analiz hatası: "+e.Message;}
   finally{if(aa!=null)aa.Dispose();if(bb!=null)bb.Dispose();if(cancel==tokenSource)cancel=null;tokenSource.Dispose();}
  }
 }
}
