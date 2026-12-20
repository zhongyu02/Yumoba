# Revisão defensiva de segurança • Yumoba 5.13.1

**19/12/2026 · Escopo local.** Revisão de código, configuração, dependências declaradas e empacotamento. A referência principal é o [OWASP Desktop App Security Top 10 (2021)](https://owasp.org/projects/desktop-app-security-top-10?tab=main). O [OWASP Top 10:2025](https://top10.owasp.org/2025/0x00_2025-Introduction/) é voltado a aplicações web e foi usado como complemento para cadeia de fornecimento, integridade e tratamento de falhas. As prioridades abaixo são recomendações de distribuição, não pontuações CVSS.

**Decisão recomendada:** manter como pré-lançamento até verificar assinaturas, procedência das dependências e testes nativos. Sem teste de intrusão, auditoria dos binários de terceiros, inspeção do tráfego real ou homologação de servidores. Uma CVE em outro produto não se transfere pelo nome de um recurso.

## Comparação com avisos públicos do MobaXterm

A [Mobatek documenta correções no histórico oficial](https://mobaxterm.mobatek.net/download-home-edition.html). Os avisos se referem a componentes ou versões históricos. Não descrevem todas as versões atuais.

| Aviso e tema | Aplicabilidade ao Yumoba | Controle ou ação recomendada |
|---|---|---|
| [CVE-2019-25741](https://nvd.nist.gov/vuln/detail/CVE-2019-25741), importação de sessões no MobaXterm 12.1 | O Yumoba aceita favoritos INI no Windows. O leitor é próprio em C# e a falha nativa específica não foi demonstrada. | O importador principal limita o arquivo a 32 MiB e valida perfis. Os dois leitores passaram a aplicar limites comuns de linha, campos e quantidade. Revise as sessões antes de conectá-las. |
| [CVE-2026-11879](https://nvd.nist.gov/vuln/detail/CVE-2026-11879), CVE-2026-11967 e CVE-2026-6421, carregamento de bibliotecas | Os módulos citados pela Mobatek não são redistribuídos. Existe dependência de DLL externa no Windows. A mesma falha não foi confirmada. | Shell.Preparar usa caminho definido para libssh2 e LoadLibraryEx. Verificar procedência e permissões do Git, dependências transitivas e carregamento nas imagens suportadas. Não distribuir DLL avulsa. |
| CVE-2026-25866, caminho de editor personalizado | O seletor de editor descrito pelo fornecedor não foi identificado. A inicialização de clientes externos continua relevante. | Revisar executáveis permitidos e diretórios confiáveis. O cliente portátil resolve os programas em caminhos predefinidos. Validar permissões locais. |
| CVE-2025-0714, proteção de dados no MobaXterm | O formato citado não é o usado no Yumoba. No Windows os perfis usam DPAPI, no portátil usam AES-GCM com scrypt. Isso não certifica o armazenamento. | Testar recuperação, senha incorreta e integridade. Manter cópias antigas protegidas e retirar as desnecessárias conforme a política de retenção. |
| CVE-2022-38336, identidade do servidor SFTP | Há uma função equivalente. O painel integrado usa a sessão autenticada da aba. O perfil SFTP externo mantém confiança própria no OpenSSH. A falha específica não foi constatada. | No portátil a opção StrictHostKeyChecking=ask é explícita. No Windows revisar a política do OpenSSH externo. Validar primeira conexão e recusa de chave alterada em ambiente de teste. |
| CVE-2023-48795, Terrapin, transporte SSH | Depende dos clientes e servidores usados. O MobaXterm atualizou o motor derivado do PuTTY. Não se pode concluir proteção de toda sessão pelo número de versão do Yumoba. | A DLL observada indica 1.11.1, cuja [nota da libssh2](https://libssh2.org/changes.html) inclui strict KEX. Verificar também os binários efetivamente carregados, as [correções do OpenSSH](https://www.openssh.org/releasenotes.html) e o suporte do servidor. |
| CVE-2023-38545, curl | A distribuição examinada não inclui curl. O atualizador usa APIs do .NET. | Verificar bibliotecas transitivas no inventário de cada sistema e manter as ferramentas externas atualizadas. |

## Registro de controles e ações

| OWASP Desktop | Alteração na 5.13.1 | Evidência e risco residual |
|---|---|---|
| DA1 e DA6 | Leitores de INI compartilham limites. O portátil verifica campos antes de iniciar clientes externos. | SegurancaQA e test_portable cobrem entradas sintéticas. Revisar sessões importadas e destinos continua necessário. |
| DA2, DA3 e DA4 | O portátil recusa links simbólicos da base e da trava ao abrir e limita o arquivo. Os logs não incluem campos arbitrários. | A proteção do Windows continua vinculada à conta. Ativar senha mestra e testar restauração. |
| DA5 e DA6 | Monitoramento pode ser desativado por perfil SSH. | Validar a política do servidor e a ausência do canal adicional em conexão real com a opção desligada. |
| DA7 | Verificação de identidade pedida explicitamente aos clientes OpenSSH externos. | Confirmar certificados e impressões digitais por canal independente. |
| DA8 e DA9, A03 e A08 do OWASP 2025 | O atualizador Windows exige assinatura válida com o mesmo certificado nas duas versões. pyte tem versão fixa e cryptography tem intervalo delimitado. | O pacote sem assinatura foi recusado. Ainda faltam o teste positivo com assinatura real, assinatura das distribuições, hashes de todas as dependências e inventário por sistema. |
| DA10, A09 e A10 do OWASP 2025 | Registro local com códigos fixos e rotação em torno de 128 KiB. | A cobertura é parcial. Definir retenção, permissões e resposta a incidentes na organização. |

Veja o [procedimento de segurança](SECURITY.md) para execução e validação dessas medidas. Este relatório não confirma publicação nem homologação nativa.

## Critérios de saída

1. Registrar resultados nativos Windows, Debian e macOS Intel e ARM. Verificar instalação, atualização, retorno, sessão SSH e encerramento do coletor com perfis fictícios.
2. Testar RDP com política de certificado e clipboard habilitado e desabilitado. Conferir que SFTP, RDP e túneis independentes não disparam o coletor.
3. Conferir dependências e assinaturas fora do canal de download. Guardar evidências sem nomes, endereços reais ou segredos.
4. Testar a recuperação da base local antes de remover backups. Verificar que os instaladores excluem perfis, relatórios privados e arquivos do desenvolvedor.
5. Repetir a revisão a cada mudança de versão, biblioteca, cliente externo ou processo de instalação.

Os itens desta seção são critérios de homologação. O relatório não declara que todos foram executados. Consulte também [SECURITY.md](SECURITY.md).
