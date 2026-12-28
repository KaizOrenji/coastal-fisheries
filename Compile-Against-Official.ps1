param([Parameter(Mandatory)][string]$ReferenceDirectory,[switch]$Emit)
$ErrorActionPreference='Stop'
$names=@('Meitou.Core','Meitou.Data','Meitou.Simulation','MeitouClient','0Harmony')
$refs=[System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
foreach($p in ([AppContext]::GetData('TRUSTED_PLATFORM_ASSEMBLIES') -split ';'|Sort-Object -Unique)){if(Test-Path -LiteralPath $p){$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($p))}}
$hashes=[ordered]@{}
foreach($name in $names){$f=Join-Path $ReferenceDirectory ($name+'.dll');$hashes[$name]=(Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash;$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($f))}
$trees=[System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
$trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText('global using System; global using System.IO; global using System.Linq; global using System.Collections.Generic; global using System.Threading;'))
foreach($f in (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name)){$trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($f.FullName),$null,$f.Name))}
$opts=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithNullableContextOptions([Microsoft.CodeAnalysis.NullableContextOptions]::Enable).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release).WithDeterministic($true)
$comp=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('CoastalFisheries',$trees,$refs,$opts)
$mem=[IO.MemoryStream]::new()
try{$res=$comp.Emit($mem);$res.Diagnostics|Where-Object Severity -NE Hidden|ForEach-Object {$_.ToString()};Write-Output "Success=$($res.Success), PE bytes=$($mem.Length)";if($res.Success -and $Emit){[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'CoastalFisheries.dll'),$mem.ToArray())}}finally{$mem.Dispose()}
foreach($name in $names){if((Get-FileHash -LiteralPath (Join-Path $ReferenceDirectory ($name+'.dll')) -Algorithm SHA256).Hash -ne $hashes[$name]){throw 'Reference changed'}}
if([AppDomain]::CurrentDomain.GetAssemblies()|Where-Object {$_.GetName().Name -in $names}){throw 'Engine assembly unexpectedly loaded'}
if(-not $res.Success){exit 1}

