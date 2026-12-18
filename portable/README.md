# Yumoba para Linux e macOS

Prévia em Python 3.11+ com Tk, pyte e cryptography. SSH e SFTP usam o OpenSSH em abas. Local, Remoto e SOCKS5 abrem túneis em abas, com escuta limitada ao loopback pelo cliente. Um servidor SSH pode aplicar sua própria política de encaminhamento. Em SSH, preencha escuta, destino e porta para adicionar um encaminhamento local à conexão. Feche a aba para terminar o processo.

RDP requer FreeRDP 3 e abre uma janela independente. Use um certificado confiável com nome correspondente ao servidor. O cliente recusa certificados não confiáveis. O usuário RDP é passado literalmente, inclusive com @ e colchete final. A senha segue pela entrada padrão do cliente e não fica salva. A janela RDP pode continuar aberta ao sair do Yumoba. No SSH use o agente de chaves ou autentique no terminal. Não use segredos nos campos de identificação.

## Linux

Em Debian com Python 3.11 ou mais recente, instale o .deb com apt install ./nome-do-pacote.deb usando o caminho real e permissões administrativas. Instale também freerdp3-x11 para RDP com X11 ou XWayland. Execute yumoba. As linhas 5 e 6 usam o mesmo lançador e não podem ficar instaladas juntas pelo apt.

## macOS

Use Python 3.11+ com Tk para a arquitetura do Mac, Intel ou Apple Silicon. O pacote depende do Python local. Não é um binário universal autônomo. Para RDP instale FreeRDP 3 com suporte a SDL, por exemplo via Homebrew. Extraia o ZIP, inspecione Preparar.command e execute-o na pasta extraída antes de mover Yumoba.app. Esse script instala dependências via pip em ~/Library/Application Support/Yumoba/runtime. A aplicação não tem assinatura nem notarização. Não desative as proteções do macOS.

## Desenvolvimento

Em ambiente virtual execute python3 -m pip install -r requirements.txt e python3 yumoba.py. Use python3 -m unittest -v em sessão gráfica e python3 package.py para gerar ZIP macOS e DEB. Em Linux, com appimagetool e ARCH definidos para a máquina alvo, python3 package.py --appimage também produz um AppImage que requer as dependências Python do sistema. Não há runtime embutido. Os testes com PTY precisam de um sistema POSIX.

## Cofre

Cada linha de versão possui cofre próprio. A senha mestra é obrigatória, sem recuperação. O cliente usa scrypt e AES-GCM. O arquivo profiles.ymp e a cópia anterior profiles.bak ficam em ~/.local/share/Yumoba/v5 ou ~/Library/Application Support/Yumoba/v5. Na linha 6 a pasta é v6. Preserve ambos ao restaurar o backup. Não há importação automática do DPAPI, do INI do MobaXterm ou da outra versão. Nunca adicione perfis ao Git.

## Limites desta prévia

Os pacotes foram montados e inspecionados no Windows. Valide em cada sistema a instalação, a autenticação, a PTY, o redimensionamento, os túneis, a tela cheia e a saída antes de distribuir. A interface de terminal exibe texto sem todas as cores, atalhos e recursos avançados do Windows. Não há RDP incorporado em aba, divisão de painéis ou múltiplos encaminhamentos na mesma sessão.

## Área de transferência

RDP exige ativar o compartilhamento no perfil e reconectar. No terminal use Ctrl+Shift+C e Ctrl+Shift+V ou o menu de contexto. No Mac use Command+C e Command+V. Sem seleção Ctrl+C interrompe. A colagem remove quebras finais e pede confirmação para quebras internas e tabulações.
