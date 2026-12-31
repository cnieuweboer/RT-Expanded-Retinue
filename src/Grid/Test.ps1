param([string]$Managed,[string]$Dll)
$ErrorActionPreference="Stop"
$null=[Reflection.Assembly]::LoadFrom((Join-Path $Managed "UnityEngine.CoreModule.dll"))
$mod=[Reflection.Assembly]::LoadFrom((Resolve-Path $Dll).Path)
$geometry=$mod.GetType("DynamicFormationGrid.Geometry",$true)
$reserve=$geometry.GetMethod("Reserve",40)
$frame=$geometry.GetMethod("Frame",40)
$inside=$geometry.GetMethod("Inside",40)
$checks=0
function Confirm-GridTest([bool]$ok,[string]$what){
    if(!$ok){throw $what}
    $script:checks++
}
$preset=$geometry.GetMethod("Preset",40)
$shapes=@('71bb427a43932424a803f68253d57197','bb3d357f04e7e7b439ddd36c2b123877',
    '89afd2b7af61273478e0b8584ae2c60b','cdb4a0c6f7c2faf4f9bfb142ca4caee5','a38b14ca3fb0c05409c5c8e45fb5687c')
# One digit per rank, front to rear, in blueprint order above.
$ranks=@{
    7  = @('2221','1222','133','12121','322')
    12 = @('222222','12333','1344','12121212','32223')
    13 = @('2222221','12334','13432','121212121','42223')
    24 = @(('2'*12),'1234455','1345452',('12'*8),'4222222224')
    48 = @(('2'*24),'123444555555','134545454544',('12'*16),('4'+('2'*20)+'4'))
}
foreach($id in $shapes){
    foreach($n in 1,6,49){
        Confirm-GridTest ($null -eq $preset.Invoke($null,@($id,$n,[float]0.85))) "Unexpected preset override"
    }
    foreach($s in 0.4,0.85,1.7){
        foreach($n in 7..48){
            $a=$preset.Invoke($null,@($id,$n,[float]$s))
            Confirm-GridTest ($a.Length -eq $n) "Preset count $id $n"
            $seen=@{}
            $rows=@{}
            $widths=@{}
            foreach($v in $a){
                # Twice the pitch index handles half-slot offsets in centred even rows.
                $x=[math]::Round($v.x*$s*80/69)
                $y=[math]::Round($v.y*$s*40/69)
                Confirm-GridTest ([math]::Abs($x) -le 4 -and $y -le 0) "Preset width or facing $id $n"
                Confirm-GridTest ([math]::Abs($v.x*$s*80/69-$x) -lt 0.001 -and [math]::Abs($v.y*$s*40/69-$y) -lt 0.001) "Preset pitch"
                Confirm-GridTest (!$seen["$y,$x"] -and !$seen["$y,$($x-1)"] -and !$seen["$y,$($x+1)"]) "Crowded preset $id $n"
                $seen["$y,$x"]=$true
                $rows["$y"]+=$x
                $widths[[int](-$y)]++
            }
            foreach($sum in $rows.Values){Confirm-GridTest ($sum -eq 0) "Off-centre rank $id $n"}
            if($ranks.ContainsKey($n)){
                $actual=($widths.Keys | Sort-Object | ForEach-Object {$widths[$_]}) -join ''
                Confirm-GridTest ($actual -eq $ranks[$n][$shapes.IndexOf($id)]) "Rank pattern $id $n $actual"
            }
            if($id -eq $shapes[3] -or $id -eq $shapes[4]){
                foreach($row in $widths.Keys){
                    if($widths[$row] -ne 2) {continue}
                    if($id -eq $shapes[4] -and ($row -eq 0 -or $row -eq $widths.Count-1)){continue}
                    $half=if($id -eq $shapes[3]){2}else{[math]::Min(4,[int]$widths[0])}
                    Confirm-GridTest ($seen["$(-$row),$half"] -and $seen["$(-$row),$(-$half)"]) "Diamond or perimeter gap $n $row"
                }
            }
        }
    }
}
Confirm-GridTest ($null -eq $preset.Invoke($null,@('other',24,[float]0.85))) "Unknown preset"
"Verified five preset shapes, diamond and perimeter gaps, 7-48 units and three scales."
foreach($s in 0.4,1,1.7){
    [UnityEngine.Vector2[]]$src=@([UnityEngine.Vector2]::new(0,0),[UnityEngine.Vector2]::new(-1.11,0.135),[UnityEngine.Vector2]::new(2,-3))
    $prev=$src
    $width=0
    foreach($n in 6,7,12,16,20,24,32,48,64,100,256){
        $a=$reserve.Invoke($null,@($src,$n,[float]$s))
        Confirm-GridTest ($a.Length -eq $n) "Length"
        [UnityEngine.Vector2[]]$points=foreach($v in $a){[UnityEngine.Vector2]::new($v.x*$s*40,$v.y*$s*40)}
        $bounds=$frame.Invoke($null,(,$points))
        Confirm-GridTest ($bounds.width -ge $width) "Shrinking board"
        $width=$bounds.width
        $seen=@{}
        for($i=0;$i -lt $n;$i++){
            $v=$a[$i]
            if($i -lt $prev.Length){ Confirm-GridTest ($prev[$i].Equals($v)) "Existing offset changed" }
            $key="$($v.x),$($v.y)"
            Confirm-GridTest (!$seen.ContainsKey($key)) "Duplicate"
            $seen[$key]=$true
            $p=$points[$i]
            Confirm-GridTest ($bounds.Contains($p)) "Outside frame"
            Confirm-GridTest ($inside.Invoke($null,@($bounds,$p))) "Insufficient portrait margin"
        }
        $prev=$a
    }
}


