# Revisão de uso do projeto

A análise cobre referências no código e testes locais. Não mede frequência de uso pelos usuários.

| Componente | Evidência e decisão |
| --- | --- |
| Yumoba-v5.cs e Yumoba.ico | Mantidos. build.ps1 usa ambos. O programa Windows abre SSH via libssh2 e RDP via DesktopRdp e ActiveX. |
| OpenSSH e Git Bash | Mantidos. SFTP e túneis independentes iniciam clientes externos. Git Bash só é necessário para o perfil Bash. |
| Importacao e MigrarV5 | Mantidos. A importação manual lê metadados do INI. A migração antiga é condicional à ausência de base própria. A leitura de lote protegido ainda ocorre na inicialização quando há lote. |
| Repositorio, Perfil e Shell | Mantidos. Gerenciam persistência, identidade dos perfis, credenciais, validação, terminal e encaminhamento. Reutilize regras e testes entre plataformas, respeitando o formato de cada cofre. |
| portable/core.py | Chamado pela interface, pelo empacotador e pelos testes. Valida campos, decide comandos e mantém o cofre YMP1. |
| portable/yumoba.py e terminal.py | Interface Tk e terminal POSIX em abas. A interface instancia Terminal para SSH, túneis e SFTP. RDP chama FreeRDP externamente. |
| portable/package.py e requirements.txt | Usados na criação e instalação dos pacotes. O AppImage depende de ferramenta Linux externa. |
| portable/test_portable.py e fluxo manual | Verificam a interface, os comandos, o cofre e a PTY. A execução nativa está pendente. |
| verificar-git.ps1 | Verificação manual de arquivos e padrões no índice. Não é um bloqueio automático do servidor. |
| Avalonia, .NET moderno e REA | Não são dependências da entrega. A porta foi escrita a partir dos fluxos funcionais disponíveis no código. |

## Limpeza validada na linha 6.8.0 e aplicada à linha 5.8.0

- Removido Perfil.Valores, sem referências na aplicação ou nos testes. Integrações próprias por reflexão que dependiam dessa API pública precisam ser ajustadas.
- Perfil.Validar trata endereços, caminhos, portas e usuários. Perfil.Comando é reservado aos processos externos. Foram eliminadas a construção de mstsc.exe e a geração de linha de comando para SSH integrado.
- Mantidos os caminhos externos para SFTP, túneis e perfis externos. A regressão verifica que RDP e SSH integrados não geram comandos e que túneis continuam vinculados ao loopback.
- Importacao.Preparar é chamada pelo laboratório de migração por reflexão. A interface consome lotes, sem produzir um lote novo em seu fluxo normal. Mantenha a compatibilidade enquanto existirem migrações.
- O código da v6, compilações antigas, evidências, imagens de testes, relatórios de análise e arquivos pessoais ficaram fora do pacote. Nenhum desses arquivos é necessário para compilar a v5. Não apague perfis ou cópias antigas sem conferir a migração.

## Pendências

Validar Linux e macOS em ambiente real, autenticação, túneis e encerramento de processos. Falta equivalência para RDP integrado, migração de perfis entre sistemas, senha de sessão salva e divisão de painéis. Antes de divulgar, definir a licença do projeto, revisar dependências transitivas, assinar as distribuições e ativar proteção contra envio de segredos no servidor.
