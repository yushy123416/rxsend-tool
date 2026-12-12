param()
$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot
Push-Location $project
try {
 $sources=@(Get-ChildItem src -Filter *.cs | ForEach-Object FullName)
 $refs=@('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:System.Numerics.dll','/r:System.Net.Http.dll','/r:System.IO.Compression.dll')
 $refs+=@(Get-ChildItem "$project\lib/markdig" -Filter *.dll | ForEach-Object { '/r:'+$_.FullName; '/resource:'+$_.FullName+',RxToolbox.Dependency.'+$_.Name })
 & "$env:WINDIR/Microsoft.NET/Framework/v4.0.30319/csc.exe" /nologo /target:exe /utf8output /main:RxToolbox.InteractionUiTests "/out:$project\build\InteractionUiTests.exe" "/resource:$project\assets\app.png,RxToolbox.Brand" "/win32manifest:$project\src\app.manifest" @refs @sources "$project\tests\InteractionUiTests.cs"
 if($LASTEXITCODE -ne 0){throw 'Interaction UI compilation failed'}
 $configPath=Join-Path $env:LOCALAPPDATA 'RxToolbox/settings.json'
 $configExisted=Test-Path -LiteralPath $configPath
 $configBackup=if($configExisted){[IO.File]::ReadAllBytes($configPath)}else{$null}
 try { & "$project\build\InteractionUiTests.exe"; if($LASTEXITCODE -ne 0){throw 'Interaction UI checks failed'} }
 finally {if($configExisted){[IO.File]::WriteAllBytes($configPath,$configBackup)}elseif(Test-Path -LiteralPath $configPath){Remove-Item -LiteralPath $configPath}}
} finally {Pop-Location}