$compact=$geometry.GetMethod("Compact",56)
$edited=$geometry.GetMethod("Edited",40)
foreach($n in 1,2,5,6,7,8,12,17,24,47,48,49,72,96,257){
    foreach($tanks in 1,2){
        if($n -lt $tanks){continue}
        $others=$n-$tanks
        foreach($mid in (@(0,[int]($others/2),$others) | Sort-Object -Unique)){
            foreach($pitch in 0.75,1,1.8){
                $a=[UnityEngine.Vector2[]]::new($n)
                for($i=0;$i -lt $n;$i++){
                    if($i -lt $tanks){ $a[$i]=[UnityEngine.Vector2]::new(0,-$i); continue }
                    $front=$i -lt ($mid+$tanks)
                    $j=if($front){$i-$tanks}else{$i-$tanks-$mid}
                    $size=if($front){$mid}else{$others-$mid}
                    $y=if($front -or !$mid){-2}else{-3}
                    $a[$i]=[UnityEngine.Vector2]::new(($j-($size-1)/2)*$pitch,$y)
                }
                $old=$a.Clone()
                $changed=$compact.Invoke($null,@($a,[float]$pitch,[float]1))
                if($n -le 6){Confirm-GridTest (!$changed) "Small Auto touched"}
                $columns=[Math]::Max(4,[int][Math]::Ceiling([Math]::Sqrt($n*[Math]::Max(0.6,[Math]::Min(1.6,1/$pitch)))))
                $rows=@{}
                $seen=@{}
                for($i=0;$i -lt $n;$i++){
                    $v=$a[$i]
                    if($n -le 6 -or $i -lt $tanks){Confirm-GridTest ($old[$i].Equals($v)) "Tank or small party changed"}
                    if($i -gt 0){Confirm-GridTest ($v.y -le $a[$i-1].y) "Inverted role order"}
                    if($i -eq ($mid+$tanks) -and $mid){Confirm-GridTest ($v.y -lt $a[$i-1].y) "Role lines merged"}
                    $k="$($v.x)/$($v.y)"
                    Confirm-GridTest (!$seen.ContainsKey($k)) "Duplicate Auto position"
                    $seen[$k]=$true
                    $row=[int]$v.y
                    $rows[$row]++
                    if($n -gt 6){Confirm-GridTest ($rows[$row] -le $columns) "Auto too wide n=$n tanks=$tanks mid=$mid pitch=$pitch row=$row i=$i cols=$columns"}
                }
            }
        }
    }
}
# Retain the saved tail when shrinking or extending a formation.
$src=[UnityEngine.Vector2[]]::new(77)
$src[0]=[UnityEngine.Vector2]::new(1,-1)
$src[1]=[UnityEngine.Vector2]::new(0,0)
$src[2]=[UnityEngine.Vector2]::new(3,-4)
$src[76]=[UnityEngine.Vector2]::new(0,1234.125)
$short=$reserve.Invoke($null,@($src,3,[float]2))
Confirm-GridTest ([Object]::ReferenceEquals($short,$src)) "Absent tail truncated"
$long=$reserve.Invoke($null,@($src,310,[float]2))
for($i=0;$i -lt $src.Length;$i++){Confirm-GridTest ($long[$i].Equals($src[$i])) "Long save changed"}
foreach($edit in $true,$false){
    foreach($same in $true,$false){
        foreach($move in $true,$false){
            $end=if($move){$src[1]}else{$src[76]}
            $current=if($same){2}else{3}
            $result=$edited.Invoke($null,@($src[76],$end,$edit,2,$current))
            Confirm-GridTest ($result -eq ($edit -and $same -and $move)) "Unexpected write decision"
        }
    }
}



