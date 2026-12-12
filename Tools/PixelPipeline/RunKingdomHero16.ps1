$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath([IO.Path]::Combine($PSScriptRoot, '..', '..'))
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = [IO.Path]::Combine($PSScriptRoot, 'BuildKingdomHero16.cs')
$dll = [IO.Path]::Combine($PSScriptRoot, "BuildKingdomHero16.$PID.dll")
try {
    & $compiler /nologo /optimize+ /target:library /r:System.Drawing.dll "/out:$dll" $source
    if ($LASTEXITCODE -ne 0) { throw "Kingdom hero compilation failed ($LASTEXITCODE)" }
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
    $assembly.GetType('BuildKingdomHero16')::Main([string[]]@($root))
} finally {
    if ([IO.File]::Exists($dll)) { [IO.File]::Delete($dll) }
}

Add-Type -AssemblyName System.Drawing
function Test-KingdomArtFile([string]$relative, [int]$width, [int]$height, [int]$frames = 1) {
    $path = [IO.Path]::Combine($root, $relative)
    if (!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -le 0) {
        throw "Missing or empty image $path"
    }
    $image = [Drawing.Image]::FromFile($path)
    try {
        if ($image.Width -ne $width -or $image.Height -ne $height) { throw "Incorrect size $path" }
        if ($frames -gt 1) {
            $time = [Drawing.Imaging.FrameDimension]::Time
            if ($image.GetFrameCount($time) -ne $frames) { throw "Incorrect GIF frame count $path" }
            $delays = $image.GetPropertyItem(0x5100).Value
            for ($i = 0; $i -lt $frames; $i++) {
                if ([BitConverter]::ToInt32($delays, $i * 4) -ne 6) { throw "Incorrect frame delay $path" }
            }
        }
    } finally {
        $image.Dispose()
    }
}
$folder = 'Assets\Art\Era1\Hero\Kingdom16'
foreach ($clip in 'Idle','Run','Slash') {
    $tag = $clip + '_16f'
    foreach ($suffix in '_Sheet.png','_Sheet_NormalMap.png') {
        Test-KingdomArtFile "$folder\CHAR_Hero_E1_Kingdom_$tag$suffix" 576 384
    }
    for ($i = 1; $i -le 16; $i++) {
        Test-KingdomArtFile ("$folder\$tag\F{0:D2}.png" -f $i) 144 96
    }
}
Test-KingdomArtFile 'Docs\kingdom_hero16_sheet_audit_v1.png' 1304 2796
Test-KingdomArtFile 'Docs\kingdom_hero16_studio_v1.gif' 576 384 48
Test-KingdomArtFile 'Docs\kingdom_hero16_ingame_v1.gif' 1280 720 48
Write-Output 'Verified 48 individual frames, 3 sheets, 3 normal maps, 1 audit and 2 animated GIFs.'
