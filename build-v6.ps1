[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $source = Join-Path $PSScriptRoot 'Yumoba-v6.cs'
    $icon = Join-Path $PSScriptRoot 'Assets\Yumoba.ico'
    $output = Join-Path $PSScriptRoot 'Yumoba-v6.exe'
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 "/win32icon:$icon" /target:winexe /r:System.Security.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll "/out:$output" $source
    if ($LASTEXITCODE) { throw 'Falha ao compilar o Yumoba v6.' }
    $version = (Get-Content -LiteralPath 'VERSION' -Raw).Trim()
    if ((Get-Item -LiteralPath $output).VersionInfo.FileVersion -ne "$version.0") { throw 'Versão diferente no Windows.' }
    Get-FileHash -LiteralPath $output -Algorithm SHA256
} finally { Pop-Location }
