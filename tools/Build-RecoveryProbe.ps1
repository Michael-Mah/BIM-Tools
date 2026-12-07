param([ValidateSet(2026,2027)][int]$Version=2026,[string]$Tag='Probe')
$ErrorActionPreference='Stop'
if($Tag -notmatch '^[A-Za-z0-9]+$'){throw 'Invalid probe tag'}
$repo=Split-Path -Parent $PSScriptRoot
$folder=Join-Path $repo "tools/probe-bin/recovery/$Version/$Tag"
New-Item $folder -ItemType Directory -Force | Out-Null
$sdk=Join-Path $env:ProgramFiles "Autodesk/Navisworks Manage $Version"
$source=Join-Path $folder 'RecoveryWorkflowProbe.cs'
$text=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'RecoveryWorkflowProbe.cs')).Replace('BIM.AccRecoveryFlowProbe',"BIM.AccRecoveryFlow$Tag")
[IO.File]::WriteAllText($source,$text)
$argsList=@('/nologo','/target:library','/platform:x64',"/out:$folder/BIM.Recovery$Tag.dll","/define:NAVISWORKS$Version;AUDIT_PROBE",'/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Xml.dll','/reference:System.IO.Compression.dll','/reference:System.IO.Compression.FileSystem.dll')
foreach($name in 'Api','Clash','ComApi','Interop.ComApi'){$argsList+="/reference:$sdk/Autodesk.Navisworks.$name.dll"}
$argsList+=@(Get-ChildItem (Join-Path $repo 'src/BIM.Tools') -Recurse -Filter '*.cs' | Where-Object {$_.FullName -notmatch '\\(Plugin|Updates|obj|bin)\\'} | ForEach-Object FullName)
$argsList+=@(Get-ChildItem (Join-Path $repo 'Shared') -Recurse -Filter '*.cs' | Where-Object {$_.FullName -notmatch '\\Tools\\'} | ForEach-Object FullName)
$argsList+=$source
$loadSource=Join-Path $folder 'RecoveryLoadProbe.cs'
[IO.File]::WriteAllText($loadSource,[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'RecoveryLoadProbe.cs')).Replace('BIM.AccRecoveryLoadProbe',"BIM.AccRecoveryLoad$Tag"))
$argsList+=$loadSource
$argsList+="/resource:$repo/src/BIM.Tools/Ribbon/Images/BimFederationAudit64.png,BIM.FederationAuditIcon"
& (Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe') @argsList | Out-Host
if($LASTEXITCODE -ne 0){throw 'Recovery probe compilation failed'}
Write-Output (Join-Path $folder "BIM.Recovery$Tag.dll")
