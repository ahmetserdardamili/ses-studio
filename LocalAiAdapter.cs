using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace SesStudio {
 // Future model adapter contract. No installation, network access or automatic execution is performed here.
 public sealed class LocalAiAdapter {
  readonly string python,script,weights;
  public LocalAiAdapter(string pythonExecutable,string adapterScript,string modelWeights){python=pythonExecutable;script=adapterScript;weights=modelWeights;}
  public bool Installed{get{return File.Exists(python)&&File.Exists(script)&&File.Exists(weights);}}
  public void Restore(string input,string output,Func<bool> cancel){
   if(!Installed)throw new InvalidOperationException("Yerel model ve adaptör henüz kurulu değil.");
   if(String.Equals(Path.GetFullPath(input),Path.GetFullPath(output),StringComparison.OrdinalIgnoreCase))throw new IOException("Kaynak üzerine yazılamaz.");
   if(File.Exists(output))throw new IOException("Model için yeni, ayrı bir çıktı yolu kullanın.");
   var args=Engine.Join(script,"--input",input,"--output",output,"--weights",weights,"--offline");
   using(var p=Process.Start(new ProcessStartInfo{FileName=python,Arguments=args,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})){var o=p.StandardOutput.ReadToEndAsync();var e=p.StandardError.ReadToEndAsync();while(!p.WaitForExit(100)){if(cancel!=null&&cancel()){try{p.Kill();}catch{}p.WaitForExit();throw new OperationCanceledException();}}Task.WaitAll(o,e);if(p.ExitCode!=0)throw new IOException("Model işlemi başarısız: "+e.Result);}
   using(var a=new Pcm16(input))using(var b=new Pcm16(output)){if(a.Frames!=b.Frames||a.Rate!=b.Rate)throw new IOException("Model çıktısında örnek hızı veya süre değişti. Karşılaştırma kabul edilmedi.");}
  }
 }
}
