$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath([IO.Path]::Combine($PSScriptRoot, '..', '..'))
$source = [IO.File]::ReadAllText([IO.Path]::Combine($PSScriptRoot, 'BuildRun12Gpt63.cs'))
Add-Type -TypeDefinition $source -ReferencedAssemblies System.Drawing
[BuildRun12Gpt63]::Run([IO.Path]::Combine($root, 'Assets\Art\Era1\Hero\Anim'))
