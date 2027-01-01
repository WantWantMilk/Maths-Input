param([string]$Output = (Join-Path $PSScriptRoot 'publish'),[switch]$Offline)
$ErrorActionPreference='Stop'
$project=Join-Path $PSScriptRoot 'MathPanel.csproj'
$cache=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $env:USERPROFILE '.nuget\packages'}
if($Offline){dotnet restore $project --source $cache -p:NuGetAudit=false}else{dotnet restore $project}
if($LASTEXITCODE){throw 'Restore failed'}
dotnet publish $project -c Release -r win-x64 --self-contained true --no-restore -p:DebugType=None -o $Output
if($LASTEXITCODE){throw 'Publish failed'}
Copy-Item (Join-Path $PSScriptRoot 'obj\Release\net8.0-windows10.0.19041.0\win-x64\*.xbf') -Destination $Output
# Index the WinUI & Windows App SDK resources without the Visual Studio MSIX workload.
$pri=Join-Path $cache 'microsoft.windows.sdk.buildtools\10.0.26100.1742\bin\10.0.26100.0\x64\makepri.exe'
$staging=Join-Path $PSScriptRoot 'obj\resource-input'
$cfg=Join-Path $PSScriptRoot 'obj\resources.xml'
$null=New-Item -ItemType Directory -Path $staging -Force
Get-ChildItem -LiteralPath $Output -File | Where-Object {$_.Name -like 'Microsoft*.pri' -or $_.Extension -eq '.xbf'} | Copy-Item -Destination $staging
& $pri createconfig /cf $cfg /dq zh-CN /o | Out-Null
if($LASTEXITCODE){throw 'PRI configuration failed'}
$xml=[xml](Get-Content -LiteralPath $cfg -Raw)
$null=$xml.resources.RemoveChild($xml.resources.packaging)
$xml.Save($cfg)
& $pri new /pr $staging /cf $cfg /in MathsInput /of (Join-Path $Output 'resources.pri') /o | Out-Null
if($LASTEXITCODE){throw 'Resource indexing failed'}
Get-Item (Join-Path $Output 'Maths Input.exe')

