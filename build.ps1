[CmdletBinding()]
param([ValidatePattern('^[a-fA-F0-9]{40}$')][string]$Certificado)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $saida = Join-Path $PSScriptRoot 'Yumoba-v5.exe'
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /win32icon:Yumoba.ico /target:winexe /r:System.Security.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll /out:Yumoba-v5.exe Yumoba-v5.cs
    if ($LASTEXITCODE) { throw 'Falha na compilação.' }
    if ($Certificado) {
        $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Thumbprint -eq $Certificado -and $_.HasPrivateKey -and $_.NotBefore -le (Get-Date) -and $_.NotAfter -gt (Get-Date) } | Select-Object -First 1
        if (!$cert) { throw 'Certificado válido de assinatura de código não encontrado. Não distribua o binário.' }
        Set-AuthenticodeSignature -LiteralPath $saida -Certificate $cert -HashAlgorithm SHA256 | Out-Null
        $assinatura = Get-AuthenticodeSignature -LiteralPath $saida
        if ($assinatura.Status -ne 'Valid' -or $assinatura.SignerCertificate.Thumbprint -ne $Certificado) { throw 'Assinatura inválida. Não distribua o binário.' }
    } else { Write-Warning 'Compilação local sem assinatura.' }
    Get-FileHash -LiteralPath $saida -Algorithm SHA256
} finally { Pop-Location }
