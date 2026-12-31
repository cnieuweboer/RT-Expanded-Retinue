param([Parameter(Mandatory=$true)][string]$Game,
 [string]$UMM="$env:USERPROFILE\AppData\LocalLow\Owlcat Games\Warhammer 40000 Rogue Trader\UnityModManager")
$ErrorActionPreference='Stop'
$managed=Join-Path $Game 'WH40KRT_Data\Managed'
$sdk=dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]') {throw 'Install a .NET SDK'}
$csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$out=Join-Path $PSScriptRoot '..\package\ExpandedRetinue'
New-Item -ItemType Directory -Force $out | Out-Null
$refs= 'Kingmaker.Enums','mscorlib','System','System.Core','System.Xml','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.IMGUIModule','Code','0Harmony','Owlcat.Runtime.UI','Owlcat.Runtime.Core','UniRx','RogueTrader.GameCore','AstarPathfindingProject','Kingmaker.Blueprints.Base','Kingmaker.PubSubSystem.Core.Interfaces','Owlcat.Runtime.UniRx','UnityEngine.TextRenderingModule','UnityEngine.UI','StateHasher','CountingGuard','Kingmaker.UnitLogic.Enums','ContextData','Unity.TextMeshPro','UnityEngine.UIModule','UnityEngine.InputLegacyModule','Rewired_Core' | ForEach-Object {"-r:$managed\$_.dll"}
$refs=$refs | ForEach-Object { $_.Replace("$managed\","") }
$grid=Get-ChildItem "$PSScriptRoot/Grid/*.cs" | Sort-Object Name | Select-Object -ExpandProperty FullName
Push-Location $managed
try {
dotnet $csc -nologo -noconfig -nostdlib -optimize+ -deterministic -target:library "-out:$out\ExpandedRetinue.dll" @refs "-r:$UMM\UnityModManager.dll" "$PSScriptRoot\Main.cs" "$PSScriptRoot\Scenes.cs" "$PSScriptRoot\Lacerax.cs" @grid "$PSScriptRoot\Combat.cs" "$PSScriptRoot\Mastiffs.cs" "$PSScriptRoot\BirdTraversal.cs" "$PSScriptRoot\Ascent.cs" "$PSScriptRoot\PetTeleport.cs" "$PSScriptRoot\Recruitment.cs" "$PSScriptRoot\Portraits.cs" "$PSScriptRoot\KeyboardDiagnostics.cs" "$PSScriptRoot\ControllerPortraits.cs" "$PSScriptRoot\ControllerSelector.cs" "$PSScriptRoot\Banters.cs" "$PSScriptRoot\BanterLists.cs"
} finally { Pop-Location }
if ($LASTEXITCODE) {throw 'Compilation failed'}
Copy-Item "$PSScriptRoot\Info.json","$PSScriptRoot\README.md","$PSScriptRoot\README.txt","$PSScriptRoot\COMPATIBILITY.md" -Destination $out
