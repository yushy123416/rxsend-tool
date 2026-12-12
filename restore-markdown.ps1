$ErrorActionPreference='Stop'
$destination=Join-Path $PSScriptRoot 'lib/markdig'
New-Item -ItemType Directory -Force $destination | Out-Null
$dependencies=Get-Content (Join-Path $PSScriptRoot 'src/markdown-dependencies.json') -Raw | ConvertFrom-Json
foreach($dependency in $dependencies){
    $target=Join-Path $destination $dependency.file
    if((Test-Path -LiteralPath $target) -and (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -eq $dependency.sha256){continue}
    $cache=Join-Path $PSScriptRoot ('build/dependencies/'+$dependency.package+'-'+$dependency.version)
    New-Item -ItemType Directory -Force $cache | Out-Null
    $archive=Join-Path $cache 'package.zip'
    Invoke-WebRequest ('https://api.nuget.org/v3-flatcontainer/'+$dependency.package+'/'+$dependency.version+'/'+$dependency.package+'.'+$dependency.version+'.nupkg') -OutFile $archive
    Expand-Archive -LiteralPath $archive -DestinationPath $cache -Force
    $source=Join-Path $cache $dependency.path
    if((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $dependency.sha256){throw ('Dependency checksum mismatch: '+$dependency.file)}
    Copy-Item -LiteralPath $source -Destination $target -Force
}
