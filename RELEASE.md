# Yumoba 6.13.6

## Alterações

- A cadeia SSH atualiza diagnóstico e navegador SFTP para o host de destino na mesma aba.
- Senhas solicitadas por SSH podem ser salvas no cofre criptografado da sessão de origem e reutilizadas quando a impressão digital corresponder.
- O monitor apresenta RAM e swap em GB, usuário conectado, hostname e volumes /u01 e /u02 quando disponíveis.
- Os painéis SFTP acompanham o host conectado e retornam ao anterior ao encerrar o salto.

## Validação

Os testes portáteis executados no Windows passaram. A validação nativa e os testes em servidores reais dependem de Linux/macOS e dos servidores de destino. O executável Windows local foi compilado sem assinatura de fornecedor.