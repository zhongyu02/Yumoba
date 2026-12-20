# Como ampliar o Yumoba

O cliente Windows usa C# e Windows Forms. O cliente de Linux e Mac usa Python, Tk, um terminal em pseudoterminal (PTY) e OpenSSH. Os dois têm recursos e fluxos de autenticação diferentes. O mesmo número de versão identifica a entrega conjunta.

## Servidor X e encaminhamento X11

Imagine que um editor gráfico esteja instalado no servidor Linux e você queira abrir apenas a janela do editor no notebook. No X11, o editor remoto é o cliente gráfico. O servidor X é o processo que mostra janelas no computador do usuário e recebe teclado e mouse. O SSH pode transportar esse tráfego pelo canal autenticado. O terminal de texto sozinho não desenha a janela. RDP, por sua vez, normalmente apresenta uma sessão de área de trabalho.

O [MobaXterm integra um servidor X](https://mobaxterm.mobatek.net/download.html). No Yumoba, o primeiro passo viável é integrar um servidor externo já instalado. O Linux pode ter Xorg ou XWayland, o Mac pode usar [XQuartz](https://www.xquartz.org/) e o Windows requer um servidor X compatível. Também são necessários suporte e permissão no SSH remoto, configuração de autenticação X e o utilitário xauth quando exigido.

- **Linux e Mac:** verificar a disponibilidade da tela gráfica e do servidor X local. Oferecer encaminhamento restrito por perfil pelo [OpenSSH](https://man.openbsd.org/ssh.1), desativado por padrão. Explicar indisponibilidade em sessões sem ambiente gráfico.
- **Windows:** avaliar o cliente OpenSSH externo ou implementar o tratamento completo de canais X11 no transporte integrado. Tratar autenticação das conexões gráficas, ciclo de vida, dependências e atualização do servidor X.
- **Antes de incluir um servidor no pacote:** revisar licença de redistribuição, manutenção de segurança e assinatura de binários. Evitar portas X expostas na rede e permissões irrestritas. O encaminhamento confiável amplia os poderes de programas remotos sobre a área de trabalho.

**Aceite:** uma aplicação de teste abre pela conexão autorizada, a recusa é explicada e o encerramento da aba fecha os canais. A conexão SSH normal continua funcionando com X11 desligado.

## Navegador gráfico SFTP na versão 5.13

O painel da aba SSH usa o subsistema SFTP independentemente do canal exec de métricas. Uma aba não reutiliza o contexto de outra. O caminho inicial vem da resolução do diretório remoto atual. A sessão de arquivos não acompanha comandos digitados no shell.

- **Windows** — Shell mantém uma fila própria por aba. A rotina de entrada e saída existente executa as [operações SFTP da libssh2](https://libssh2.org/libssh2_sftp_init.html) em etapas não bloqueantes. O gerenciador de arquivos usa a mesma sessão SSH que o terminal, inclusive quando há encaminhamento pelo gateway.
- **Linux e macOS** — SharedSSH cria o socket privado da aba. O monitor e o navegador solicitam canais distintos pelo [OpenSSH](https://man.openbsd.org/ssh.1). O navegador solicita o subsistema sftp e interpreta mensagens binárias do [protocolo SFTP v3](https://www.ietf.org/archive/id/draft-ietf-secsh-filexfer-02.txt). Não interpreta a saída textual de comandos shell. O trabalho de transferência ocorre fora do loop gráfico.
- **Escopo** — seleção, upload, download, listagem, criação de diretório, renomeação e cancelamento. Não há exclusão de arquivos do usuário pelo navegador. Os arquivos temporários próprios podem ser removidos durante o cancelamento. Encerramentos forçados e falhas de rede podem exigir conferência no destino.
- **Validação nativa pendente** — testar em servidor autorizado com canais SFTP e exec permitidos e recusados separadamente. Testar troca de abas durante transferência, encerramento da sessão, diretório sem permissão, nomes Unicode, conflitos e integridade do arquivo final.

## Divisão de painéis

O Windows reorganiza controles de abas do Windows Forms. No portátil, o equivalente é usar dois grupos de abas em um ttk.Panedwindow ou uma estrutura de painéis com sessões independentes. O processo SSH, o terminal e o monitor devem continuar vinculados. O desafio é reorganizar widgets Tk sem destruir o processo que possui a PTY.

**Aceite:** dividir e reunir preserva as duas sessões, o histórico, o foco, os atalhos e as dimensões do terminal após o redimensionamento.

## Editor Senhasegura

O editor Windows ajuda a formatar o campo de usuário do RDP para cenários de gateway. Não é uma integração universal com APIs do fornecedor. No portátil, um formulário pode montar a expressão equivalente e passá-la ao FreeRDP como argumento único. A sintaxe depende da configuração da organização. Os testes devem usar exemplos fictícios confirmados pelo administrador. Tokens temporários ficam fora dos perfis, argumentos persistidos e logs.

**Aceite:** montar e editar o identificador sem perder domínio e destino. Confirmar compatibilidade com o gateway real e preservar os perfis RDP comuns.

## Atualizações

Descobrir uma nova versão e instalar código são operações diferentes. O Windows já consulta versões opcionais no GitHub. O pacote remoto precisa passar pelas verificações de integridade e de assinatura. No Linux, uma integração com repositório APT assinado permite ao sistema atualizar o DEB. No Mac, a atualização deve preservar a assinatura e a notarização do aplicativo e verificar a origem das dependências Python.

**Aceite:** recusar pacote inválido ou de outro editor, preservar perfis e recuperar a versão anterior se a instalação falhar. Começar com notificações de versão nas plataformas portáteis enquanto a cadeia de distribuição assinada não estiver disponível.

## Próximos passos

Homologar o navegador SFTP nas três plataformas. Avaliar transferência de pastas, divisão de painéis e editor Senhasegura nas versões portáteis. O encaminhamento X11 e a distribuição de um servidor X continuam propostas futuras.
