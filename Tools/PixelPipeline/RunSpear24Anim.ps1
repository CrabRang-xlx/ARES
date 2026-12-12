$ErrorActionPreference = 'Stop'
$root = "C:\Users\Administrator\.gemini\antigravity\scratch\EpochOfWar"
$art  = "C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c"
$src  = Get-Content "$root\Tools\PixelPipeline\BuildSpear24Anim.cs" -Raw -Encoding UTF8
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing, PresentationCore, WindowsBase, System.Xaml
$quads = @(
  "$art\anim_spear24_q1_f01_04_1797071203095.jpg",
  "$art\anim_spear24_q2_f05_08_final_1797071212739.jpg",
  "$art\anim_spear24_q3_f09_12_final_1797071204059.jpg",
  "$art\anim_spear24_q4_f13_16_1797071165794.jpg",
  "$art\anim_spear24_q5_f17_20_1797071155425.jpg",
  "$art\anim_spear24_q6_f21_24_1797071199302.jpg"
)
[Spear24AnimPipeline]::Run(
  $quads,
  $root,
  "$art\gate1_spear_24f_sheet_review.png",
  "$art\gate1_spear_24f_studio.gif",
  "$art\gate1_spear_24f_ingame.gif"
)
Get-Item "$art\gate1_spear_24f_*" | Select-Object Name, Length