using System;
using System.Linq;
namespace RxToolbox {
 internal static class FullscreenDiscoveryTests {
  static int Main(string[] args){
   try{
    int[] pids=args.Select(int.Parse).ToArray();string reason;
    if(!GmodProcess.Validate(pids[0],out reason))throw new Exception("64-bit gmod.exe rejected: "+reason);
    if(!GmodProcess.Validate(pids[1],out reason))throw new Exception("Legacy gmod_win64.exe rejected: "+reason);
    for(int i=2;i<pids.Length;i++)if(GmodProcess.Validate(pids[i],out reason))throw new Exception("Unsafe target accepted: "+i);
    var found=GmodProcess.FindTargets(out reason);
    try{
     if(!found.Any(p=>p.Id==pids[0])||!found.Any(p=>p.Id==pids[1]))throw new Exception("Discovery omitted a supported window");
     if(found.Any(p=>pids.Skip(2).Contains(p.Id)))throw new Exception("Discovery included a rejected target");
    }finally{foreach(var p in found)p.Dispose();}
    Console.WriteLine("PASS discovery from "+(Environment.Is64BitProcess?"x64":"x86")+": both names accepted, x86/spoofed/unverified targets rejected");return 0;
   }catch(Exception e){Console.Error.WriteLine(e);return 1;}
  }
 }
}
