# Yumoba

| Plataforma | Versão | Como usar |
| --- | --- | --- |
| Windows x64 | 5.8.0 | Compile com build.ps1. SSH e RDP em abas. |
| Linux | 5.8.0 prévia | Cliente Python e pacote Debian. RDP em janela externa. |
| macOS Intel e Apple Silicon | 5.8.0 prévia | Aplicativo com Python local. RDP em janela externa. |

Leia [Instalação e testes do cliente portátil](portable/README.md) e [Revisão técnica](REVISAO.md). Os pacotes Linux e macOS ainda precisam de validação nos sistemas de destino. Use o fluxo manual “Validar cliente portátil” em Actions para executar testes com PTY em Linux e macOS. O fluxo não publica artefatos e não usa perfis reais.

## Windows x64

Cliente em Windows Forms para sessões SSH e RDP em abas, com túneis e acesso ao cliente SFTP do Windows.

### Compilar

Execute .\build.ps1 no PowerShell com .NET Framework 4.8 instalado. O resultado é Yumoba-v5.exe. O RDP requer o controle ActiveX do Windows. Para o SSH integrado, esta versão procura libssh2-1.dll em %LOCALAPPDATA%\Programs\Git\ucrt64\bin, da instalação por usuário do Git para Windows. SFTP e alguns túneis usam o OpenSSH do Windows. As dependências externas não estão incluídas.

### Usar

Crie uma conexão com Ctrl+N. F11 alterna a tela cheia da sessão ativa. Para sair, também é possível mover o ponteiro até o centro da borda superior ou usar Ctrl+Alt+Pause no RDP.

Em Sessões, escolha Importar sessões do MobaXterm e selecione um INI local confiável. O importador reconhece RDP, SSH e Bash local com Git Bash disponível. Confirme as portas, usuários e opções avançadas antes de conectar. Configure senhas e chaves separadamente. A importação não inicia conexões.

Leia SECURITY.md antes de testar ou compartilhar arquivos.

Na primeira execução sem base própria, o aplicativo copia os perfis locais do Yumoba v6 de testes e do Conexões Livres. O perfil da v6 prevalece em caso de duplicata. As bases seguem independentes.

### Segurança no Windows

Na primeira abertura, o Yumoba converte a base da versão atual e seu backup para o formato cifrado YMB1. As versões antigas não conseguem ler esse formato. A migração não modifica as bases de origem de outras versões. Guarde qualquer cópia antiga em armazenamento protegido.

Acesse Ferramentas > Senha mestra para ativar, alterar ou remover a senha. Mantenha a senha em um gerenciador seguro. Consulte SECURITY.md e DEPENDENCIAS.md antes de distribuir.

Para assinar, execute .\build.ps1 -Certificado <impressão digital do certificado de assinatura de código>. A chave privada permanece no repositório de certificados do usuário. A compilação comum não assina. Para distribuição, providencie também carimbo de tempo confiável.

Antes de cada commit, execute .\verificar-git.ps1 e examine git diff --cached. A verificação local não substitui o recurso Push Protection do GitHub.

## Entrega

Consulte [as notas e instruções de pré-lançamento](RELEASE.md). VERSION identifica a linha de produção. Mantenha desenvolvimento e testes locais fora do repositório de distribuição. Para iniciar um índice a partir de uma cópia sem histórico, use git init -b main e adicione somente os arquivos permitidos após revisão. Nunca envie o diretório pai.

## Copiar e colar

No RDP do Windows, selecione o perfil e clique em Copiar na barra. Na aba ativa salve o trabalho antes de confirmar a reconexão. Também é possível marcar a opção em Editar > Tela e dispositivos. Use Ctrl+C e Ctrl+V nos dois sentidos. O servidor pode bloquear a transferência. Habilite apenas em hosts confiáveis. Não há garantia de cópia de arquivos.

Em SSH selecione o texto e pressione Ctrl+Shift+C. Use Ctrl+V ou Ctrl+Shift+V para colar e o menu do botão direito como alternativa. Sem seleção, Ctrl+C ainda interrompe o comando. O terminal remove quebras finais e solicita confirmação para quebras internas e tabulações. O limite é 64 KiB. No macOS use também Command+C e Command+V.

## Recursos do Windows

- Cofre abre a lista de credenciais por perfil. É possível editar a autenticação ou esquecer a senha. O backup anterior pode reter o valor cifrado.
- Ferramentas permite ativar o bloqueio de toda a sessão do Windows após dez minutos sem atividade enquanto o aplicativo estiver aberto. A opção vem desativada.
- Sessões permite exportar e importar arquivos .ytx entre computadores Windows. Use uma senha de transferência com ao menos 12 caracteres. O arquivo não inclui senhas salvas, arquivos de chave ou aplicativos externos. Confira os campos livres, gateways e túneis. Reconfigure chaves e compartilhamento RDP depois de importar. Use um nome de arquivo novo para exportar.
- Em Ferramentas, configure proprietário/repositório somente para um projeto público oficial no GitHub. O aplicativo consulta a última versão publicada ao iniciar e pede confirmação para abrir a página. Deixe em branco para desativar. Não são enviados perfis ou tokens e não há execução automática de downloads.
"# Yumoba-GitHub" 
