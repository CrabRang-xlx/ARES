$ErrorActionPreference = 'Stop'
$root = "C:\Users\Administrator\.gemini\antigravity\scratch\EpochOfWar"
$art  = "C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c"
$src  = Get-Content "$root\Tools\PixelPipeline\BuildSpear30Anim.cs" -Raw -Encoding UTF8
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing, PresentationCore, WindowsBase, System.Xaml
$quads7 = @(
  "$art\anim_spear30_s1_f01_04_1797072079556.jpg",
  "$art\anim_spear30_s2_f05_08_final_1797072083220.jpg",
  "$art\anim_spear30_s3_f09_12_1797072075586.jpg",
  "$art\anim_spear30_s4_f13_16_v3_1797072068476.jpg",
  "$art\anim_spear30_s5_f17_20_1797072224726.jpg",
  "$art\anim_spear30_s6_f21_24_1797072221769.jpg",
  "$art\anim_spear30_s7_f25_28_1797072205347.jpg"
)
[Spear30AnimPipeline]::Run(
  $quads7,
  "$art\anim_spear30_s8_f29_30_1797072217275.jpg",
  "$art\anim_spear30_s8_f29_30_1797072238619.jpg",
  $root,
  "$art\gate1_spear_30f_sheet_review.png",
  "$art\gate1_spear_30f_studio.gif",
  "$art\gate1_spear_30f_ingame.gif"
)
Add-Type -AssemblyName System.Drawing
foreach ($name in @("gate1_spear_30f_studio.gif", "gate1_spear_30f_ingame.gif")) {
  $p = "$art\$name"
  $bytes = [System.IO.File]::ReadAllBytes($p)
  $txt = [System.Text.Encoding]::ASCII.GetString($bytes, 0, [Math]::Min(1024, $bytes.Length))
  $hasLoop = $txt.Contains("NETSCAPE2.0")
  $img = [System.Drawing.Image]::FromFile($p)
  $fd = New-Object System.Drawing.Imaging.FrameDimension($img.FrameDimensionsList[0])
  $cnt = $img.GetFrameCount($fd)
  Write-Output ("$name -> " + $img.Width + "x" + $img.Height + ", frames=$cnt, infiniteLoop=$hasLoop, bytes=" + $bytes.Length)
  $img.Dispose()
}