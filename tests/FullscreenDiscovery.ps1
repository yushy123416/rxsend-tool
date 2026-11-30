#requires -Version 5.1
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$fixtureRoot=Join-Path $root ('build\fullscreen-discovery-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $fixtureRoot|Out-Null
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$fixture=@'
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
class FixtureWindow : Form {
 protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x80;return p;}}
}
class Fixture {
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr window,int command);
 [STAThread]static void Main(){var f=new FixtureWindow{Text="RX discovery fixture",StartPosition=FormStartPosition.Manual,Location=new Point(-30000,-30000)};int count=0;var t=new Timer{Interval=200};t.Tick+=delegate{if(++count<4)ShowWindow(f.Handle,4);if(count>=300)f.Close();};t.Start();Application.Run(f);}
}
'@
$source=Join-Path $fixtureRoot 'Fixture.cs'
[IO.File]::WriteAllText($source,$fixture)
$cases=@(
    @{Dir='modern\bin\win64';Name='gmod.exe';Arch='x64';Marker='modern'},
    @{Dir='legacy';Name='gmod_win64.exe';Arch='x64';Marker='legacy'},
    @{Dir='x86';Name='gmod.exe';Arch='x86';Marker='x86'},
    @{Dir='other';Name='other.exe';Arch='x64';Marker='other'},
    @{Dir='unverified';Name='gmod.exe';Arch='x64';Marker=$null}
)
$processes=@()
try{
    foreach($case in $cases){
        $dir=Join-Path $fixtureRoot $case.Dir;New-Item -ItemType Directory -Force $dir|Out-Null
        if($case.Marker){$marker=Join-Path (Join-Path $fixtureRoot $case.Marker) 'garrysmod';New-Item -ItemType Directory -Force $marker|Out-Null;[IO.File]::WriteAllText((Join-Path $marker 'gameinfo.txt'),'GameInfo {}')}
        $exe=Join-Path $dir $case.Name
        & $compiler /nologo /target:winexe "/platform:$($case.Arch)" /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$exe" $source
        if($LASTEXITCODE -ne 0){throw 'Fixture compilation failed'}
        $processes+=Start-Process -FilePath $exe -WindowStyle Hidden -PassThru
    }
    $watch=[Diagnostics.Stopwatch]::StartNew()
    do{
        $ready=$true;foreach($p in $processes){$p.Refresh();if($p.MainWindowHandle -eq [IntPtr]::Zero){$ready=$false}}
        if($ready){break};Start-Sleep -Milliseconds 100
    }while($watch.Elapsed.TotalSeconds -lt 10)
    if(-not $ready){throw 'Fixture windows not ready'}
    foreach($arch in @('x86','x64')){
        $testExe=Join-Path $fixtureRoot "Discovery-$arch.exe"
        & $compiler /nologo /target:exe "/platform:$arch" "/out:$testExe" (Join-Path $root 'src\GmodProcess.cs') (Join-Path $PSScriptRoot 'FullscreenDiscovery.cs')
        if($LASTEXITCODE -ne 0){throw 'Discovery test compilation failed'}
        & $testExe @($processes|ForEach-Object {$_.Id.ToString()})
        if($LASTEXITCODE -ne 0){throw 'Managed discovery regression failed'}
    }
    $probe=Join-Path $root 'build\fullscreen\FullscreenTarget.exe'
    for($i=0;$i -lt $processes.Count;$i++){
        & $probe $processes[$i].Id
        $expected=if($i -lt 2){0}else{3}
        if($LASTEXITCODE -ne $expected){throw "Native target validation failed for fixture $i"}
    }
    'PASS native loader target validation for modern/legacy x64, x86, wrong basename and missing installation marker'
}finally{
    foreach($p in $processes){try{if(-not $p.HasExited){[void]$p.CloseMainWindow();if(-not $p.WaitForExit(1500)){$p.Kill()}}}finally{$p.Dispose()}}
}
