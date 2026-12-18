# Yumoba 5.8.0 • Pré-lançamento

Versão unificada para Windows x64, Linux e macOS. No Windows, SSH e RDP usam os controles internos. SFTP e túneis independentes usam clientes externos. Os formatos de cofre foram preservados. No Linux e no macOS o RDP abre em uma janela do FreeRDP. O pacote macOS exige Python com Tk e preparação local.

## Distribuição

Use preparar-release.ps1 no Windows com Git, .NET Framework 4.8, Python 3.11+ com Tk e as dependências de portable/requirements.txt. Passe -Python para indicar o executável e -Certificado se houver um certificado válido. O script verifica o índice Git e as versões, executa os testes portáteis locais e gera três pacotes com SHA256SUMS.txt em dist/v5.8.0. Confira o resultado dos testes nativos em Actions, assinatura, licenças, inventário de dependências e autenticação antes de distribuir.

Para uma futura release no GitHub, use a tag v5.8.0 no commit revisado e anexe somente os três pacotes gerados, o manifesto de hashes e estas notas. Mantenha como rascunho até validar todos os sistemas. Nenhum script publica arquivos, cria tags ou envia credenciais.

## Limites

O build local padrão não tem assinatura. Os testes em Windows não substituem a execução em Linux e macOS. A pasta de dados da versão 5 continua separada da versão 6 e do cliente portátil. Não copie perfis para o repositório.

## Copiar e colar

No RDP do Windows, selecione o perfil e clique em Copiar na barra. Na aba ativa salve o trabalho antes de confirmar a reconexão. Também é possível marcar a opção em Editar > Tela e dispositivos. Use Ctrl+C e Ctrl+V nos dois sentidos. O servidor pode bloquear a transferência. Habilite apenas em hosts confiáveis. Não há garantia de cópia de arquivos.

Em SSH selecione o texto e pressione Ctrl+Shift+C. Use Ctrl+V ou Ctrl+Shift+V para colar e o menu do botão direito como alternativa. Sem seleção, Ctrl+C ainda interrompe o comando. O terminal remove quebras finais e solicita confirmação para quebras internas e tabulações. O limite é 64 KiB. No macOS use também Command+C e Command+V.

## Recursos do Windows

- Cofre abre a lista de credenciais por perfil. É possível editar a autenticação ou esquecer a senha. O backup anterior pode reter o valor cifrado.
- Ferramentas permite ativar o bloqueio de toda a sessão do Windows após dez minutos sem atividade enquanto o aplicativo estiver aberto. A opção vem desativada.
- Sessões permite exportar e importar arquivos .ytx entre computadores Windows. Use uma senha de transferência com ao menos 12 caracteres. O arquivo não inclui senhas salvas, arquivos de chave ou aplicativos externos. Confira os campos livres, gateways e túneis. Reconfigure chaves e compartilhamento RDP depois de importar. Use um nome de arquivo novo para exportar.
- Em Ferramentas, configure proprietário/repositório somente para um projeto público oficial no GitHub. O aplicativo consulta a última versão publicada ao iniciar e pede confirmação para abrir a página. Deixe em branco para desativar. Não são enviados perfis ou tokens e não há execução automática de downloads.
