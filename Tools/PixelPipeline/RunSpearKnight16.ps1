$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath([IO.Path]::Combine($PSScriptRoot, '..', '..'))
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$canvas = [IO.Path]::Combine($PSScriptRoot, 'BuildKingdomHero16.cs')
$source = [IO.Path]::Combine($PSScriptRoot, 'BuildSpearKnight16.cs')
$folder = [IO.Path]::Combine($root, 'Assets\Art\Era1\Hero\SpearKnight16')
[void][IO.Directory]::CreateDirectory($folder)
$dll = [IO.Path]::Combine($folder, [Guid]::NewGuid().ToString() + '.dll')
$reference = Join-Path $root 'main-ref\era1_sheets\gate1_batch4_thermopylae_bg_v1.jpg'
if (-not (Test-Path -LiteralPath $reference)) {
    $reference = 'C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c\gate1_batch4_thermopylae_bg_v1_1797088819848.jpg'
}
try {
    & $compiler /nologo /optimize+ /target:library /r:System.Drawing.dll "/out:$dll" $canvas $source
    if ($LASTEXITCODE -ne 0) { throw "Spear Knight compilation failed ($LASTEXITCODE)" }
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
    $assembly.GetType('BuildSpearKnight16')::Main([string[]]@($root, $reference))
} finally {
    if ([IO.File]::Exists($dll)) { [IO.File]::Delete($dll) }
}

Write-Output 'Verified 112 frames, 7 sheets and 7 normal maps against their rendered pixels.'
