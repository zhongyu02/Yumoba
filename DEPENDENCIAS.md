# Dependências e distribuição

A compilação usa o compilador do .NET Framework e o cliente RDP ActiveX do Windows. A proteção local usa DPAPI e CNG. Nenhum desses componentes do Windows é redistribuído aqui.

O SSH integrado usa [libssh2](https://libssh2.org/) da instalação do Git para Windows. O ambiente de testes usou a versão 1.11.1. A [licença da libssh2](https://libssh2.org/license.html) tem condições de atribuição e redistribuição. A biblioteca não está incluída. Se empacotá-la no futuro, verifique também as dependências transitivas, licenças e avisos da compilação específica.

Os clientes externos ssh e sftp são do OpenSSH do Windows. Confira as [licenças do OpenSSH](https://github.com/openssh/openssh-portable/blob/master/LICENCE). A sessão Bash usa uma instalação externa do Git para Windows. Não há binários dessas dependências no repositório.

Os nomes de produtos de terceiros identificam integrações. O pacote não inclui o MobaXterm ou seus recursos. Revise a procedência do código, marcas e identidade gráfica antes da distribuição pública. Ainda não foi escolhida licença para o código próprio. Este inventário não constitui auditoria jurídica nem varredura de vulnerabilidades.

## Linux e macOS

O cliente usa Python 3.11+, Tk, [pyte](https://pypi.org/project/pyte/), [cryptography](https://cryptography.io/), OpenSSH e [FreeRDP 3](https://www.freerdp.com/). O instalador macOS cria um ambiente virtual e baixa as dependências do Python. O pacote Debian declara dependências do sistema. Não há bibliotecas de terceiros embutidas. As versões permitidas em requirements.txt ainda não estão fixadas por hash. Audite os pacotes efetivamente instalados e suas licenças antes da distribuição.

## Windows 7.0.0

O pacote completo usa build-entra.ps1. O script verifica as assinaturas Microsoft das bibliotecas de runtime-files.txt na instalação local do Git para Windows. Os arquivos necessários ficam no ZIP do Windows. Para executar a versão com conta Microsoft, extraia o ZIP inteiro. O build-v6.ps1 gera a variante sem integração Microsoft usada na validação de CI.