$fit=$geometry.GetMethod('FitBoard',40)
foreach($n in 7,12,48,96,257){
    $points=$reserve.Invoke($null,@([UnityEngine.Vector2[]]::new(0),$n,[float]1))
    for($i=0;$i -lt $n;$i++){
        $points[$i]=[UnityEngine.Vector2]::new($points[$i].x*40,$points[$i].y*40)
    }
    $points[0]=[UnityEngine.Vector2]::new(-312.2,412.1)
    $r=$frame.Invoke($null,(,$points))
    $r.y+=138
    foreach($size in @([UnityEngine.Vector2]::new(380,425),[UnityEngine.Vector2]::new(700,300))){
        $args2=[object[]]@($r,$size,[UnityEngine.Vector2]::new(0,0))
        $z=$fit.Invoke($null,$args2)
        $shift=$args2[2]
        foreach($v in $points){
            $x=$v.x*$z+$shift.x
            $y=($v.y+138)*$z+$shift.y
            Confirm-GridTest (([Math]::Abs($x)+35*$z -lt $size.x/2) -and ([Math]::Abs($y)+35*$z -lt $size.y/2)) "Controller token clipped"
        }
    }
}


# Approximate the 13-portrait screenshot in board units (12 vertical grid steps
# between the outer centres, plus the two half-portraits).
$fitPortraits=$geometry.GetMethod('FitPortraits',40)
$area=[UnityEngine.Vector2]::new(900,632)
$low=[UnityEngine.Vector2]::new(-127,-310)
$high=[UnityEngine.Vector2]::new(127,34)
$z=$fitPortraits.Invoke($null,@($low,$high,$area,[float]0.895))
Confirm-GridTest ([Math]::Abs($z*344-531) -lt 1) 'Compact formation fit'
$wide=$fitPortraits.Invoke($null,@($low,[UnityEngine.Vector2]::new(713,34),$area,[float]0.5))
Confirm-GridTest ([Math]::Abs($wide*840-756) -lt 1) 'Wide formation fit'
$far=$fitPortraits.Invoke($null,@([UnityEngine.Vector2]::new(373,90),[UnityEngine.Vector2]::new(627,434),$area,[float]0.4))
Confirm-GridTest ([Math]::Abs($far-$z) -lt .001) 'Fit changed with board size or position'
Confirm-GridTest ($fitPortraits.Invoke($null,@($low,$low,$area,[float]0.5)) -eq .5) 'Empty bounds fallback'

# Check cropping, tile seams and the native snap lattice after zoom and pan.
$strip=$geometry.GetMethod('GuideStrip',40)
foreach($zoom in 0.35,0.895,1,1.54,2){
    $pitch=[float](23*$zoom)
    foreach($origin in -561.25,0,124.75,762){
        $edge=-450
        foreach($i in -40..40){
            $a=[object[]]@($i,[float]$origin,$pitch,[float]-450,[float]450,[float]0,[float]0,[float]0)
            $left=$strip.Invoke($null,$a)
            $right=$a[5]
            if($right -le $left){continue}
            Confirm-GridTest ([Math]::Abs($edge-$left) -lt 0.001) 'Gap between guide strips'
            Confirm-GridTest ($a[6] -ge 0.25 -and $a[7] -le 0.75) 'Guide sampled frame artwork'
            $edge=$right
            for($k=[int][Math]::Ceiling(($left-$origin)/$pitch); $origin+$k*$pitch -lt $right; $k++){
                $u=$a[6]+($a[7]-$a[6])*($origin+$k*$pitch-$left)/($right-$left)
                $tick=($u-0.5)*2048/111
                Confirm-GridTest ([Math]::Abs($tick-[Math]::Round($tick)) -lt 0.001) 'Guide missed snap point'
                if($k -eq 0){Confirm-GridTest ([Math]::Abs($tick) -lt 0.001) 'Grid origin shifted'}
            }
        }
        Confirm-GridTest ($edge -eq 450) 'Grid did not fill viewport'
    }
}

