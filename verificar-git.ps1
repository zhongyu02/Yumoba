param([switch]$PacotesAnteriores)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $arquivos = @(git ls-files --cached)
    if ($LASTEXITCODE -or !$arquivos.Count) { throw 'Índice Git indisponível ou vazio.' }
    $permitidos = @('.gitignore','Yumoba-v6.cs','AtualizadorQA.cs','Yumoba.ico','README.md','SECURITY.md','RdpClipboardQA.cs','SftpQA.cs','build-v6.ps1','verificar-git.ps1','DEPENDENCIAS.md','REVISAO.md','ARQUITETURA.md','.github/workflows/native.yml','portable/core.py','portable/yumoba_ui.py','Instaladores/SHA256SUMS.txt','portable/monitor.py','portable/sftp_browser.py','portable/test_sftp.py','portable/test_monitor.py','portable/terminal.py','portable/yumoba.py','portable/package.py','portable/test_portable.py','portable/requirements.txt','portable/README.md','VERSION','RELEASE.md','preparar-release.ps1')
    $permitidos += @('Instalador.cs','build-instalador.ps1','LogsQA.cs','InatividadeQA.cs','AparenciaQA.cs','TelaQA.cs','FluxoQA.cs','SegurancaQA.cs','portable/test_closed.py','portable/diagnostics.py','build-entra.ps1','runtime-files.txt')
    $assetsPermitidos = @('Bootstrap-Icons-LICENSE.txt','Yumoba-logo.icns','OpenSans-Regular.ttf','OpenSans-Bold.ttf','OpenSans-OFL.txt','JetBrainsMono.ttf','JetBrainsMono-OFL.txt','Tux-attribution.txt','Yumoba.ico','Yumoba-logo.png')
    $assets = @(Get-ChildItem -LiteralPath 'Assets' -File | ForEach-Object { $_.Name })
    if ($assets | Where-Object { $_ -notlike 'Icon-*.png' -and $_ -notin $assetsPermitidos }) { throw 'Arquivo de recurso não previsto.' }
    $permitidos += @($assets | ForEach-Object { 'Assets/' + $_ })
    $versao=(Get-Content -LiteralPath VERSION -Raw).Trim()
    if ($versao -notmatch '^7\.\d+\.\d+$') {throw 'Versão inválida.'}
    if ($PacotesAnteriores -and !(Test-Path "Instaladores/Yumoba-$versao-Windows-x64.zip")) {
        $versao = (git show HEAD:VERSION).Trim()
        if ($versao -notmatch '^7\.\d+\.\d+$') {throw 'Versão anterior inválida.'}
    }
    $pacotes = @{}
    $nomes = @("Yumoba-Setup-$versao-x64.exe","Yumoba-$versao-Windows-x64.zip","Yumoba-$versao-macOS.zip","yumoba_$($versao)_all.deb")
    foreach ($linha in Get-Content -LiteralPath Instaladores/SHA256SUMS.txt) {
        if ($linha -notmatch '^([a-f0-9]{64})  (.+)$' -or $Matches[2] -cnotin $nomes) {throw 'Manifesto inválido.'}
        $pacotes['Instaladores/'+$Matches[2]]=$Matches[1]
    }
    if ($pacotes.Count -ne 4) {throw 'Exigem-se quatro arquivos.'}
    foreach ($controle in 'VERSION','Instaladores/SHA256SUMS.txt') {
        if ((git hash-object $controle) -ne (git rev-parse ":$controle")) {throw "Revise $controle no índice."}
    }
    $permitidos += @($pacotes.Keys)
    if (Compare-Object -CaseSensitive $permitidos $arquivos) { throw 'Há um arquivo não previsto ou ausente no índice.' }
    foreach ($nome in $arquivos) {
        if ($pacotes.ContainsKey($nome)) {
            $hash = (Get-FileHash -LiteralPath $nome -Algorithm SHA256 -ErrorAction Stop).Hash
            if ($hash -ne $pacotes[$nome] -or (git hash-object $nome) -ne (git rev-parse ":$nome")) {
                throw "Revise o pacote e o SHA-256 de $nome."
            }
            continue
        }
        if ($nome -eq 'Yumoba.ico') {
            $icone = Get-FileHash -LiteralPath $nome -Algorithm SHA256
            if ($icone.Hash -ne '1BE53878CD2EB0A54616643C9AB9BD5CAF455A3F37B79D91CC27D98FB26EE4E8' -or (git hash-object $nome) -ne (git rev-parse ":$nome")) { throw 'Revise a alteração do ícone.' }
            continue
        }
        $linhas = git show ":$nome"
        if ($LASTEXITCODE) { throw 'Erro ao ler arquivo do índice.' }
        $padrao = '(?i)-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY-----|github_pat_[a-z0-9_]{20,}|gh[pousr]_[a-z0-9]{24,}|AKIA[A-Z0-9]{16}|[A-Z]:\\Users\\[^\\]+\\|\b(?:10\.\d+|192\.168|172\.(?:1[6-9]|2[0-9]|3[01]))\.\d+\.\d+\b|://[\w.-]+:[^\s/@]+@'
        $extra = '(?i)\b(?:password|api_key|token|senha|secret)\s*[:=]\s*["''][^"'']{5,}["'']|xox[baprs]-[A-Za-z0-9-]{15,}|sk-[a-zA-Z0-9_-]{30,}'
        if (($linhas -match $padrao) -or ($linhas -match $extra)) { throw "Possível dado privado em $nome. Revise antes de enviar." }
    }
    Write-Output 'Índice conferido. Faça também a revisão manual de git diff --cached e do ícone.'
} finally { Pop-Location }
