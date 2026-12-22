# FRESA-VALIDAR-01: Validar trabalho na fresa

Aprovada pelo Igor em 22/12, com o plano por fatia. Tamanho M. Base: dev em 1cc8358. Ramo: ajuste-FRESA-VALIDAR-01.

**Objetivo:** dar à fresa o botão Validar que o torno já tem, numa lista única de ✓ e !, sem travar o Gerar e sem mudar o G-code.

## O que o Validar confere
Peça e bruto; zero e fixação; operações completas; ferramentas conferidas com o armário pelo F (nunca pelo T); passe em Z dentro do
comprimento de corte; rotação contra o limite do perfil da máquina; programa (controle, número, G54); G00 no material pela releitura
do G-code gerado; peça × bruto (indicativo); porta-ferramenta como "não conferido" até a CAM-SUPORTE-01.

## Fatias
1. Core: as linhas do Validar, com testes. 2. Programa: G00 no material pela releitura. 3. Tela: botão no grupo Conferir e painel à direita.

**Não pode mexer:** pós-processador, formato dos arquivos, `.casillas-cam`, torno (a não ser a linha do painel, compartilhada) e Assist.
**Testes que podiam mudar:** nenhum; durante a missão o Igor autorizou o banco da F1 (F5 com 12 mm).
