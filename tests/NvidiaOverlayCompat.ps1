param([Parameter(Mandatory=$true)][string]$Bundle,[string]$Previous)
$ErrorActionPreference='Stop'
$dir=Join-Path $env:TEMP ("rxsend-compat-"+[guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $dir | Out-Null
try{
 $exe=Join-Path $dir 'Check.exe'
 $src=Join-Path $PSScriptRoot '../src/NvidiaOverlayProtection.cs'
 $check=Join-Path $dir 'Check.cs'
 @"
using System;
using System.IO;
using P=RxToolbox.NvidiaOverlayProtection;
class Check {
 static void Require(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 static void Reject(string path,bool restore){
  try{P.ChangeBundle(path,restore);}catch(InvalidOperationException){return;}
  throw new Exception("Unexpected write");
 }
 static void Main(string[] args){
  string path=args[0],dir=Path.GetDirectoryName(path),index=Path.Combine(dir,"index.html");
  File.WriteAllText(index,"<script src='./main.new123.js' type='module'></script>");
  Require(P.FindBundle(dir)==path,"new filename");
  File.AppendAllText(index,"<script src='main.other.js'></script>");
  Require(P.FindBundle(dir)==null,"ambiguous entry rejected");
  File.WriteAllText(index,"<script src='../main.escape.js'></script>");
  Require(P.FindBundle(dir)==null,"relative traversal rejected");
  Console.WriteLine("Installed NVIDIA app status: "+P.Status());
  Require(P.Inspect(path)==P.PatchState.Supported,"signed compatible bundle");
  var future=System.Text.Encoding.UTF8.GetBytes("// new build\n"+File.ReadAllText(path));
  Require(P.BuildPatch(future).Length>future.Length,"compatible content changes");
  try{P.BuildPatch(System.Text.Encoding.UTF8.GetBytes(File.ReadAllText(path).Replace("isPreviousSessionRunning(){","changed(){")));throw new Exception("Missing anchor accepted");}
  catch(InvalidOperationException){Console.WriteLine("PASS missing anchor rejected");}
  string backup=path+".rxsend-original.js";
  if(args.Length>1){
   File.Copy(args[1],path+".rxsend-original");
   Require(P.Inspect(path)==P.PatchState.Supported,"stale backup after update");
   Reject(path,true);
  }
  P.ChangeBundle(path,false);
  Require(P.Inspect(path)==P.PatchState.Installed,"installed");
  File.Copy(path,Path.Combine(dir,"patched.js"));
  Reject(path,false);
  File.AppendAllText(path,"// unexpected edit");
  Reject(path,true);
  Require(File.Exists(backup),"unrelated change preserves backup");
  File.Copy(Path.Combine(dir,"patched.js"),path,true);
  P.ChangeBundle(path,true);
  Require(!File.Exists(backup),"restore clears active backup");
  File.Copy(path,Path.Combine(dir,"restored.js"));
  File.AppendAllText(path,"// invalid signature");
  Require(P.Inspect(path)==P.PatchState.Unavailable,"reject invalid signature");
  Reject(path,false);
 }
}
"@ | Set-Content -LiteralPath $check -Encoding UTF8
 & "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 "/out:$exe" $src $check
 if($LASTEXITCODE){throw 'Compile failed'}
 $path=Join-Path $dir 'main.new123.js'
 Copy-Item -LiteralPath $Bundle -Destination $path
 $params=@($path)
 if($Previous){$params+=$Previous}
 & $exe @params
 if($LASTEXITCODE){throw 'Compatibility checks failed'}
 & node --check (Join-Path $dir 'patched.js')
 if($LASTEXITCODE){throw 'Invalid patched JS'}
 if((Get-FileHash -LiteralPath $Bundle).Hash -ne (Get-FileHash (Join-Path $dir 'restored.js')).Hash){throw 'Unexpected file content'}
 'PASS patched syntax and restored content'
}finally{
 if((Split-Path $dir -Parent) -eq $env:TEMP -and (Split-Path $dir -Leaf) -match '^rxsend-compat-[0-9a-f]{32}$'){Remove-Item -LiteralPath $dir -Recurse -Force}
}
