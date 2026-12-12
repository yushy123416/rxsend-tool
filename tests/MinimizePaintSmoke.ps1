$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
Push-Location $project
try {
    $sources = @(Get-ChildItem src -Filter *.cs | ForEach-Object FullName)
    $testFile = Join-Path $PSScriptRoot 'MinimizePaintSmoke.cs'
    & "$env:WINDIR/Microsoft.NET/Framework/v4.0.30319/csc.exe" /nologo /target:exe /utf8output /main:RxToolbox.MinimizePaintSmoke /out:build/MinimizePaintSmoke.exe /win32manifest:src/app.manifest /resource:assets/app.png,RxToolbox.Brand /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Numerics.dll /r:System.Net.Http.dll /r:System.IO.Compression.dll @sources $testFile
    if ($LASTEXITCODE -ne 0) { throw 'Paint regression build failed' }
    & ./build/MinimizePaintSmoke.exe
    if ($LASTEXITCODE -ne 0) { throw 'Paint regression failed' }
} finally { Pop-Location }
