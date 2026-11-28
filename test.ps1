$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$temp = Join-Path ([IO.Path]::GetTempPath()) ('DesktopLayoutsTests-' + [Guid]::NewGuid().ToString('N'))
New-Item -Path $temp -ItemType Directory | Out-Null
$testExe = Join-Path $temp 'LayoutTests.exe'
$tests = Join-Path $PSScriptRoot 'tests\LayoutTests.cs'
$sources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName
try {
    $compilerArguments = @(
        '/nologo', '/target:exe', '/codepage:65001', '/main:LayoutTests',
        '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll', "/out:$testExe"
    )
    & $compiler @compilerArguments @sources $tests
    if ($LASTEXITCODE -ne 0) { throw 'Could not compile the layout tests.' }
    & $testExe $temp
    if ($LASTEXITCODE -ne 0) { throw 'Layout tests failed.' }
} finally {
    foreach ($name in @('LayoutTests.exe','layouts.xml','layouts.xml.bak','layouts.xml.tmp','layouts.xml.auto-restore')) {
        $file = Join-Path $temp $name
        if (Test-Path -LiteralPath $file -PathType Leaf) { Remove-Item -LiteralPath $file }
    }
    Remove-Item -LiteralPath $temp
}
