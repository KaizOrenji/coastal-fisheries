$ErrorActionPreference='Stop'
Add-Type -Path (Join-Path $PSScriptRoot 'FisheryLedger.cs')
$gears=@([CoastalFisheries.Gear]::Rod,[CoastalFisheries.Gear]::Net,[CoastalFisheries.Gear]::Pot)
function Simulate([string]$name,$workers) {
    $l=[CoastalFisheries.FisheryLedger]::new()
    $jobs = @($workers | ForEach-Object { @{gear=$_.gear;cell=$_.cell;due=$null;fish=@(0,0,0);hours=0.0;starts=0} })
    $total=@(0,0,0)
    # 72 hours, quarter-hour deterministic cadence, instant manual retry/collection,
    # no walking or rest, full inventory space. Absolute upper-bound-style fixture, not real-game throughput.
    for($tick=0;$tick -lt 288;$tick++){
        [double]$now=$tick/4
        $day=[int][Math]::Floor($now/24)
        foreach($j in $jobs){
            if($null-ne$j.due -and $now-ge$j.due){
                $n=$l.Available($j.cell,$now,$j.gear)
                for($i=0;$i-lt$n;$i++){
                    if(-not$l.Take($j.cell,$now,$j.gear)){throw 'unexpected ledger refusal after available'}
                    $j.fish[$day]++;$total[$day]++
                }
                $j.due=$null
            }
        }
        foreach($j in $jobs){
            if($null-eq$j.due -and $l.Available($j.cell,$now,$j.gear)-gt0){
                $d=[CoastalFisheries.FisheryLedger]::Duration($j.gear)
                $j.due=$now+$d;$j.hours+=$d;$j.starts++
            }
        }
        if($total[$day]-gt[CoastalFisheries.FisheryLedger]::DayCap){throw 'global cap broken'}
    }
    $fish=[int](($total | Measure-Object -Sum).Sum)
    [pscustomobject]@{scenario=$name;day1=$total[0];day2=$total[1];day3=$total[2];totalFish=$fish;neutralSaleCats=180*$fish;workers=@($jobs|ForEach-Object {[pscustomobject]@{gear=$_.gear.ToString();fish=($_.fish|Measure-Object -Sum).Sum;starts=$_.starts;scheduledHours=$_.hours}})}
}
$cell=[CoastalFisheries.Cell]::At(0,0)
$results=@()
foreach($g in $gears){$results+=Simulate "single_fixed_$g" @(@{gear=$g;cell=$cell})}
$results+=Simulate 'three_workers_shared_cell' @($gears|ForEach-Object {@{gear=$_;cell=$cell}})
$results+=Simulate 'three_workers_separate_cells' @(0..2|ForEach-Object {@{gear=$gears[$_];cell=[CoastalFisheries.Cell]::At($_*401,0)}})
$results|ConvertTo-Json -Depth 6

