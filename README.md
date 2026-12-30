# Yumoba

O Yumoba reúne conexões SSH, SFTP e RDP para quem administra servidores a partir do Windows, Linux ou macOS. Você pode organizar os destinos em perfis, abrir terminais em abas, transferir arquivos pelo painel SFTP e acompanhar o uso de recursos de cada servidor Linux enquanto trabalha. Ícones por protocolo e por tipo de arquivo facilitam reconhecer conexões abertas, pastas, scripts, imagens e pacotes.

**Versão 7.1.2.** O pacote Windows inclui o cliente nativo Yumoba v7. Os pacotes Linux e macOS incluem o cliente portátil. Os executáveis são compilados localmente e não têm assinatura de fornecedor.

[Escolher o pacote](#escolher-o-pacote) · [Instalar](#instalar) · [Primeira conexão](#primeira-conexão-ssh) · [Arquivos SFTP](#arquivos-sftp) · [Privacidade](#privacidade-e-backup) · [Resolver problemas](#resolver-problemas)

**Instalação** · [Windows](#windows-x64) · [Linux](#linux-com-pacotes-debian) · [macOS](#macos) · [Primeira conexão](#primeira-conexão-ssh)

## Novidades da versão 7.1.2

No Windows, o ícone escolhido em **Exibir → Personalizar** também é enviado à barra de tarefas. O aplicativo informa o motivo de falhas na consulta ao GitHub. O botão **Atualizar** só aparece quando há um instalador mais recente com tamanho e SHA-256 disponíveis.

No Windows, o painel **Sessões** se oculta quando a conexão SSH ou RDP é estabelecida na aba visível. Use **Ctrl+B** ou **Sessões** para reabri-lo. O painel SFTP continua disponível.

O instalador do Windows cria atalhos e permite iniciar o Yumoba com o Windows. Em **Exibir → Personalizar → Ícones da interface**, escolha Bootstrap ou Windows e ajuste os ícones de cada ação. Aplique e reinicie o Yumoba.

No Windows, use **Exibir → Personalizar** para escolher entre oito temas e seis ícones, ajustar a fonte e o tamanho dos menus, abas e janelas, mudar o espaçamento das sessões e selecionar a cor de destaque. A fonte do terminal é independente. O cliente portátil oferece Personalizar na barra lateral. O inglês é parcial. Após o encerramento SSH, **R** reconecta e **Q** fecha a aba ou retorna ao servidor anterior. A versão Windows encerra sessões SSH inativas após 30 minutos. Mantenha o executável, o arquivo de configuração, as DLLs e a pasta Assets juntos.

## SSH em cadeia

Na sessão SSH, use Ctrl + Shift + J ou digite ssh usuario@destino em um prompt simples. O Yumoba abre o destino detectado na mesma aba via gateway; diagnóstico e SFTP acompanham a nova máquina. Ao encerrar o SSH interno, os painéis retornam ao host anterior. A senha digitada pode ser salva no cofre criptografado da sessão de origem após a solicitação.

No Windows, use Conectar aqui para informar ou corrigir o destino. O comando SSH simples digitado no terminal também atualiza os painéis sem confirmação adicional. Para seguir a pasta do Bash, clique com o botão direito no prompt vazio e escolha Seguir pasta do Bash no SFTP.

No Linux e no macOS, o cliente usa OpenSSH com ProxyJump. A sincronização de diretório por OSC 7 é específica do cliente Windows.

## Escolher o pacote

Para baixar, clique no nome do pacote na tabela. No GitHub, escolha **Download raw file** na página do arquivo. Se você já tem uma cópia do repositório, abra a pasta `Instaladores`.

| Sistema | Arquivo da versão 7.1.2 | O que abrir |
|---|---|---|
| Windows x64 | [Yumoba-Setup-7.1.2-x64.exe](Instaladores/Yumoba-Setup-7.1.2-x64.exe) | Execute o instalador por usuário |
| Windows x64 portátil | [Yumoba-7.1.2-Windows-x64.zip](Instaladores/Yumoba-7.1.2-Windows-x64.zip) | Extraia a pasta inteira e execute `Yumoba-v6.exe` |
| Debian ou Ubuntu compatível | [yumoba_7.1.2_all.deb](Instaladores/yumoba_7.1.2_all.deb) | Instale o pacote pelo APT |
| macOS Intel ou Apple Silicon | [Yumoba-7.1.2-macOS.zip](Instaladores/Yumoba-7.1.2-macOS.zip) | Extraia e mova `Yumoba.app` para Aplicativos |

### Conferir os arquivos

Os valores abaixo correspondem aos quatro arquivos desta revisão. A instalação em Linux e macOS ainda aguarda validação nos próprios sistemas.

```text
0bcdd48bde4488bfdbac54d648d1dace1630ac47fb6639f4d2f102487799f995  Yumoba-7.1.2-Windows-x64.zip
7b23c5c61fdcbb2bf3202cc34182b836e3c1fc48ed1af995e7badfa2f801d5d2  Yumoba-7.1.2-macOS.zip
e8fc5b9ce4926d7fef1bcb13e9f17187fda71945470f4f00a5987157749662d9  yumoba_7.1.2_all.deb
da42f659753c6709048cf67038267a60f0679cfd7405621726ae855bbba9620d  Yumoba-Setup-7.1.2-x64.exe
```

Confira a procedência antes de executar qualquer arquivo. Compare o resultado do comando do seu sistema com o SHA-256 publicado por um canal confiável. Interrompa a instalação se os valores divergirem. Um arquivo de hashes recebido junto com o pacote, sozinho, não comprova quem produziu o aplicativo.

Se estiver atualizando, [faça uma cópia dos perfis](#privacidade-e-backup) antes de continuar.

## Instalar

Siga apenas a seção do seu sistema. Execute os comandos um por vez e pare se aparecer um erro. Nos exemplos, os arquivos estão em `Downloads`. Se você clonou o projeto, abra o terminal em `Instaladores` e pule o comando `cd`.

### Windows x64

**Instalador** — Confira o SHA-256 com `Get-FileHash .\Yumoba-Setup-7.1.2-x64.exe` e os requisitos dos passos 1 e 2. Execute o instalador e selecione os atalhos. Se ativar o PATH, abra um novo terminal e digite `yumoba`. Para alterar as opções, execute o instalador novamente. Para remover, procure Yumoba em **Configurações → Aplicativos → Aplicativos instalados**. Os perfis são preservados.

**Versão portátil e requisitos do Windows**

1. Confira se o .NET Framework 4.8 está instalado. Para SSH integrado, instale o [Git for Windows](https://gitforwindows.org/) para o usuário atual. O Yumoba procura a biblioteca em `%LOCALAPPDATA%\Programs\Git\ucrt64\bin\libssh2-1.dll`.
2. Para SFTP e túneis externos, verifique o recurso **Cliente OpenSSH** do Windows. Para RDP, é necessário o controle da Área de Trabalho Remota do Windows.
3. No Explorador de Arquivos, abra a pasta do download. Digite `powershell` na barra de endereço e pressione **Enter**. Execute o comando abaixo e compare o campo `Hash` com o valor fornecido pelo distribuidor do ZIP Windows.

```powershell
Get-FileHash -Algorithm SHA256 .\Yumoba-7.1.2-Windows-x64.zip
```

4. No Explorador de Arquivos, clique com o botão direito no ZIP, escolha **Extrair tudo** e abra `Yumoba-v6.exe`. Mantenha a pasta `Assets` ao lado do executável.
5. O Yumoba v7 é o cliente Windows nativo. Ele usa perfis locais protegidos pelo Windows e não importa arquivos de sessão incluídos no pacote.
6. Na janela principal, abra **Ajuda → Sobre e atalhos** para conferir a versão. Em **Ferramentas → Senha mestra**, configure a proteção adicional dos perfis.

### Linux com pacotes Debian

1. Use uma distribuição que ofereça Python 3.11 ou superior, Tk, pyte, cryptography e OpenSSH. O APT resolve as dependências do DEB. O pacote não se destina a distribuições que usam apenas RPM.
2. Abra o terminal na pasta do download. Confira o hash e as informações do pacote.

```sh
cd "$HOME/Downloads"
sha256sum yumoba_7.1.2_all.deb
dpkg-deb --info ./yumoba_7.1.2_all.deb
```

3. Compare a primeira saída com o [SHA-256 do DEB](#conferir-os-arquivos). No resultado de `dpkg-deb`, procure `Package: yumoba7`, `Version: 7.1.2-1` e `Architecture: all`. A indicação `all` significa que o pacote contém scripts. Sua distribuição ainda precisa oferecer as bibliotecas exigidas.
4. Com autorização administrativa, atualize a lista de pacotes e instale o aplicativo. Leia as alterações propostas pelo APT antes de confirmar. As linhas 5 e 6 usam o mesmo lançador e não podem ser instaladas simultaneamente pelo APT.

```sh
sudo apt update
sudo apt install ./yumoba_7.1.2_all.deb
dpkg-query -W yumoba7
```

5. A consulta deve mostrar `yumoba7` e `7.1.2-1`. O prefixo `./` indica um arquivo local. Se o APT não encontrar o DEB, confira a pasta com `pwd` e o nome com `ls *.deb`. Se faltarem dependências, confira as versões disponíveis com `apt policy python3 python3-tk python3-cryptography python3-pyte openssh-client`. Evite forçar a instalação.
6. Se precisar de RDP, instale FreeRDP 3 com um cliente gráfico compatível. Em distribuições que oferecem o pacote para X11 ou XWayland, use `sudo apt install freerdp3-x11`.
7. Abra **Yumoba** pelo menu de aplicativos ou execute `yumoba` sem sudo. Na primeira abertura, crie e confirme uma senha mestra com pelo menos 12 caracteres. Ao concluir, a janela inicial deve exibir a lista de conexões.

### macOS

1. Instale [Python 3.11 ou superior com Tk](https://www.python.org/downloads/macos/) compatível com o Mac. No Terminal, entre na pasta do download, verifique o hash e confirme se o Python encontra o Tk.

```sh
cd "$HOME/Downloads"
shasum -a 256 Yumoba-7.1.2-macOS.zip
PATH="/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin" python3 -I -c 'import sys, tkinter; print(sys.version, tkinter.TkVersion)'
```

2. Compare o primeiro resultado com o [SHA-256 do ZIP](#conferir-os-arquivos). O segundo comando deve mostrar a versão do Python (3.11 ou posterior) e a do Tk. Se aparecer `No module named '_tkinter'`, instale uma distribuição de Python com Tk e repita a verificação. O comando usa os mesmos diretórios de busca do aplicativo.
3. No Finder, clique duas vezes no ZIP. Arraste **Yumoba.app** para **Aplicativos**. Abra a cópia em **Aplicativos** com dois cliques. Se o macOS bloquear a execução, consulte o administrador ou aguarde uma distribuição assinada e notarizada.
4. No primeiro uso, escolha **Instalar** para preparar as dependências. O aplicativo cria um ambiente em `~/Library/Application Support/Yumoba/runtime-7.1.2` e usa pip para obter pacotes binários. O preparo requer acesso à rede e pacotes compatíveis com sua arquitetura e versão do Python. **Cancelar** interrompe o preparo.
5. Se o preparo falhar, confira o acesso à internet e repita o teste do Python. Para ver detalhes, abra o Terminal e execute `/Applications/Yumoba.app/Contents/MacOS/Yumoba`. Se precisar de ajuda, informe o erro sem incluir dados pessoais.
6. Crie e confirme uma senha mestra de pelo menos 12 caracteres. A janela principal deve apresentar a lista de conexões.
7. Para RDP, instale FreeRDP 3 com cliente SDL. O aplicativo procura executáveis em diretórios conhecidos, incluindo `/opt/homebrew/bin`, `/usr/local/bin` e `/usr/bin`.

## Mostrar e ocultar sessões no Windows

Os controles da janela ficam à direita dos menus na barra única. Arraste pelo espaço livre ou dê dois cliques para maximizar e restaurar.

Com uma aba SSH ou RDP aberta, clique em **Ocultar** ao lado do **+** no topo do painel esquerdo. Para voltar, clique em **Sessões** à esquerda de **Início**. **Ctrl+B** alterna o painel e mantém a conexão selecionada. Em tela cheia, pressione **F11** para voltar às abas.

## Primeira conexão SSH

Use um servidor ao qual você tenha autorização de acesso. Os valores abaixo são fictícios. Substitua-os pelos dados fornecidos pelo administrador.

1. Clique em **Nova sessão** no Windows ou **+ Nova** no Linux e macOS. Selecione **SSH**.
2. Dê um nome ao perfil, por exemplo `Laboratório`. Preencha servidor, porta e usuário. Um exemplo de formato seria `linux.example.org`, porta `22` e usuário `demo`.
3. Se usar uma chave privada, selecione o arquivo local. Caso contrário, utilize o método de autenticação permitido pelo servidor. Mantenha credenciais fora do nome do perfil.
4. Se o servidor não permitir coleta de métricas, desmarque a opção de monitoramento antes de conectar. No Windows, ela fica em **Terminal**. No Linux e no Mac, fica no editor do perfil SSH.
5. Salve o perfil e abra-o com dois cliques. No primeiro acesso, compare a impressão digital da chave do servidor com o valor informado pelo administrador por outro canal. Se houver divergência, cancele.
6. Quando o terminal abrir, execute `hostname` em um servidor Linux. Confira se o nome retornado corresponde ao servidor esperado. Para encerrar a sessão, use `exit`.

### Entender o rodapé

Cada aba SSH monitora o destino atual detectado na cadeia. O rodapé exibe CPU, memória, partição raiz, tráfego de rede, swap, carga média, tarefas, tempo ligado e duração da sessão. Use as setas para ver os indicadores que não cabem na janela.

A coleta usa um segundo canal da conexão SSH. A cada três segundos, consulta os contadores do Linux com /proc, awk e df. CPU e rede precisam de duas amostras. Os valores percentuais recebem destaque amarelo a partir de 75% e vermelho a partir de 90%.

Quando abrir outro SSH por dentro do terminal, o monitor e o SFTP acompanham esse destino e retornam ao host anterior ao sair.

## Arquivos SFTP

Cada aba SSH abre um navegador de arquivos no lado esquerdo. Confira o servidor indicado no cabeçalho antes de transferir. O painel usa um canal SFTP da sessão autenticada. O navegador portátil espera a autenticação SSH terminar antes de carregar; cada aba mantém seu próprio servidor e diretório. Uma conexão iniciada por dentro do terminal ou o comando cd não alteram a pasta exibida no painel.

1. **Navegar** — dê dois cliques em uma pasta, cole um caminho absoluto no campo de endereço e pressione Enter ou use **↑** para subir um nível. **↻** atualiza a lista. As colunas mostram nome, tamanho e permissões em formato numérico quando fornecidas pelo servidor.
2. **Enviar** — clique em **Enviar**, escolha um arquivo do computador e confirme o nome que ele terá na pasta remota. No Windows também é possível soltar um arquivo sobre a lista. No Linux e no Mac, arrastar para o painel depende da extensão TkDND disponível no sistema. O botão Enviar funciona sem essa extensão.
3. **Baixar** — selecione um arquivo e clique em **Baixar**, ou dê dois cliques no arquivo. Escolha um caminho novo no computador. Não abra automaticamente conteúdo recebido de um servidor desconhecido.
4. **Organizar** — use **+ Pasta** ou **Nova pasta** para criar um diretório. Para mudar um nome, selecione o item e clique em **Renomear**. O painel pede um nome livre. Não há opção de excluir arquivos.
5. **Acompanhar** — confira os bytes transferidos e a barra de progresso. Use **Cancelar** e aguarde o resultado antes de fechar a aba. A operação pode aguardar uma resposta do servidor. Uma interrupção da rede pode deixar um arquivo temporário com o padrão .yumoba-*.part.
6. **Recolher** — use o botão lateral com a ponta de seta para ganhar espaço no terminal. No Windows, o botão **SFTP** em uma aba SSH ativa também reabre o painel. Em uma janela estreita ele pode começar recolhido.

A opção **Abrir navegador SFTP ao conectar** fica em **Terminal** no perfil SSH do Windows e no editor de conexões do Linux e macOS. O monitoramento tem sua própria opção. Salve e reconecte para aplicar. Desligar a visualização pela seta não encerra o canal.

O navegador transfere um arquivo comum por vez e por aba. Não faz cópia recursiva, transferência direta de links simbólicos nem substituição intencional de arquivos. Listagens acima de 10.000 itens podem ser recusadas. Use o campo de endereço para abrir uma pasta menor. Nomes incompatíveis com UTF-8 ou que contenham separadores ou controles podem não aparecer.

Se o servidor ou o gateway bloquear o subsistema SFTP, o terminal pode continuar funcionando. Confirme com o administrador se o perfil permite canais adicionais. Para tentar novamente, use **Atualizar**. Um perfil SFTP independente usa o cliente externo e pode solicitar outra autenticação. Os ícones do painel são desenhos originais renderizados pelo Yumoba; nenhum favicon ou pacote de ícones de terceiros é incorporado.

## Outros recursos

| Para fazer isto | Como usar |
|---|---|
| Conectar a uma área de trabalho remota | Crie um perfil RDP, informe destino, usuário e porta, geralmente 3389. Confira o certificado. No Windows a sessão abre em aba. No Linux e no Mac abre em janela do FreeRDP. |
| Copiar texto entre máquinas | O RDP ativa o compartilhamento por padrão, inclusive nos perfis antigos. Desative antes de conectar a destinos não confiáveis. Políticas do servidor podem bloquear a transferência. |
| Transferir arquivos | Abra a aba SSH e use o [painel de arquivos](#arquivos-sftp). No Windows, **Ferramentas → SFTP externo** mantém a opção independente. |
| Encaminhar uma porta | Escolha um túnel local, remoto ou SOCKS5. Confirme as portas, o destino e as permissões do servidor. Feche o túnel quando terminar. |
| Ver dois terminais lado a lado | No Windows, abra duas sessões SSH e use **Ctrl+Shift+D** para dividir ou reunir os painéis. |
| Configurar um gateway Senhasegura | No Windows, abra o editor de RDP e use a guia **Senhasegura**. Confirme a sintaxe com o administrador da organização. Digite tokens temporários apenas no prompt de autenticação. |
| Migrar favoritos do MobaXterm | No Windows, selecione **Sessões → Importar sessões do MobaXterm**. Escolha um INI confiável e revise os perfis importados. Configure chaves e credenciais separadamente. |

No terminal SSH, use **Ctrl+Shift+C** para copiar e **Ctrl+Shift+V** para colar. No Mac, também é possível usar **Command+C** e **Command+V**. Confira o conteúdo antes de aceitar colagens multilinha. **F11** alterna a tela cheia.

### Para quem vem do MobaXterm

O Yumoba inclui o painel SFTP e o monitoramento por aba nos três sistemas. A edição Windows também tem editor de destinos Senhasegura. O [MobaXterm](https://mobaxterm.mobatek.net/documentation.html) oferece um servidor X integrado. O Yumoba ainda não inclui esse recurso. Veja a [comparação de arquitetura](ARQUITETURA.md).

## Privacidade e backup

O aplicativo não exige uma conta própria do Yumoba. Os perfis ficam no computador. As conexões usam a rede, assim como a instalação de dependências e a consulta opcional de versões no GitHub. Pastas sincronizadas por serviços de nuvem seguem as políticas desses serviços.

| Plataforma | Pasta dos dados da versão 5 | Arquivos a preservar |
|---|---|---|
| Windows | `%LOCALAPPDATA%\Yumoba\v6` | `perfis.xml` e `perfis.xml.bak` |
| Linux | `~/.local/share/Yumoba/v6` | `profiles.ymp` e `profiles.bak` |
| macOS | `~/Library/Application Support/Yumoba/v6` | `profiles.ymp` e `profiles.bak` |

Feche o programa e copie os dois arquivos para armazenamento protegido. Guarde também as chaves SSH em local seguro. No Windows, a proteção da base depende da conta original. No portátil, a senha mestra é obrigatória. Não há recuperação automática da senha.

Para recuperar a base, preserve o arquivo atual, copie o backup para a mesma pasta com o nome do arquivo principal e reabra o aplicativo. Uma cópia antiga pode exigir a senha anterior. Os formatos do Windows e do cliente portátil são diferentes.

A Central de logs fica em Ferramentas no Windows e na barra lateral do portátil. A subpasta logs da base local guarda os endereços dos servidores. Cada arquivo tem limite de 30 MiB. A limpeza automática remove registros sem escrita há mais de 30 dias. Prefira a exportação sem endereços para suporte.

## Atualizar ou remover

No Windows instalado, o Yumoba consulta a última versão pública estável de zhongyu02/Yumoba-GitHub ao abrir e a cada quatro horas. Clique em **Atualizar** para baixar em segundo plano. Aguarde a confirmação e encerre o aplicativo normalmente para instalar. Se a rede bloquear a consulta, verifique a mensagem na barra inferior. O SHA-256 confere a integridade do arquivo, mas não autentica o editor.

- **Windows portátil** — Faça backup dos perfis. Feche o Yumoba e extraia o novo ZIP inteiro. Substitua o executável, a configuração, as bibliotecas e a pasta de recursos da instalação. Abra o novo executável e confira as sessões e os grupos antes de remover a cópia anterior. Para desinstalar, retire os arquivos do programa e seus atalhos. Preserve a pasta de perfis.
- **Linux:** instale o DEB mais recente pelo mesmo procedimento. Para remover o aplicativo, use `sudo apt remove yumoba7`.
- **macOS:** feche o programa e substitua Yumoba.app pela versão verificada. Para desinstalar, mova o aplicativo para a Lixeira. Ambientes Python específicos de versões antigas podem permanecer na pasta de suporte.

A remoção do aplicativo preserva os perfis. Antes de voltar para uma versão anterior, confirme se ela consegue ler a base atual e mantenha o backup correspondente.

## Resolver problemas

| Sintoma | Como proceder |
|---|---|
| A biblioteca SSH não foi encontrada no Windows | Confirme a instalação por usuário do Git e o caminho da DLL indicado acima. Não baixe DLLs avulsas. |
| A chave do servidor mudou | Interrompa o acesso e peça confirmação ao administrador. Preserve o registro de confiança até entender a alteração. |
| O terminal abre, mas as métricas não aparecem | Confira a preferência do perfil e aguarde duas amostras. Verifique com o administrador se o destino é Linux e permite canais adicionais e comandos de coleta. |
| RDP não abre no Linux ou no Mac | Confira a presença do FreeRDP 3, a interface gráfica compatível e o certificado do servidor. |
| A preparação do Mac falhou | Revise a versão do Python, o Tk, o acesso ao repositório de pacotes e a disponibilidade de dependências para a arquitetura. |
| A atualização foi recusada | Preserve a instalação atual. Confira versão, editor e certificado com quem distribuiu o pacote. |

## Suporte e desenvolvimento

Ao relatar um problema, informe a versão, o sistema, a tarefa executada e a mensagem de erro sem dados privados. Para questões de segurança, siga as [orientações de relato reservado](SECURITY.md).

Para compilar ou revisar o projeto, consulte [dependências](DEPENDENCIAS.md), [cliente portátil](portable/README.md), [procedimento de distribuição](RELEASE.md) e [revisão de segurança](REVISAO.md).
