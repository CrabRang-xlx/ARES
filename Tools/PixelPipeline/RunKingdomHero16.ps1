$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath([IO.Path]::Combine($PSScriptRoot, '..', '..'))
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = [IO.Path]::Combine($PSScriptRoot, 'BuildKingdomHero16.cs')
$folder = [IO.Path]::Combine($root, 'Assets\Art\Era1\Hero\Kingdom16')
[void][IO.Directory]::CreateDirectory($folder)
$dll = [IO.Path]::Combine($folder, [Guid]::NewGuid().ToString() + '.dll')
try {
    & $compiler /nologo /optimize+ /target:library /r:System.Drawing.dll "/out:$dll" $source
    if ($LASTEXITCODE -ne 0) { throw "Kingdom hero compilation failed ($LASTEXITCODE)" }
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
    $assembly.GetType('BuildKingdomHero16')::Main([string[]]@($root))
} finally {
    if ([IO.File]::Exists($dll)) { [IO.File]::Delete($dll) }
}

Write-Output 'Verified 112 frames, 7 sheets and 7 normal maps against their rendered pixels.'
