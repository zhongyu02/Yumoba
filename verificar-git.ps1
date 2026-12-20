$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $arquivos = @(git ls-files --cached)
    if ($LASTEXITCODE -or !$arquivos.Count) { throw 'Índice Git indisponível ou vazio.' }
    $permitidos = @('.gitignore','Yumoba-v5.cs','Yumoba-v6.cs','Yumoba-v6.exe','Yumoba.ico','README.md','SECURITY.md','RdpClipboardQA.cs','RdpQA.cs','SftpQA.cs','build.ps1','build-v6.ps1','verificar-git.ps1','DEPENDENCIAS.md','REVISAO.md','ARQUITETURA.md','.github/workflows/native.yml','portable/core.py','portable/monitor.py','portable/sftp_browser.py','portable/test_sftp.py','portable/test_monitor.py','portable/terminal.py','portable/yumoba.py','portable/package.py','portable/test_portable.py','portable/requirements.txt','portable/README.md','VERSION','RELEASE.md','preparar-release.ps1')
    $assetsPermitidos = @('OpenSans-Regular.ttf','OpenSans-Bold.ttf','OpenSans-OFL.txt','JetBrainsMono.ttf','JetBrainsMono-OFL.txt','Tux-attribution.txt','Yumoba.ico','Yumoba-logo.png')
    $assets = @(Get-ChildItem -LiteralPath 'Assets' -File | ForEach-Object { $_.Name })
    if ($assets | Where-Object { $_ -notlike 'Icon-*.png' -and $_ -notin $assetsPermitidos }) { throw 'Arquivo de recurso não previsto.' }
    $permitidos += @($assets | ForEach-Object { 'Assets/' + $_ })
    if (Compare-Object -CaseSensitive $permitidos $arquivos) { throw 'Há um arquivo não previsto ou ausente no índice.' }
    foreach ($nome in $arquivos) {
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
