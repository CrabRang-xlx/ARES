$ErrorActionPreference = 'Stop'
$root = "C:\Users\Administrator\.gemini\antigravity\scratch\EpochOfWar"
$concept = "C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c\batch1_hero_roman_concept_1797018183919.jpg"
$reviewOut = "C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c\gate1_batch1_review_sheet.png"
$src = Get-Content "$root\Tools\PixelPipeline\BuildBatch1.cs" -Raw -Encoding UTF8
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing
[Batch1PixelPipeline]::Run($concept, $root, $reviewOut)
Write-Output "Batch 1 pipeline finished cleanly!"
Get-ChildItem "$root\Assets\Art\Era1\Hero","$root\Assets\Art\Era1\Weapons","$root\Assets\Art\Era1\VFX" -Name