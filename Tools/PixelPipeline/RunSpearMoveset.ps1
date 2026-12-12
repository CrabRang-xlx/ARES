$ErrorActionPreference = 'Stop'
$root = "C:\Users\Administrator\.gemini\antigravity\scratch\EpochOfWar"
$art  = "C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c"
$src  = Get-Content "$root\Tools\PixelPipeline\BuildSpearMoveset.cs" -Raw -Encoding UTF8
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing, PresentationCore, WindowsBase, System.Xaml

[SpearMovesetPipeline]::Run(
  "$art\anim_spear30_s1_f01_04_1797072079556.jpg",
  @("$art\anim_spear_idle_a_f01_04_1797074490353.jpg",       "$art\anim_spear_idle_b_f05_08_1797074490422.jpg",       "$art\anim_spear_idle12_c_f09_12_1797078560736.jpg"),
  @("$art\anim_spear_run12_ink_a_f01_04_1797079636610.jpg", "$art\anim_spear_run12_ink_b_f05_08_1797079642802.jpg", "$art\anim_spear_run12_ink_c_f09_12_1797079672377.jpg"),
  @("$art\anim_spear_dash_a_f01_04_v3_1797074737849.jpg",   "$art\anim_spear_dash_b_f05_08_1797074698608.jpg",       "$art\anim_spear_dash12_mid_1797078563056.jpg"),
  @("$art\anim_spear_jump_a_f01_04_1797074534497.jpg",      "$art\anim_spear_jump_b_f05_08_v2_1797074694024.jpg",    "$art\anim_spear_jump12_mid_1797078574477.jpg"),
  @("$art\anim_spear_jumpatk_a_f01_04_1797074697301.jpg",   "$art\anim_spear_jumpatk_b_f05_08_1797074670517.jpg",    "$art\anim_spear_jumpatk12_mid_1797078593001.jpg"),
  $root,
  $art
)

Add-Type -AssemblyName System.Drawing
foreach ($name in @("gate1_spear_moveset_chain_ingame.gif", "gate1_spear_idle_run_dash_studio.gif", "gate1_spear_jump_plunge_studio.gif")) {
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