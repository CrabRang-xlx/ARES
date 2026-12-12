$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath([IO.Path]::Combine($PSScriptRoot, '..', '..'))
$artifactDir = 'C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c'
$refDir = [IO.Path]::Combine($root, 'main-ref', 'era1_sheets')
New-Item -ItemType Directory -Force -Path $refDir | Out-Null

$copies = @{
    'gate1_batch4_sky_and_clouds_v1_1797090154537.jpg'     = 'gate1_batch4_sky_and_clouds_v1.jpg'
    'gate1_batch4_bg3_mountains_v1_1797090384347.jpg'      = 'gate1_batch4_bg3_mountains_v1.jpg'
    'gate1_v2_bg3_seamless_mountains_1797092972055.jpg'    = 'gate1_v2_bg3_seamless_mountains.jpg'
    'gate1_v2_asymmetric_clouds_1797092829326.jpg'         = 'gate1_v2_asymmetric_clouds.jpg'
    'gate1_v2_hillside_understory_1797092795675.jpg'       = 'gate1_v2_hillside_understory.jpg'
    'gate1_batch4_living_foliage_kit_v1_1797090156220.jpg' = 'gate1_batch4_living_foliage_kit_v1.jpg'
    'gate1_batch2_thermopylae_kit_v1_1797088838558.jpg'    = 'gate1_batch2_thermopylae_kit_v1.jpg'
    'gate1_batch4_thermopylae_bg_v1_1797088819848.jpg'     = 'gate1_batch4_thermopylae_bg_v1.jpg'
}
foreach ($k in $copies.Keys) {
    $src = Join-Path $artifactDir $k
    $dst = Join-Path $refDir $copies[$k]
    if (Test-Path -LiteralPath $src) {
        Copy-Item -LiteralPath $src -Destination $dst -Force
    }
}

$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = [IO.Path]::Combine($PSScriptRoot, 'ExtractEra1ArtKits.cs')
$dll = [IO.Path]::Combine($PSScriptRoot, "ExtractEra1ArtKits.$PID.dll")
try {
    & $compiler /nologo /optimize+ /target:library /r:System.Drawing.dll "/out:$dll" $source
    if ($LASTEXITCODE -ne 0) { throw "ExtractEra1ArtKits compilation failed ($LASTEXITCODE)" }
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
    $assembly.GetType('ExtractEra1ArtKits')::Main([string[]]@($root, $artifactDir))
} finally {
    if ([IO.File]::Exists($dll)) { [IO.File]::Delete($dll) }
}
