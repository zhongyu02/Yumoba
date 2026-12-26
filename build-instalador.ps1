$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 if((Get-Item Yumoba-v6.exe).VersionInfo.FileVersion -ne '7.0.2.0'){throw 'Compile o cliente 7.0.2 antes de gerar o instalador.'}
 Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
 $csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 $opts=@('/nologo','/platform:x64','/win32icon:Assets\Yumoba.ico','/r:System.IO.Compression.dll','/r:Microsoft.CSharp.dll')
 & $csc @opts /target:winexe /define:REMOVE /out:Desinstalar.exe Instalador.cs
 if($LASTEXITCODE){throw 'Desinstalador'}
 $zipFile=Join-Path $PWD 'Instalador-payload.zip'
 $zip=[IO.Compression.ZipArchive]::new([IO.File]::Create($zipFile),[IO.Compression.ZipArchiveMode]::Create)
 try{
  $files=@('Yumoba-v6.exe','Yumoba-v6.exe.config','Desinstalar.exe')+@(Get-Content runtime-files.txt)+@(Get-ChildItem Assets -File -Include * -Recurse | Where-Object {$_.Name -notmatch 'QA|preview|^sftp\.|^Tux-original|logo-source' -and $_.Extension -in '.png','.ttf','.ico','.txt' -and $_.DirectoryName -eq (Join-Path $PWD 'Assets')} | ForEach-Object {'Assets/'+$_.Name})
  foreach($item in $files){
   $name=$item.Replace('Yumoba-v6.exe','yumoba.exe')
   [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $PWD $item),$name)
  }
 }finally{$zip.Dispose()}
 & $csc @opts /resource:Instalador-payload.zip,pacote /target:exe /define:QA /out:CheckInstalador.exe Instalador.cs
 if($LASTEXITCODE){throw 'Compilação QA'}
 & .\CheckInstalador.exe
 if($LASTEXITCODE){throw 'Teste do instalador'}
 & $csc @opts /resource:Instalador-payload.zip,pacote /target:winexe /out:Yumoba-Setup-7.0.2-x64.exe Instalador.cs
 if($LASTEXITCODE){throw 'Instalador'}
 Get-FileHash Yumoba-Setup-7.0.2-x64.exe
}finally{Pop-Location}
