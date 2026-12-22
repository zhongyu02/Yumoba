[CmdletBinding()]
param([string]$Python = 'python', [string]$Certificado)
$ErrorActionPreference='Stop'

function Remove-PreviousYumobaPackages {
    param([string]$Directory, [version]$Current)
    $folder = Get-Item -LiteralPath $Directory -ErrorAction Stop
    if ($folder.Name -ne 'Instaladores' -or ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Pasta de instaladores inválida.'
    }
    foreach ($item in Get-ChildItem -LiteralPath $folder.FullName -File) {
        if ($item.Name -match '^(?:Yumoba-(?<v>\d+\.\d+\.\d+)-(?:macOS|Windows-x64)\.zip|yumoba_(?<v>\d+\.\d+\.\d+)_all\.deb)$' -and
            [version]$Matches.v -lt $Current) {
            Remove-Item -LiteralPath $item.FullName -ErrorAction Stop
        }
    }
}

Push-Location $PSScriptRoot
try {
    & .\verificar-git.ps1
    git diff --quiet --
    if ($LASTEXITCODE) { throw 'Revise as mudanças fora do índice.' }
    $versao=(Get-Content VERSION -Raw).Trim()
    if ($versao -notmatch '^6\.\d+\.\d+$') { throw 'Versão inválida.' }
    & .\build-v6.ps1
    if ($LASTEXITCODE) { throw 'Falha ao criar o executável Windows v6.' }
    $opcoes=@{}
    if ($Certificado) { $opcoes.Certificado=$Certificado }
    & .\build.ps1 @opcoes
    if ((Get-Item .\Yumoba-v5.exe).VersionInfo.FileVersion -ne "$versao.0") {throw 'Versão diferente no Windows.'}
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $qaClipboard=Join-Path $env:TEMP 'Yumoba-RdpClipboardQA.exe'
    & $csc /nologo /platform:x64 /target:exe /main:RdpClipboardQA /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll "/out:$qaClipboard" .\Yumoba-v5.cs .\RdpClipboardQA.cs
    if ($LASTEXITCODE) {throw 'Falha ao compilar a verificação de clipboard RDP.'}
    & $qaClipboard
    if ($LASTEXITCODE) {throw 'Verificação da configuração de clipboard RDP falhou.'}
    $qaSftp=Join-Path $env:TEMP 'Yumoba-SftpQA.exe'
    & $csc /nologo /platform:x64 /target:exe /main:SftpQA /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll "/out:$qaSftp" .\Yumoba-v5.cs .\SftpQA.cs
    if ($LASTEXITCODE) {throw 'Falha ao compilar a verificação do painel SFTP.'}
    & $qaSftp
    if ($LASTEXITCODE) {throw 'Verificação do painel SFTP falhou.'}
    Push-Location portable
    try {
        & $Python -c 'from core import VERSION; import sys; sys.exit(VERSION != sys.argv[1])' $versao
        if ($LASTEXITCODE) {throw 'Versão portátil divergente.'}
        & $Python -m unittest -q
        if ($LASTEXITCODE) {throw 'Testes portáteis falharam.'}
        & $Python package.py
        if ($LASTEXITCODE) {throw 'Empacotamento portátil falhou.'}
    } finally { Pop-Location }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $dir=Join-Path $PSScriptRoot "Instaladores"
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    $win="Yumoba-$versao-Windows-x64.zip"
    Compress-Archive -LiteralPath 'Yumoba-v6.exe','Assets' -DestinationPath (Join-Path $dir $win) -Force
    $files=@($win,"Yumoba-$versao-macOS.zip","yumoba_$($versao)_all.deb")
    foreach ($name in $files[1..2]) { Copy-Item -LiteralPath "portable\dist\$name" -Destination $dir -Force }
    $arquivo=[IO.Compression.ZipFile]::OpenRead((Join-Path $dir $win))
    try {
        $exe=$arquivo.Entries | Where-Object FullName -eq 'Yumoba-v6.exe'
        if (!$exe -or $arquivo.Entries.Count -ne ((Get-ChildItem Assets -File).Count + 1)) {throw 'Conteúdo inesperado no pacote Windows.'}
        $stream=$exe.Open()
        try {if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath .\Yumoba-v6.exe).Hash) {throw 'Binário divergente.'}}
        finally {$stream.Dispose()}
    } finally {$arquivo.Dispose()}
    Copy-Item -LiteralPath RELEASE.md -Destination $dir -Force
    if ($files.Count -ne 3) {throw 'Exigem-se três pacotes.'}
    foreach ($f in $files) {if (!(Test-Path -LiteralPath "$dir\$f" -PathType Leaf)) {throw "Ausente $f"}}
    $files | ForEach-Object { (Get-FileHash -LiteralPath "$dir\$_").Hash.ToLowerInvariant()+'  '+$_ } | Set-Content "$dir\SHA256SUMS.txt" -Encoding ASCII
    Remove-PreviousYumobaPackages -Directory $dir -Current $versao
    Write-Output "Pacotes locais em $dir. Confira os testes nativos antes de publicar."
} finally { Pop-Location }
