# Cliente portátil do Yumoba

Use apenas o pacote do seu sistema. O manual completo está em README.md do repositório.

- Linux Debian/Ubuntu compatível — instale o DEB pelo apt. Use Python 3.11+, Tk, pyte, cryptography e OpenSSH. Execute yumoba como usuário comum.
- macOS — extraia o ZIP, mova Yumoba.app para Aplicativos e abra. Instale antes Python 3.11+ com Tk. Confirme a preparação do ambiente virtual pelo aplicativo. São necessários pacotes binários compatíveis e acesso à rede no primeiro preparo.
- RDP abre o FreeRDP 3 em janela própria. No Mac é necessário um cliente SDL compatível. SSH e SFTP usam OpenSSH. A senha do RDP é pedida em cada conexão.
- A opção de monitoramento do perfil pode ser desmarcada antes de conectar. Com ela ativa, cada aba SSH tenta abrir outro canal na conexão existente para consultar /proc, df e awk em servidores Linux a cada três segundos. O monitor apresenta RAM e swap em GB, usuário conectado, hostname e volumes /u01 e /u02 quando existem. A política do servidor pode impedir a coleta.
- A senha mestra protege perfis locais e não pode ser recuperada pelo programa. Faça backup de profiles.ymp e profiles.bak em ~/.local/share/Yumoba/v6 no Linux ou ~/Library/Application Support/Yumoba/v6 no Mac.
- Encerre sessões antes de atualizar. Os portáteis não usam o atualizador interno do Windows. A linha de produção e a de testes conflitam no mesmo lançador Linux.

## Arquivos por sessão

Abra uma conexão SSH para navegar na pasta remota. Use Subir, Atualizar ou o campo de endereço para navegar. Enviar e Baixar transferem um arquivo comum de cada vez para um nome livre. O envio por arrastar depende de TkDND. Renomear e Nova pasta atuam diretamente no servidor. O navegador e a coleta de métricas podem ser configurados separadamente no perfil. O painel espera a autenticação SSH terminar antes de carregar e mantém o destino isolado por aba. Se o servidor negar SFTP, use o terminal e consulte o administrador.

Os ícones de protocolo e de arquivo são desenhos originais do Yumoba, renderizados localmente. A árvore marca sessões abertas com um ponto verde; o navegador diferencia pastas, texto, código, scripts, imagens, arquivos compactados e pacotes. O estilo usa sinais visuais familiares em clientes SSH, sem incorporar os arquivos proprietários do MobaXterm nem depender de favicons de sites.

Os ícones do navegador são desenhos originais do Yumoba, renderizados localmente. Não incorporamos favicons, fontes de ícones ou imagens de terceiros; não há licença externa de ícones a atribuir.
