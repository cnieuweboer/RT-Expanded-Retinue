param([string]$Managed,[string]$Cecil,[string]$Dll="$PSScriptRoot/../../package/ExpandedRetinue/ExpandedRetinue.dll")
$ErrorActionPreference="Stop"
Add-Type -Path $Cecil
$game=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $Managed Code.dll))
$mod=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path $Dll).Path)
$main=$mod.MainModule.GetType('DynamicFormationGrid.Main')
$hooks=[regex]::Matches((Get-Content "$PSScriptRoot/Main.cs" -Raw),'Hook<(\w+)>\(h,"([^"]+)",([^;]+)\);')
function Confirm-Hook([string]$type,[string]$name,[string]$patches){
    $types=@($game.MainModule.Types.Where({$_.Name -eq $type}))
    if($types.Count -ne 1){throw "Missing or ambiguous $type"}
    $target=@($types[0].Methods.Where({$_.Name -eq $name}))
    if($target.Count -ne 1 -or !$target[0].HasBody){throw "Check $type.$name"}
    $target=$target[0]
    foreach($match in [regex]::Matches($patches,'nameof\((\w+)\)')){
        $patch=$match.Groups[1].Value
        $method=$main.Methods.Where({$_.Name -eq $patch})[0]
        if(!$method -or !$method.IsStatic){throw "Patch missing $patch"}
        foreach($param in $method.Parameters){
            $actual=$param.ParameterType.FullName.TrimEnd('&')
            $expected=switch -Regex ($param.Name){
                '^__state$' {'System.Boolean'}
                '^__instance$' {$types[0].FullName}
                '^__result$' {$target.ReturnType.FullName}
                '^__[0-9]+$' {$target.Parameters[[int]$param.Name.Substring(2)].ParameterType.FullName}
                '^___' {
                    $field=$param.Name.Substring(3)
                    $owner=$types[0]
                    while($owner){
                        $f=$owner.Fields.Where({$_.Name -eq $field})
                        if($f.Count){$f[0].FieldType.FullName;break}
                        $owner=$game.MainModule.GetType($owner.BaseType.FullName)
                    }
                }
            }
            if($expected -ne $actual){throw "Signature mismatch $patch $($param.Name) $actual vs $expected"}
        }
    }
}
foreach($h in $hooks){ Confirm-Hook $h.Groups[1].Value $h.Groups[2].Value $h.Groups[3].Value }
Confirm-Hook PartyAutoFormationHelper Setup 'nameof(Arrange)'
if($hooks.Count -ne 17){throw "Review hook inventory"}
"Verified $($hooks.Count+1) patch targets and argument types"

$hostEntry=$main.Methods.Where({$_.Name -eq "Install" -and $_.IsPublic -and $_.IsStatic -and $_.Parameters.Count -eq 3})
if($hostEntry.Count -ne 1){throw "Missing host entry point"}
if($mod.MainModule.GetType("DynamicFormationGrid.Standalone") -or $mod.MainModule.GetType("ExpandedRetinue.Formations")){throw "Unexpected formation implementation"}
if(!$mod.MainModule.GetType("ExpandedRetinue.Main")){throw "Missing host"}
"Verified embedded formation module"
