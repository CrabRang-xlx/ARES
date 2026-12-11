$ErrorActionPreference = 'Stop'
$root = "C:\Users\Administrator\.gemini\antigravity\scratch\EpochOfWar"
$art  = "C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c"
$src  = Get-Content "$root\Tools\PixelPipeline\BuildBatch1_v2.cs" -Raw -Encoding UTF8
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing
[Batch1V2Pipeline]::Run(
  "$art\batch1_v2_hero_stances_final_1797019077825.jpg",
  "$art\batch1_v2_hero_axe_bow_v2_1797019225803.jpg",
  "$art\batch1_v2_weapons_sheet_1797019017404.jpg",
  $root,
  "$art\gate1_batch1_v2_review_sheet.png"
)
Get-ChildItem "$root\Assets\Art\Era1\Hero","$root\Assets\Art\Era1\Weapons" -Name