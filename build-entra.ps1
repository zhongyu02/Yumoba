[CmdletBinding()]
param([string]$Origem="$env:LOCALAPPDATA\Programs\Git\ucrt64\bin",[string]$Teste,[switch]$Preparar)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
 $libs='Microsoft.Identity.Client','Microsoft.Identity.Client.Broker','Microsoft.Identity.Client.NativeInterop','Microsoft.IdentityModel.Abstractions','msalruntime','Microsoft.Bcl.AsyncInterfaces','System.Buffers','System.ComponentModel.Annotations','System.Memory','System.Numerics.Vectors','System.Runtime.CompilerServices.Unsafe','System.Text.Encodings.Web','System.Text.Json','System.Threading.Tasks.Extensions','System.Diagnostics.DiagnosticSource','System.Formats.Asn1','System.ValueTuple'
 $refs=@()
 $xml=New-Object Xml.XmlDocument
 $xml.LoadXml('<configuration><runtime><assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1"/></runtime></configuration>')
 $binding=$xml.configuration.runtime.assemblyBinding
 foreach($lib in $libs){
  $path=Join-Path $Origem "$lib.dll"
  $sig=Get-AuthenticodeSignature -LiteralPath $path
  if($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation,'){throw "Assinatura Microsoft ausente em $lib"}
  if(!(Test-Path -LiteralPath ".\$lib.dll") -or (Get-FileHash $path).Hash -ne (Get-FileHash ".\$lib.dll").Hash){Copy-Item -LiteralPath $path -Destination ".\$lib.dll"}
  if($lib -eq 'msalruntime'){continue}
  if($lib -in 'Microsoft.Identity.Client','Microsoft.Identity.Client.Broker'){$refs+="/r:$lib.dll"}
  $id=[Reflection.AssemblyName]::GetAssemblyName($path)
  $token=[BitConverter]::ToString($id.GetPublicKeyToken()).Replace('-','').ToLowerInvariant()
  $dep=$xml.CreateElement('dependentAssembly',$binding.NamespaceURI)
  $identity=$xml.CreateElement('assemblyIdentity',$binding.NamespaceURI)
  $identity.SetAttribute('name',$lib);$identity.SetAttribute('publicKeyToken',$token);$identity.SetAttribute('culture','neutral')
  $redirect=$xml.CreateElement('bindingRedirect',$binding.NamespaceURI)
  $redirect.SetAttribute('oldVersion',"0.0.0.0-$($id.Version)");$redirect.SetAttribute('newVersion',$id.Version.ToString())
  [void]$dep.AppendChild($identity);[void]$dep.AppendChild($redirect);[void]$binding.AppendChild($dep)
 }
 $saida='Yumoba-v6.exe'
 $opts=@('/target:winexe','/win32icon:Assets\Yumoba.ico')
 if($Teste){
  if($Teste -notin 'AtualizadorQA','RdpClipboardQA','InatividadeQA','FluxoQA','TelaQA','AparenciaQA','LogsQA','SftpQA','SegurancaQA'){throw 'Teste desconhecido'}
  $saida="Check$Teste.exe";$opts=@('/target:exe',"/main:$Teste","$Teste.cs")
 }elseif($Preparar){$saida='Yumoba-v6.pendente.exe'}elseif(Get-Process Yumoba-v6 -ErrorAction SilentlyContinue | Where-Object Path -eq (Join-Path $PSScriptRoot $saida)){throw 'Yumoba em uso'}
 & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /define:ENTRA /r:System.Security.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll "/out:$saida" @refs @opts Yumoba-v6.cs
 if($LASTEXITCODE){throw 'Falha ao compilar'}
 $xml.Save((Join-Path $PSScriptRoot "$saida.config"))
 if($Teste){& ".\$saida";if($LASTEXITCODE){throw 'Falha no teste'}}
}finally{Pop-Location}
