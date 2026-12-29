param([string]$Managed,[string]$Dll)
$ErrorActionPreference='Stop'
$context=[System.Runtime.Loader.AssemblyLoadContext]::new("DFGOffline",$true)
$null=$context.LoadFromAssemblyPath((Join-Path $Managed 'UnityEngine.SharedInternalsModule.dll'))
$json=$context.LoadFromAssemblyPath((Join-Path $Managed 'Newtonsoft.Json.dll'))
$core=$context.LoadFromAssemblyPath((Join-Path $Managed 'UnityEngine.CoreModule.dll'))
$game=$context.LoadFromAssemblyPath((Join-Path $Managed 'Code.dll'))
$mod=$context.LoadFromAssemblyPath((Resolve-Path $Dll).Path)
$settings=$game.GetType('Kingmaker.InGameSettings',$true)
$serializer=$game.GetType('Kingmaker.Settings.SettingsJsonSerializer',$true).GetField('MainThreadSerializer',56).GetValue($null)
$book=$mod.GetType('DynamicFormationGrid.Book',$true)
$map=[Activator]::CreateInstance($book,$true)
$bind=$book.GetMethod('Bind',52)
for($i=0;$i -lt 100;$i++){ $null=$bind.Invoke($map,@("unit-$i")) }
$instance=[Activator]::CreateInstance($settings,$true)
$key='DynamicFormationGrid.v1.example'
$instance.List[$key]=$book.GetMethod("Encode",52).Invoke($map,$null)
$instance.List['unrelated']='untouched'
$writer=[IO.StringWriter]::new()
$write=$serializer.GetType().GetMethod("Serialize",[type[]]@([IO.TextWriter],[object]))
$null=$write.Invoke($serializer,@($writer,$instance))
$reader=[IO.StringReader]::new($writer.ToString())
$read=$serializer.GetType().GetMethod("Deserialize",[type[]]@([IO.TextReader],[type]))
$loaded=$read.Invoke($serializer,@($reader,$settings))
$decoded=$book.GetMethod('Decode',56).Invoke($null,@($loaded.List[$key]))
if($loaded.List['unrelated'] -cne 'untouched' -or $instance.List[$key] -cne $loaded.List[$key] -or $bind.Invoke($decoded,@('unit-66')) -ne 66){throw 'Settings mismatch'}
$ctor=$mod.GetType('DynamicFormationGrid.Roster',$true).GetConstructors(52)[0]
$restored=$ctor.Invoke(@($decoded,[string[]]@('unit-2','unit-1','unit-0','new')))
if(($restored.GetType().GetField('slot',52).GetValue($restored) -join ',') -ne '2,1,0,100'){throw 'Identity slots lost'}
"Passed native settings serialization with $($json.Location)"
