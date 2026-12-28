$ErrorActionPreference='Stop'
Add-Type -Path (Join-Path $PSScriptRoot 'FisheryLedger.cs')
function Assert($cond,[string]$name){if(-not $cond){throw "FAILED $name"};$script:n++; "PASS $name"}
$n=0
$g=[CoastalFisheries.Gear]::Rod
$net=[CoastalFisheries.Gear]::Net
$pot=[CoastalFisheries.Gear]::Pot
$l=[CoastalFisheries.FisheryLedger]::new()
$a=[CoastalFisheries.Cell]::At(0,0)
$b=[CoastalFisheries.Cell]::At(401,0)
$c=[CoastalFisheries.Cell]::At(-1,-1)
Assert ($c.X -eq -1 -and $c.Z -eq -1) 'negative cell coordinates'
Assert ([CoastalFisheries.FisheryLedger]::Duration($g) -eq 1.5) 'rod duration'
Assert ([CoastalFisheries.FisheryLedger]::Duration($net) -eq 2.5) 'net duration'
Assert ([CoastalFisheries.FisheryLedger]::Duration($pot) -eq 6) 'pot duration'
Assert ($l.Available($a,0,$net) -eq 2) 'net limit'
Assert ($l.Available($a,0,$pot) -eq 1) 'pot limit'
1..5|ForEach-Object{Assert ($l.Take($a,0,$g)) "stock catch $_"}
Assert (-not $l.Take($a,0,$g)) 'depleted bank'
Assert ($l.Available($a,4,$g) -eq 0) 'slow regeneration'
Assert ($l.Available($a,5,$g) -eq 1) 'one fish regenerates after 5h'
Assert ($l.Available($a,4,$g) -eq 0) 'same day rollback blocked'
1..5|ForEach-Object{Assert ($l.Take($b,5,$g)) "second bank catch $_"}
Assert (-not $l.Take($c,23,$g)) 'daily quota across banks'
Assert ($l.Available($c,24,$net) -eq 2) 'day transition'
Assert ($l.Available($a,23,$g) -eq 0) 'clock rollback blocked'
Assert ($l.Available($a,[double]::NaN,$g) -eq 0) 'invalid game clock rejected'
Assert ($l.Stock($a,1000) -eq 5) 'regeneration clamps'
$mem=[IO.MemoryStream]::new();$w=[IO.BinaryWriter]::new($mem,[Text.Encoding]::UTF8,$true)
$l.Write($w);$w.Flush();$m=$mem.ToArray();$mem.Position=0
$r=[IO.BinaryReader]::new($mem);$l2=[CoastalFisheries.FisheryLedger]::Read($r)
Assert ($l2.Stock($a,24) -eq $l.Stock($a,24)) 'save load stock preserved'
Assert ($l2.Available($c,23,$g) -eq 0) 'save load day preserved'
$mem2=[IO.MemoryStream]::new();$w2=[IO.BinaryWriter]::new($mem2);$l2.Write($w2);$w2.Flush()
Assert ([Convert]::ToHexString($m) -eq [Convert]::ToHexString($mem2.ToArray())) 'deterministic roundtrip'
$invalid=[IO.MemoryStream]::new();$iw=[IO.BinaryWriter]::new($invalid);$iw.Write([long]0);$iw.Write([int]99);$iw.Write([int]0);$iw.Flush();$invalid.Position=0
$ok=$false;try{[CoastalFisheries.FisheryLedger]::Read([IO.BinaryReader]::new($invalid))|Out-Null}catch{$ok=$true}
Assert $ok 'malformed save rejected'
"$n assertions passed. Pure ledger only; no engine load."

