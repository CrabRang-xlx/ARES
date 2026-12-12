$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath([IO.Path]::Combine($PSScriptRoot, '..', '..'))
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$canvas = [IO.Path]::Combine($PSScriptRoot, 'BuildKingdomHero16.cs')
$source = [IO.Path]::Combine($PSScriptRoot, 'BuildEra1LivingProps16.cs')
$folder = [IO.Path]::Combine($root, 'Assets\Art\Era1\PropsAnim')
[void][IO.Directory]::CreateDirectory($folder)
$dll = [IO.Path]::Combine($folder, [Guid]::NewGuid().ToString() + '.dll')
try {
    & $compiler /nologo /optimize+ /target:library /r:System.Drawing.dll "/out:$dll" $canvas $source
    if ($LASTEXITCODE -ne 0) { throw "Living props compilation failed ($LASTEXITCODE)" }
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
    $assembly.GetType('BuildEra1LivingProps16')::Main([string[]]@($root))
} finally {
    if ([IO.File]::Exists($dll)) { [IO.File]::Delete($dll) }
}

Write-Output 'Verified 6 sheets and 6 normal maps against their rendered pixels.'
