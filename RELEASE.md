# Yumoba 6.13.7

## Windows

- Use **Ocultar** ao lado do botão **+** no topo de Sessões. Use **Sessões** à esquerda de Início ou **Ctrl+B** para reabrir a lista sem sair da aba SSH ou RDP.
- O controle RDP agora recebe uma fonte em pontos. O editor de sessões reserva espaço para o título e para os botões.
- A atualização mantém os perfis e grupos em `%LOCALAPPDATA%\Yumoba\v6`. A instalação não distribui bases privadas. Faça backup antes de atualizar.

## Linux e macOS

O cliente portátil restaura as barras ao sair da tela cheia. O pacote inclui apenas os recursos de distribuição.

## Validação

Os testes locais no Windows cobriram o editor, a alternância das abas, a inicialização do ActiveX, a área de transferência e o painel SFTP. A autenticação em servidores reais e a execução nativa no Linux e macOS ainda precisam de validação. Os pacotes não têm assinatura de fornecedor. Compare os hashes com uma referência confiável antes de instalar.
