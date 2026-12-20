# Yumoba 6.13.6

## Alterações

- Windows: cliente nativo com moldura escura, arraste e encaixe da janela no topo do monitor, mantendo o redimensionamento pelas bordas e cantos.
- Windows: Open Sans, ícone Yumoba, Tux para SSH e Windows para RDP.
- Linux e macOS: cliente portátil com terminal SSH, SFTP, túnel e monitoramento de recursos.
- Os pacotes não incluem perfis, sessões, senhas, chaves ou dados de execução.

## Validação

O cliente Windows foi compilado localmente e o pacote inclui somente o executável e recursos públicos. A validação interativa da interface ocorreu em Desenvolvimento. Os testes portáteis rodam no fluxo de preparação de release; os testes em servidores reais seguem dependentes de ambientes de destino autorizados.

## Integridade

Compare o SHA-256 do pacote do seu sistema com `SHA256SUMS.txt`. Os binários são compilados localmente e não têm assinatura de fornecedor.