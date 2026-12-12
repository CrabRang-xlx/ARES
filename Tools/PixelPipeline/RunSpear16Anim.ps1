$ErrorActionPreference = 'Stop'
$root = "C:\Users\Administrator\.gemini\antigravity\scratch\EpochOfWar"
$art  = "C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c"
$src  = Get-Content "$root\Tools\PixelPipeline\BuildSpear16Anim.cs" -Raw -Encoding UTF8
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing, PresentationCore, WindowsBase, System.Xaml
$quads = @(
  "$art\anim_spear16_q1_f01_04_1797070674518.jpg",
  "$art\anim_spear16_q2_f05_08_1797070700922.jpg",
  "$art\anim_spear16_q3_f09_12_1797070710343.jpg",
  "$art\anim_spear16_q4_f13_16_1797070692663.jpg"
)
[Spear16AnimPipeline]::Run(
  $quads,
  $root,
  "$art\gate1_spear_16f_sheet_review.png",
  "$art\gate1_spear_16f_studio.gif",
  "$art\gate1_spear_16f_ingame.gif"
)
Get-Item "$art\gate1_spear_16f_*" | Select-Object Name, Length