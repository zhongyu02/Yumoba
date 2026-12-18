[CmdletBinding()]
param([string]$Python = 'python', [string]$Certificado)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    & .\verificar-git.ps1
    git diff --quiet --
    if ($LASTEXITCODE) { throw 'Revise as mudanças fora do índice.' }
    $versao=(Get-Content VERSION -Raw).Trim()
    if ($versao -notmatch '^5\.\d+\.\d+$') { throw 'Versão inválida.' }
    $opcoes=@{}
    if ($Certificado) { $opcoes.Certificado=$Certificado }
    & .\build.ps1 @opcoes
    if ((Get-Item .\Yumoba-v5.exe).VersionInfo.FileVersion -ne "$versao.0") {throw 'Versão diferente no Windows.'}
    Push-Location portable
    try {
        & $Python -c 'from core import VERSION; import sys; sys.exit(VERSION != sys.argv[1])' $versao
        if ($LASTEXITCODE) {throw 'Versão portátil divergente.'}
        & $Python -m unittest -q
        if ($LASTEXITCODE) {throw 'Testes portáteis falharam.'}
        & $Python package.py
        if ($LASTEXITCODE) {throw 'Empacotamento portátil falhou.'}
    } finally { Pop-Location }
    $dir=Join-Path $PSScriptRoot "dist\v$versao"
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    $win="Yumoba-$versao-Windows-x64.zip"
    Compress-Archive -LiteralPath 'Yumoba-v5.exe','SECURITY.md','DEPENDENCIAS.md','README.md' -DestinationPath (Join-Path $dir $win) -Force
    $files=@($win,"Yumoba-$versao-macOS.zip","yumoba_$($versao)_all.deb")
    foreach ($name in $files[1..2]) { Copy-Item -LiteralPath "portable\dist\$name" -Destination $dir -Force }
    Copy-Item -LiteralPath RELEASE.md -Destination $dir -Force
    $files | ForEach-Object { (Get-FileHash -LiteralPath "$dir\$_").Hash.ToLowerInvariant()+'  '+$_ } | Set-Content "$dir\SHA256SUMS.txt" -Encoding ASCII
    Write-Output "Pacotes locais em $dir. Confira os testes nativos antes de publicar."
} finally { Pop-Location }
