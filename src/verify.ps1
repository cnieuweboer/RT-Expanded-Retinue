param([Parameter(Mandatory=$true)][string]$Game,[string]$Cecil)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game 'WH40KRT_Data\Managed'
$sdk=dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]') {throw 'Install a .NET SDK'}
$csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$test=Join-Path $PSScriptRoot '..\test'
$pkg=Join-Path $PSScriptRoot '..\package\ExpandedRetinue'
New-Item -ItemType Directory -Force $test | Out-Null
# Stub the settings and logging API for tests outside Unity.
# Never put this stub in the game or in the distribution package.
'namespace UnityModManagerNet { public class UnityModManager { public class ModEntry { public class ModLogger { public void Log(string text){} public int Errors; public void Error(string text){Errors++;} } public ModLogger Logger=new ModLogger(); } public class ModSettings { public virtual void Save(ModEntry entry){} } } }' | Set-Content "$test\Stub.cs"
Push-Location $managed
try {
    dotnet $csc -nologo -noconfig -nostdlib -r:mscorlib.dll -target:library "-out:$test\UnityModManager.dll" "$test\Stub.cs"
    if($LASTEXITCODE) {throw 'Test stub compilation failed'}
    dotnet $csc -nologo -noconfig -nostdlib -r:mscorlib.dll -r:System.dll -r:System.Core.dll -r:System.Xml.dll -r:netstandard.dll -r:0Harmony.dll -r:Code.dll -r:Kingmaker.Blueprints.Base.dll -r:RogueTrader.GameCore.dll -r:Owlcat.Runtime.Core.dll -r:StateHasher.dll -r:ContextData.dll -r:Kingmaker.PubSubSystem.Core.Interfaces.dll -r:UnityEngine.CoreModule.dll "-out:$test\Verify.exe" "$PSScriptRoot\Verify.cs" "$PSScriptRoot\IsolationTests.cs" "$PSScriptRoot\PetLinkTests.cs"
    if($LASTEXITCODE) {throw 'Test compilation failed'}
    dotnet $csc -nologo -noconfig -nostdlib -r:mscorlib.dll -r:System.dll -r:System.Core.dll "-out:$test\MastiffTests.exe" "$PSScriptRoot\Mastiffs.cs" "$PSScriptRoot\MastiffTests.cs"
    if($LASTEXITCODE) {throw 'Mastiff test compilation failed'}
    dotnet $csc -nologo -noconfig -nostdlib -r:mscorlib.dll -r:System.dll -r:System.Core.dll -r:netstandard.dll -r:0Harmony.dll "-out:$test\BanterTests.exe" "$PSScriptRoot\Banters.cs" "$PSScriptRoot\BanterLists.cs" "$PSScriptRoot\BanterTests.cs"
    if($LASTEXITCODE) {throw 'Banter test compilation failed'}
} finally {Pop-Location}
& "$test\MastiffTests.exe"
if($LASTEXITCODE) {throw 'Mastiff tests failed'}
& "$test\BanterTests.exe" $managed
if($LASTEXITCODE) {throw 'Banter tests failed'}
& "$test\Verify.exe" $managed $test $pkg
if($LASTEXITCODE) {throw 'Verification failed'}
$dll=Join-Path $pkg 'ExpandedRetinue.dll'
foreach($check in 'Test','SettingsTest'){
    & pwsh -NoProfile -File "$PSScriptRoot/Grid/$check.ps1" -Managed $managed -Dll $dll
    if($LASTEXITCODE){throw "Formation $check failed"}
}
if($Cecil){
    & pwsh -NoProfile -File "$PSScriptRoot/Grid/Verify.ps1" -Managed $managed -Dll $dll -Cecil $Cecil
    if($LASTEXITCODE){throw 'Formation hook verification failed'}
}
