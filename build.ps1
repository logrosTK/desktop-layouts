param(
    [switch] $Package,
    [string] $InnoCompiler
)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}

$sourceDir = Join-Path $PSScriptRoot 'src'
$sourceFiles = Get-ChildItem -LiteralPath $sourceDir -Filter '*.cs' -File | Select-Object -ExpandProperty FullName
$manifest = Join-Path $sourceDir 'app.manifest'
$icon = Join-Path $PSScriptRoot 'assets\desktop-layouts.ico'
$outputDir = Join-Path $PSScriptRoot 'dist\app'
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
$output = Join-Path $outputDir 'DesktopLayouts.exe'

$compilerArguments = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001',
    '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll',
    "/win32manifest:$manifest", "/win32icon:$icon", "/out:$output"
)
& $compiler @compilerArguments @sourceFiles
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE."
}
Get-Item -LiteralPath $output

if ($Package) {
    if (-not $InnoCompiler) {
        $locations = @(
            (Join-Path $PSScriptRoot '.tools\InnoSetup7\ISCC.exe')
            (Join-Path $PSScriptRoot '.tools\InnoSetup\ISCC.exe')
            foreach ($root in @($env:ProgramFiles, ${env:ProgramFiles(x86)})) {
                if ($root) { Join-Path $root 'Inno Setup 7\ISCC.exe' }
            }
        )
        $InnoCompiler = $locations | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    }
    if (-not $InnoCompiler) {
        $InnoCompiler = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
    }
    if (-not $InnoCompiler) {
        throw 'Install Inno Setup 7 or pass a compatible ISCC.exe path to -InnoCompiler.'
    }

    & $InnoCompiler (Join-Path $PSScriptRoot 'installer\DesktopLayouts.iss')
    if ($LASTEXITCODE -ne 0) {
        throw "Installer build failed with exit code $LASTEXITCODE."
    }
    Get-Item -LiteralPath (Join-Path $PSScriptRoot 'dist\DesktopLayouts-Setup.exe')
}
