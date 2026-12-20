# Segurança do Yumoba 5.13.1

A versão é uma prévia local. Os pacotes de teste não têm assinatura do fornecedor. Não há declaração de conformidade OWASP ou de ausência de vulnerabilidades. Este guia separa as medidas já presentes no código das ações que exigem um responsável pela distribuição.

## Medidas para quem usa o aplicativo

1. Obtenha o arquivo do distribuidor autorizado. Compare o SHA-256 com o valor divulgado em um canal confiável. O hash de um arquivo recebido junto com o próprio arquivo não autentica o autor.
2. Use uma conta individual e o bloqueio de tela do sistema. No Windows, habilite **Ferramentas → Senha mestra**. No Linux e macOS a senha mestra já é obrigatória. Não guarde senhas, tokens ou chaves em nomes, caminhos ou descrições.
3. Confirme a impressão digital SSH por outro canal. Se ela mudar, interrompa o acesso e peça confirmação ao administrador. Confira o certificado RDP. O SFTP externo pode manter um registro de confiança diferente.
4. Compartilhe a área de transferência somente quando necessário e apenas com destinos confiáveis. Revise colagens multilinha. Restrinja túneis no servidor. Se a política proibir coleta, desmarque o monitor no perfil SSH **antes de conectar**. Uma sessão já aberta precisa ser reconectada.
5. Preserve o arquivo principal e a cópia anterior com o programa fechado. No Windows, a restauração depende da conta original e da senha mestra quando configurada. Uma cópia antiga pode exigir a senha anterior. No Mac e Linux, preserve profiles.ymp e profiles.bak. Não sincronize esses dados com repositórios públicos.

## Controles implementados e alcance

| Controle | Comportamento na 5.13.1 | Limite |
|---|---|---|
| Atualizador Windows | Valida origem configurada, versão, digest SHA-256 e assinaturas Authenticode válidas com o mesmo certificado nos dois executáveis. Revalida o arquivo temporário antes da troca. | A atualização remota é recusada para clientes sem assinatura. Uma primeira instalação manual continua exigindo verificação independente. Duas cópias locais sem assinatura ainda permitem atualização manual de teste. |
| Importação Windows | Leitores de favoritos e modelos RDP usam o mesmo limite de 32 MiB, 16.384 caracteres por linha, 512 por campo verificado e até 5.000 itens aceitos. Rejeitam NUL e controles nos campos verificados. | O filtro não atesta que o destino é legítimo. Revise cada perfil. |
| SSH | Chave alterada é bloqueada no cliente integrado. Os comandos externos do OpenSSH solicitam verificação de chave. Há opção de desligar métricas por perfil. | Os canais, algoritmos e destinos efetivos dependem também da política do servidor e do cliente instalado. |
| Dados | No Windows o repositório usa DPAPI CurrentUser, com senha mestra adicional opcional. O portátil usa scrypt e AES-GCM. A base portátil é limitada a 32 MiB. A abertura rejeita links simbólicos da base e do arquivo de trava. | Dados desbloqueados podem existir na memória. A proteção não isola programas executados pela mesma conta. |
| Eventos | Apenas códigos fixos e horário UTC. Um arquivo atual e uma cópia anterior, com rotação por volta de 128 KiB. | Cobertura parcial. Não substitui logs do servidor, SIEM ou monitoramento de incidentes. |

### O que é registrado

- Windows — eventos.log e eventos.log.1 na pasta de perfis. Eventos de divergência da chave SSH, gravação de perfis, indisponibilidade de métricas e resultado da verificação de assinatura ou aplicação remota.
- Linux e macOS — events.log e events.log.1 na pasta de perfis. Gravação, falha de desbloqueio por autenticação, falha do cliente RDP e indisponibilidade de métricas.
- A aplicação não envia esses arquivos automaticamente. Não registre conteúdo de terminal, clipboard, credenciais, nomes de perfil, endereços ou comandos completos em relatórios de suporte.

## Procedimento de publicação para mantenedores

### 1. Assinar o Windows e validar a atualização

Obtenha um certificado de assinatura de código por meio da organização ou de uma autoridade confiável. Mantenha a chave em armazenamento protegido. O script atual usa o repositório de certificados do usuário do Windows. Execute em PowerShell na raiz do repositório, com o índice já revisado.

```powershell
Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
  Select-Object Subject,Thumbprint,NotAfter,HasPrivateKey
$thumb = Read-Host 'Impressão digital do certificado de publicação aprovado'
.\preparar-release.ps1 -Python python -Certificado $thumb
Get-AuthenticodeSignature -LiteralPath .\Yumoba-v5.exe |
  Format-List Status,SignerCertificate,TimeStamperCertificate
```

Confira o editor e o estado Valid. O processo de build verifica o certificado escolhido. Configure carimbo de tempo confiável no serviço de assinatura antes da distribuição de longo prazo. O atualizador executa uma verificação de [Authenticode no PowerShell do sistema](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.security/get-authenticodesignature). Se a verificação falhar ou o certificado mudar, a troca remota é bloqueada. Para a primeira migração de uma cópia sem assinatura ou para renovação, valide o novo certificado por um canal independente e realize a distribuição manual administrada.

