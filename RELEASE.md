# Yumoba 7.0.3

No Windows, o painel **Sessões** se oculta quando a conexão SSH ou RDP é estabelecida na aba visível. Use **Ctrl+B** ou **Sessões** para reabri-lo. O painel SFTP continua disponível.

O instalador do Windows cria atalhos e permite iniciar o Yumoba com o Windows. Em **Exibir → Personalizar → Ícones da interface**, escolha Bootstrap ou Windows e ajuste os ícones de cada ação. Aplique e reinicie o Yumoba.

## Personalização e RDP

A fonte da interface é independente do terminal. Configure a família, o tamanho do texto, o espaçamento das sessões e a cor de destaque. No Windows há seis ícones, exportação em ICO e barra compacta. O cliente portátil oferece ajustes da interface na barra lateral.

O compartilhamento bidirecional da área de transferência vem ativo por padrão no RDP, inclusive nos perfis antigos. Desative no perfil antes de abrir uma conexão com um destino não confiável. Políticas do servidor podem impedir a cópia.

## Windows

- Acesse Exibir → Personalizar para escolher entre oito temas e ajustar o tamanho e o destaque do texto SSH. A tradução inglesa dos menus e da barra é parcial.
- Após o encerramento de uma sessão SSH, use R para reconectar, Q para sair ou retornar ao servidor anterior e S para salvar a saída. O cliente Windows encerra sessões inativas após 30 minutos.
- Ferramentas → Central de logs permite filtrar e exportar registros sem endereços. O modo debug vale para a execução atual. O login Microsoft é opcional e depende da configuração da organização.
- Extraia o ZIP completo. Mantenha o executável, as bibliotecas, a configuração e Assets juntos. A pasta de perfis permanece em %LOCALAPPDATA%\Yumoba\v6.

## Linux e macOS

A barra lateral dá acesso aos logs. As teclas R e Q funcionam após o encerramento SSH. A navegação inicial oferece tradução parcial em inglês. Os perfis continuam no diretório v6. O pacote yumoba7 substitui yumoba6 no Debian.

## Privacidade e validação

A subpasta logs da base de perfis armazena eventos e endereços locais em arquivos de até 30 MiB. A limpeza remove logs gerenciados sem escrita há mais de 30 dias. Revise as exportações antes de compartilhá-las.

Pacotes sem assinatura de fornecedor. Confira SHA256SUMS.txt. Os testes de interface e de fluxo simulam conexões. A execução nativa no Linux e macOS e a validação em servidores reais ainda estão pendentes.
