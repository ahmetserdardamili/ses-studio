using System;
using System.Drawing;
using System.Windows.Forms;

namespace SesStudio {
 public sealed class RestorationSettings {
  public int Rumble,Wavelet,Crackle=15,BandStart; public bool Declip,Music=true,Protect=true;
 }
 public sealed class RestorationDialog:Form {
  readonly ComboBox rumble=new ComboBox(),engine=new ComboBox(),band=new ComboBox(),preset=new ComboBox();readonly CheckBox clip=new CheckBox(),protect=new CheckBox();readonly TrackBar wavelet=new TrackBar(),crackle=new TrackBar();readonly Label level=new Label(),crackleLevel=new Label();
  public int Preset{get{return preset.SelectedIndex;}}
  public RestorationDialog(RestorationSettings current){
   Text="Ses Studio | Restorasyon motoru";ClientSize=new Size(620,575);MinimumSize=new Size(620,600);StartPosition=FormStartPosition.CenterParent;BackColor=Color.FromArgb(17,24,34);ForeColor=Color.FromArgb(232,238,246);Font=new Font("Segoe UI",10);
   var p=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=15};foreach(int h in new[]{36,28,35,33,28,34,28,34,28,34,34,28,34})p.RowStyles.Add(new RowStyle(SizeType.Absolute,h));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.RowStyles.Add(new RowStyle(SizeType.Absolute,46));Controls.Add(p);
   p.Controls.Add(new Label{Text="Restorasyon motoru ve filtreler",Font=new Font("Segoe UI Semibold",16),Dock=DockStyle.Fill},0,0);p.Controls.Add(LabelOf("İşleme yöntemi"),0,1);Combo(engine,new[]{"Müzik korumalı AR + STFT (yerel)","Klasik FFmpeg (önceki sürüm)"},current.Music?0:1);p.Controls.Add(engine,0,2);
   protect.Dock=DockStyle.Fill;protect.Text="Harmonik tepe ve müzikal atakları koru";protect.Checked=current.Protect;p.Controls.Add(protect,0,3);
   crackleLevel.Dock=DockStyle.Fill;p.Controls.Add(crackleLevel,0,4);Bar(crackle,100,current.Crackle);p.Controls.Add(crackle,0,5);crackle.ValueChanged+=(s,e)=>crackleLevel.Text="İnce çıtırtı tespiti: "+crackle.Value+"%";crackleLevel.Text="İnce çıtırtı tespiti: "+crackle.Value+"%";
   p.Controls.Add(LabelOf("FFT gürültü azaltma bölgesi"),0,6);Combo(band,new[]{"Tüm frekanslar","2 kHz ve üstü (yumuşak geçiş)","4 kHz ve üstü (yumuşak geçiş)"},Array.IndexOf(new[]{0,2000,4000},current.BandStart));p.Controls.Add(band,0,7);
   p.Controls.Add(LabelOf("Mekanik uğultu (high-pass)"),0,8);Combo(rumble,new[]{"Kapalı","25 Hz","40 Hz","60 Hz"},Array.IndexOf(new[]{0,25,40,60},current.Rumble));p.Controls.Add(rumble,0,9);
   clip.Dock=DockStyle.Fill;clip.Text="Kırpılmış sinyal tepelerini onar (declip)";clip.Checked=current.Declip;p.Controls.Add(clip,0,10);
   level.Dock=DockStyle.Fill;p.Controls.Add(level,0,11);Bar(wavelet,50,current.Wavelet);p.Controls.Add(wavelet,0,12);wavelet.ValueChanged+=(s,e)=>level.Text="Wavelet gürültü azaltma: "+wavelet.Value+"% (deneysel)";level.Text="Wavelet gürültü azaltma: "+wavelet.Value+"% (deneysel)";
   Combo(preset,new[]{"Ana ayarları değiştirme","Nazik müzik (12 dB)","Dengeli cızırtı (18 dB / 2 kHz üstü)","Klasik güçlü (V5 / 24 dB)"},0);p.Controls.Add(preset,0,13);
   var buttons=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3};for(int i=0;i<3;i++)buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));p.Controls.Add(buttons,0,14);
   Button reset=ButtonOf("Ek filtreleri kapat"),cancel=ButtonOf("Vazgeç"),ok=ButtonOf("Uygula");buttons.Controls.Add(reset,0,0);buttons.Controls.Add(cancel,1,0);buttons.Controls.Add(ok,2,0);reset.Click+=(s,e)=>{rumble.SelectedIndex=0;clip.Checked=false;wavelet.Value=0;crackle.Value=0;band.SelectedIndex=0;preset.SelectedIndex=0;};cancel.DialogResult=DialogResult.Cancel;ok.DialogResult=DialogResult.OK;AcceptButton=ok;CancelButton=cancel;engine.SelectedIndexChanged+=(s,e)=>protect.Enabled=crackle.Enabled=band.Enabled=engine.SelectedIndex==0;protect.Enabled=crackle.Enabled=band.Enabled=engine.SelectedIndex==0;
  }
  static Label LabelOf(string t){return new Label{Text=t,Dock=DockStyle.Fill,ForeColor=Color.FromArgb(156,172,193)};}
  static void Combo(ComboBox c,string[] items,int sel){c.Dock=DockStyle.Fill;c.DropDownStyle=ComboBoxStyle.DropDownList;c.Items.AddRange(items);c.SelectedIndex=Math.Max(0,sel);}
  static void Bar(TrackBar x,int max,int val){x.Dock=DockStyle.Fill;x.Minimum=0;x.Maximum=max;x.TickFrequency=10;x.AutoSize=false;x.Value=val;}
  static Button ButtonOf(string t){return new Button{Text=t,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(39,50,65),ForeColor=Color.FromArgb(232,238,246)};}
  public void CopyTo(RestorationSettings v){v.Rumble=new[]{0,25,40,60}[rumble.SelectedIndex];v.Declip=clip.Checked;v.Wavelet=wavelet.Value;v.Music=engine.SelectedIndex==0;v.Protect=protect.Checked;v.Crackle=crackle.Value;v.BandStart=new[]{0,2000,4000}[band.SelectedIndex];}
 }
}