Teste um par de versões assinadas com o mesmo certificado, um pacote sem assinatura e uma versão assinada por outro certificado. Confirme a preservação da versão anterior em cada recusa. A verificação local de rejeição não comprova o caminho de sucesso com certificados reais.

### 2. Controlar dependências

O cliente do Mac cria um ambiente por versão e instala pacotes binários em modo isolado. A versão de pyte é fixa. O intervalo de cryptography ainda permite versões diferentes, e dependências transitivas não estão congeladas no pacote de prévia.

Para cada arquitetura e versão de Python suportada, gere uma resolução em ambiente limpo. Registre a origem e o hash de cada wheel, incluindo dependências transitivas. Revise avisos de segurança e licenças. Guarde o arquivo de resolução aprovado no controle de versão. O exemplo abaixo é para o ambiente isolado de manutenção, após instalar e verificar as ferramentas de auditoria.

```sh
python -m pip inspect > inventario-python.json
python -m pip_audit -r portable/requirements.txt
```

O inventário pode incluir caminhos locais. Revise-o antes de compartilhar. Para uma edição pública reproduzível, use um arquivo com versões exatas e hashes de todos os pacotes e integre ao instalador a opção [--require-hashes do pip](https://pip.pypa.io/en/latest/topics/secure-installs/). Valide em cada arquitetura. Não basta calcular hashes depois de instalar. Faça também inventário separado de Git/libssh2, OpenSSH, FreeRDP, Python, Tk e bibliotecas do sistema. O DEB resolve dependências pelo APT.

### 3. Assinar e notarizar o Mac

Em um Mac autorizado, prepare o .app em ambiente limpo. Use Developer ID Application, Hardened Runtime e carimbo de tempo. Os valores de DEVELOPER_ID e NOTARY_PROFILE abaixo representam uma identidade já instalada e um perfil de credenciais aprovado no Chaves. Não grave segredos no repositório. Execute na pasta que contém Yumoba.app.

```sh
codesign --force --options runtime --timestamp --sign "$DEVELOPER_ID" Yumoba.app
codesign --verify --strict --verbose=2 Yumoba.app
ditto -c -k --keepParent Yumoba.app envio-notarizacao.zip
xcrun notarytool submit envio-notarizacao.zip --keychain-profile "$NOTARY_PROFILE" --wait
```

Só prossiga após o resultado Accepted. Se houver recusa, leia o relatório e corrija o empacotamento. Para o lançador que depende de um Python externo, valide em hardware real a execução e o carregamento de extensões. A assinatura do app não certifica automaticamente pacotes baixados depois.

```sh
xcrun stapler staple Yumoba.app
xcrun stapler validate Yumoba.app
spctl --assess --type execute --verbose Yumoba.app
ditto -c -k --keepParent Yumoba.app Yumoba-5.13.1-macOS.zip
```

Consulte o [guia de notarização da Apple](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution). Distribua somente o ZIP final.

### 4. Proteger o pacote Linux

Para um arquivo avulso, assine um manifesto SHA256SUMS.txt com a chave de distribuição mantida fora do repositório. Publique a impressão digital por canal independente. No computador de instalação, confirme a impressão digital da chave previamente obtida. Na pasta dos artefatos Linux, confira primeiro a assinatura do manifesto e só depois o hash do DEB.

```sh
gpg --verify SHA256SUMS.txt.asc SHA256SUMS.txt
sha256sum --ignore-missing -c SHA256SUMS.txt
```

Confirme uma linha de sucesso para o DEB baixado. A prévia não inclui assinatura .asc. Para distribuição por repositório, use metadados InRelease assinados, chave dedicada e escopo Signed-By, conforme [apt-secure](https://manpages.debian.org/trixie/apt/apt-secure.8.en.html). A instalação de um .deb avulso não equivale à autenticação de um repositório.

### 5. Critérios para liberar

Regere os hashes **depois** de todas as assinaturas. Preserve os artefatos assinados, sem recompilar por cima deles. Teste instalação limpa, atualização, recusa de editor diferente, restauração, RDP, coleta desativada e encerramento do canal SSH nas plataformas nativas. O script de prévia não publica, não cria certificados e não substitui a revisão de liberação.

## Relato de problemas

Se o repositório oferecer comunicação privada de segurança, use essa opção. Caso contrário, peça um canal reservado ao mantenedor antes de enviar detalhes. Informe versão, plataforma, comportamento e impacto com dados fictícios. Não anexe arquivos de perfil, logs completos, capturas reais ou credenciais. Consulte a [matriz de riscos](REVISAO.md).

## Operações SFTP

O navegador usa o usuário da conexão SSH. Conceda apenas permissões necessárias no servidor. Desative o navegador no perfil quando não for permitido usar o subsistema. Confira o servidor e o caminho antes de enviar ou renomear. Em diretórios compartilhados, controles de concorrência e semântica de renomeação dependem do servidor. Não use nomes já existentes. Se o canal for fechado abruptamente, verifique arquivos .part antes de tentar novamente. Não execute automaticamente arquivos baixados. Os testes locais não substituem a homologação do servidor real.