# Round-trip the actual assembly's identity codec and world-space solver.
$bookType=$mod.GetType("DynamicFormationGrid.Book",$true)
$rosterType=$mod.GetType("DynamicFormationGrid.Roster",$true)
$ctor=$rosterType.GetConstructors(52)[0]
$resolve=$rosterType.GetMethod("Resolve",52)
$world=$rosterType.GetField("world",52)
$slot=$rosterType.GetField("slot",52)
$encode=$bookType.GetMethod("Encode",52)
$decode=$bookType.GetMethod("Decode",56)
function New-TestRoster($book,[string[]]$ids){
    return $ctor.Invoke([object[]]@($book,$ids))
}
# Generated with the 0.4.0 DLL. Includes both non-default legacy modes.
$legacy='AQQAAAAFZmlyc3QAAAAAAAAAAAAABmFic2VudAEFZmlyc3QAAAAAAAAAAAV0aGlyZAIFZmlyc3QAADhAzczcvwRsYXN0AAAAAAAAAAAAAA=='
$book=$decode.Invoke($null,@($legacy))
$raw=[UnityEngine.Vector2[]]@([UnityEngine.Vector2]::new(0,0),[UnityEngine.Vector2]::new(4.5,-2.1),[UnityEngine.Vector2]::new(2.125,-3.75),[UnityEngine.Vector2]::new(7,4),[UnityEngine.Vector2]::new(-8,7))
$r=New-TestRoster $book @('last','third','first')
$resolve.Invoke($r,@($raw,[float]1))
Confirm-GridTest (($slot.GetValue($r) -join ',') -eq '3,2,0') 'Legacy slots changed'
Confirm-GridTest ($world.GetValue($r)[1].x -eq 2.125 -and $world.GetValue($r)[1].y -eq -3.75) 'Legacy coordinate changed'
$start=$encode.Invoke($book,$null)
$book2=$decode.Invoke($null,@($start))
$away=New-TestRoster $book2 @('third','new')
Confirm-GridTest ($slot.GetValue($away)[1] -eq 4) 'New member took absent slot'
$raw[$slot.GetValue($away)[0]]=[UnityEngine.Vector2]::new(1.25,9)
$again=New-TestRoster ($decode.Invoke($null,@($encode.Invoke($book2,$null)))) @('new','last','third','absent','first')
$resolve.Invoke($again,@($raw,[float]1))
Confirm-GridTest (($slot.GetValue($again) -join ',') -eq '4,3,2,1,0') 'Roster reorder'
Confirm-GridTest ($world.GetValue($again)[3].x -eq 4.5 -and $world.GetValue($again)[2].x -eq 1.25) 'Edit or absent slot lost'
Confirm-GridTest ($start -ceq $encode.Invoke($book,$null)) 'Cross-save contamination'
foreach($invalid in 'invalid-data',$legacy.Substring(0,$legacy.Length-8)){
    $bad=$false
    try { $null=$decode.Invoke($null,@($invalid)) } catch { $bad=$true }
    Confirm-GridTest $bad 'Damaged data accepted'
}
foreach($n in 6,7,48,100,257){
    $bookN=[Activator]::CreateInstance($bookType,$true)
    $idsN=[string[]](0..($n-1) | ForEach-Object {"unit-$_"})
    $roster=New-TestRoster $bookN $idsN
    $rawN=$reserve.Invoke($null,@([UnityEngine.Vector2[]]::new(0),$n,[float]1.7))
    $resolve.Invoke($roster,@($rawN,[float]1.7))
    $seen=@{}
    foreach($point in $world.GetValue($roster)){
        $k='{0:F3}/{1:F3}' -f $point.x,$point.y
        Confirm-GridTest (!$seen.ContainsKey($k)) "Slot overlap $n"
        $seen[$k]=$true
    }
    $bookN=$decode.Invoke($null,@($encode.Invoke($bookN,$null)))
    [Array]::Reverse($idsN)
    $reverse=New-TestRoster $bookN $idsN
    for($i=0;$i -lt $n;$i++){
        Confirm-GridTest ($slot.GetValue($reverse)[$i] -eq ($n-1-$i)) "Save reload $n"
    }
}
"Passed $checks checks on compiled DLL"
