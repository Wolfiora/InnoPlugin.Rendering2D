[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EngineRoot,
    [Parameter(Mandatory)][string]$BuildAssembly,
    [Parameter(Mandatory)][string]$EditorAssembly,
    [Parameter(Mandatory)][string]$Output,
    [string]$DotNet = 'dotnet'
)

$ErrorActionPreference = 'Stop'
$dotnetHost = (Get-Command -Name $DotNet -ErrorAction Stop).Source
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$enginePath = (Resolve-Path -LiteralPath $EngineRoot).Path
$compilerPath = (Resolve-Path -LiteralPath $BuildAssembly).Path
$editorPath = (Resolve-Path -LiteralPath $EditorAssembly).Path
$outputPath = [IO.Path]::GetFullPath($Output)
$scriptsPath = Join-Path $outputPath 'scripts'
$engineAssemblies = Split-Path -Parent $compilerPath
$tests = Join-Path $projectRoot 'Tests/Inno.Plugin.Rendering2D.Tests/Inno.Plugin.Rendering2D.Tests.csproj'

$validationProject = Join-Path $outputPath ("Presentation-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $validationProject | Out-Null
Copy-Item -Recurse (Join-Path $projectRoot 'Assets') (Join-Path $validationProject 'Assets')
Copy-Item (Join-Path $projectRoot 'Settings.Project.inno') $validationProject
if (Test-Path (Join-Path $projectRoot 'Plugins')) {
    Copy-Item -Recurse (Join-Path $projectRoot 'Plugins') (Join-Path $validationProject 'Plugins')
}

& $dotnetHost $editorPath $validationProject --window-visible false --smoke-frames 600
if ($LASTEXITCODE -ne 0) { throw 'Editor-host project generation failed.' }
& $dotnetHost build (Join-Path $validationProject 'Inno.Rendering2D.Editor.Presentation.csproj') `
    --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false -warnaserror
if ($LASTEXITCODE -ne 0) { throw 'Editor-host presentation compilation failed.' }

& $dotnetHost $compilerPath scripts --engine-root $enginePath `
    --project $validationProject --output $scriptsPath --ide --dotnet $dotnetHost
if ($LASTEXITCODE -ne 0) { throw 'Formal plugin script compilation failed.' }

& $dotnetHost test $tests --configuration Release --disable-build-servers `
    --artifacts-path (Join-Path $outputPath 'tests') `
    --results-directory (Join-Path $outputPath 'results') --logger 'trx;LogFileName=authoring.trx' `
    -m:1 -nr:false -p:UseSharedCompilation=false -warnaserror `
    "-p:Rendering2DEngineAssemblies=$engineAssemblies" "-p:Rendering2DScriptOutput=$scriptsPath"
if ($LASTEXITCODE -ne 0) { throw 'Plugin authoring contract tests failed.' }
