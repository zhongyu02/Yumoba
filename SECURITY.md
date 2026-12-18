# Segurança e recuperação

Os perfis em %LOCALAPPDATA%\Yumoba\v5\perfis.xml e o backup .bak usam DPAPI CurrentUser, mesmo mantendo a extensão XML. A senha mestra opcional adiciona uma chave derivada com PBKDF2-HMAC-SHA256, 600 mil iterações e salt aleatório de 16 bytes. A ativação e a troca reprotegem os dois arquivos. Guarde a senha fora da máquina. Não existe redefinição sem acesso à base. A senha não substitui o perfil Windows original.

Na primeira importação de uma v6 protegida, a v5 herda sua proteção. Depois as versões são independentes. Uma mudança em uma delas não protege outras bases ou cópias antigas. Se a base principal falhar, feche o programa, preserve os dois arquivos e restaure uma cópia do .bak no lugar do principal, na conta Windows original. Se a troca de senha foi interrompida, os arquivos podem exigir senhas diferentes. Não edite o XML manualmente.

Os favoritos recentes usam identificadores e os registros de confiança SSH guardam impressões digitais separadas. Eles não têm a proteção da senha mestra. Dados abertos podem existir na memória. Sem senha mestra, programas da mesma conta podem descriptografar os arquivos. Não coloque segredos em campos livres, URLs, nomes de perfil ou linha de comando. Recuse certificados RDP inesperados e confira a identidade SSH por outro canal. Abra apenas atalhos confiáveis.

Não envie perfis, lotes, dumps, capturas ou chaves ao Git. Revise o índice e o histórico. O verificador não analisa imagens, histórico nem todos os formatos de segredo. Habilite a [proteção de envio](https://docs.github.com/en/code-security/concepts/secret-security/push-protection) no GitHub. Relate falhas em privado usando dados sintéticos.

Referências técnicas incluem [DPAPI](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata) e [OWASP](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html).

## Linux e macOS

O cofre YMP1 é independente do Windows. Usa AES-256-GCM e scrypt com salt aleatório. Requer senha mestra. Não grava senhas das sessões. Os argumentos dos processos podem exibir servidores e usuários. A saída do terminal pode conter dados privados. Evite compartilhá-la. O cliente depende da configuração local do OpenSSH e do FreeRDP. Veja [o guia](portable/README.md). Não copie o cofre para o Git. Use apenas dependências de origem confiável.

## Compartilhamento

O RDP pode expor a área de transferência ao servidor, inclusive quando a janela está em segundo plano. Só habilite em máquinas confiáveis e evite copiar senhas ou códigos de acesso enquanto estiver conectado. Não habilitamos redirecionamento de discos. A colagem SSH é explícita. Revise o texto antes de confirmar várias linhas.

Transferências YTX1 usam PBKDF2-HMAC-SHA256 com 600 mil iterações, salt e IV aleatórios de 16 bytes, chaves separadas para AES-256-CBC e HMAC-SHA256 e verificação do MAC antes da descriptografia. Não compartilhe o arquivo ou a senha no Git. Esta funcionalidade requer validação independente antes de distribuição ampla.
