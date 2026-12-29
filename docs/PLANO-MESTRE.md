# Plano mestre do Casillas

**Primeiro documento a ler.** Atualizado em 28/12/2026, com o `dev` até o PR 397. Como o programa é feito: [ARQUITETURA](ARQUITETURA.md).

## Objetivo
Casillas para Windows pronto para distribuir: **Code**, **CAM** e **Assist** num programa só, com o que ele mostra conferido por simulação e provado em peça real.

## Onde estamos
Tudo abaixo foi testado só em simulação e na tela. **Nenhum programa rodou em máquina real.**

| | Funciona | Falta | Detalhe |
|---|---|---|---|
| **Code** | Editor, simulação de fresa, torno e 4º eixo, setup, ciclos, DNC, conta e licença. Acusa rápido no material, também com a peça girada | Acusar a colisão ao abrir direto pelo arquivo (N2). G41/G42 (B5, B6). DNC com cabo e máquina | [code-desktop](produtos/code-desktop.md) |
| **CAM** | Fresa 2D, furação, desbaste 3D (rampa, hélice, camadas), acabamento 3D, resto. Torno a partir de desenho, STEP ou STL. 3+2 e 4º eixo. Na fresa, aviso grave trava o Gerar | DXF espelhado (A8). Peça girar no 3D do CAM (N3). Conferidor no torno | [cam](produtos/cam.md) |
| **Assist** | Sugere operações de fresa e torno, compara estratégias, orçamento de fresa. Usa as ferramentas do banco | Material trocado em um caso (N1). Revisar os dados de corte, que são rascunho | [assist](produtos/assist.md) |

- **Defeitos da auditoria (27/12):** 73 achados, 21 corrigidos. Os 8 críticos estão corrigidos. Dos altos, 5 seguem abertos, 1 está em parte e 1 parado. Depois dela apareceram mais 8 (N1 a N8), 2 deles altos.
- **A lista única de defeitos, com a situação de cada um:** [diagnóstico técnico](auditoria-engenharia-casillas/CAM/11-diagnostico-tecnico.md#situação-dos-achados-em-28122026).
- **Publicado:** a `main` vai até o PR 389, instalador 1.3.0.540. Os PRs 391 a 397 estão só no `dev`. Eles passaram na tela do Windows, e a parte do PR 395 é um teste à parte, que nenhuma tela usa.
- Os arquivos de `produtos/` descrevem até 22/12. Cada um se atualiza na próxima ficha do produto.

## Próximos passos
**A ordem é proposta do Claude e vale quando o Igor aprovar o PR deste plano. Cada passo ainda pede a ordem dele para começar.**

1. **Corrigir N1 e N2:** Assist com material trocado e Code que não acusa a colisão ao abrir pelo arquivo.
2. **Fechar os defeitos altos abertos:** primeiro D2 (configuração do usuário que se perde) e D3 (web publica sem testes); depois A8, B5 e B6.
3. **Publicar:** levar o `dev` para a `main` e completar o texto de novidades para o usuário.
4. **Primeira peça em máquina real:** fresa e depois torno, primeiro no ar, com as peças F1 e T1.
5. **CAM com a peça girada no 3D, etapa 1:** trajetória na face certa e peça girando ao escolher a operação (N3). A etapa 2, com play e ferramenta, vem depois.

## Para distribuir
- [ ] Passos 1 a 4 feitos, com a primeira peça de fresa e a de torno medidas.
- [ ] Conta e licença: entrar já funciona no PC. Falta conferir criar conta, código de ativação e uso sem internet.
- [ ] Instalador: pronto, mas sem assinatura digital, e o Windows mostra aviso. Decidir se assina antes.
- [ ] Licenças de terceiros: fechar as pendências de [LIC-01](transicao/LIC-01-licencas.md).
- [ ] Assist: Igor revisar os dados de corte e das morsas, hoje rascunho.
- [ ] Manual do CAM fresa: Igor revisar.
- [ ] DNC: testar com cabo e máquina, ou avisar que não foi testado.
- [ ] Texto de novidades em dia ([novidades-desktop](novidades-desktop.md), parado em 22/12).

## Parado por decisão do Igor
Só volta quando ele pedir.

| O quê | Desde |
|---|---|
| Conferir batida na morsa e no porta-ferramenta (C5, B17). Até lá o programa diz "não conferido" | 28/12 |
| Code web: não recebe trabalho novo | 27/12 |
| Atualização automática dentro do programa | 23/12 |
| Code avisar que o suporte bate quando o Setup salvo difere do programa | 23/12 |
| Torno em dois lados | 23/12 |

**Sem ordem ainda:** usar as faces exatas do STEP (a ponte em C++ passou no teste) e a trava do Gerar no torno.

## Como manter
- **Todo PR que muda um produto atualiza este plano e a lista de defeitos no mesmo PR.** Defeito corrigido leva o número do PR; defeito novo ganha o próximo N. Mudou uma parte do programa, muda também a ARQUITETURA.
- Este plano fica em até duas páginas. O que saiu daqui está no histórico do GitHub.
- A auditoria é a foto de 27/12: só a situação dos defeitos muda.
- Outros documentos: [decisões](transicao/decisoes.md), [fichas e relatórios](tarefas/), [peças de teste](testes/), [estados antigos](historico/).
