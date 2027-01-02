# Plano mestre do Casillas

**Primeiro documento a ler.** Atualizado em 31/12/2026, com o `dev` até o PR 415 e a `main` igual a ele (PR 416). Como o programa é feito: [ARQUITETURA](ARQUITETURA.md).

## Objetivo
Casillas para Windows pronto para distribuir: **Code**, **CAM** e **Assist** num programa só, com o que ele mostra conferido por simulação e provado em peça real.

## Onde estamos
Tudo abaixo foi testado só em simulação e na tela. **Nenhum programa rodou em máquina real.**

| | Funciona | Falta | Detalhe |
|---|---|---|---|
| **Code** | Editor, simulação de fresa, torno e 4º eixo, setup, ciclos, DNC, conta e licença. Acusa rápido no material, também com a peça girada | DNC com cabo e máquina | [code-desktop](produtos/code-desktop.md) |
| **CAM** | Fresa 2D, furação, desbaste 3D (rampa, hélice, camadas), acabamento 3D, resto. Torno a partir de desenho, STEP ou STL. 3+2 e 4º eixo, com o Z no limite antes de cada giro do 4º eixo e o centro do giro confirmado em cada trabalho, um zero só ou um G5x por lado. Várias fixações na morsa, com M00 entre elas; a sobra passa de uma para a outra com a forma que ficou. Um clique no 3D escolhe a região inteira, com cor por situação. Na fresa, aviso grave trava o Gerar | Duas morsas ao mesmo tempo. Peça girar no 3D do CAM (N3). Conferidor no torno | [cam](produtos/cam.md) |
| **Assist** | Sugere operações de fresa e torno, compara estratégias, orçamento de fresa. Usa as ferramentas do banco. Na peça em STEP ou STL, faceia primeiro e não repete o que uma operação anterior já fez. Lê também bolsão aberto, degrau de um lado, rebaixo com furo e janela passante. Cada região tem nome fixo, o mesmo do CAM, e cada cartão diz o porquê da ferramenta | Revisar os dados de corte, que são rascunho | [assist](produtos/assist.md) |

- **Defeitos da auditoria (27/12):** 73 achados, 28 corrigidos. Os 8 críticos estão corrigidos. Dos altos, 1 segue aberto (D3), 1 está em parte e 1 parado. Depois dela apareceram mais 28 (N1 a N28). Corrigidos: N1, N2, N9 a N12 e N14 a N22. C7 e N16 a N20 entraram no `dev` com o PR 408, e o C8 com o PR 409. N21 e N22 entraram com o PR 410. O N23, achado em 29/12, entrou com o PR 411. O N24, achado no mesmo dia, entrou com o PR 412 (SOBRA-FIXACAO-01), sem o teste no `.exe`, dispensado pelo Igor. O N25 (painel Posição parado durante o movimento), achado pelo Igor em 31/12, está corrigido no CODE-TELA-01, que também pôs os botões da vista dentro do gráfico do Code. Falta o teste no `.exe`. N26 (raio e chanfro fora do desbaste no torno) e N27 (painel do torno sem rpm e mm/rot), achados pelo Igor em 01/01, estão corrigidos no TORNO-CANTOS-01, sem conferência na tela, dispensada por ele. O N28 (`CHF=`, `RNDM=`, `FRC=` e `FRCM=` do Siemens) segue aberto.
- **A lista única de defeitos, com a situação de cada um:** [diagnóstico técnico](auditoria-engenharia-casillas/CAM/11-diagnostico-tecnico.md#situação-dos-achados-em-28122026).
- **Publicado em 30/12:** a `main` recebeu o `dev` até o PR 413 no PR 414. O Code web parou de simular nessa publicação; o conserto (WEB-CULTURA-01, PR 415) foi para a `main` no PR 416, e a web voltou a simular. Instalador atual: `code-v1.3.0.544`.
- **Publicado sem teste na tela do Windows:** PRs 411 e 412, dispensados pelo Igor.

## Próximos passos
**Ordem aprovada pelo Igor em 29/12/2026. Cada passo ainda pede a ordem dele para começar.**

1. **Corrigir o que dá programa ou conferência errada,** um PR cada:
   - **Lote A:** material trocado no Assist (N1), erro que o Code não mostra ao abrir pelo arquivo (N2), DXF espelhado (A8) e proteção do `config.json` (D2). **Pronto no PR 399, testado na tela e no `dev`.**
   - **Lote B1:** Z no limite antes de cada giro do 4º eixo (A5), texto do zero no cilindro (A10), G41 para G42 sem G40 (B5), rasgo ou degrau menor do que a fresa permite (B6) e, na morsa, "não conferido" no Assist (C5). **Pronto no PR 400, testado na tela e no `dev`.**
   - **Lote B2:** centro do giro guardado e confirmado em cada trabalho, zero no centro do giro e conferência da quina (fecha o que falta do A5 no 4º eixo). Imagem aprovada em 29/12 (`docs/mockups/B2.png` e `B2b.png`). **Pronto no PR 401, testado na tela e no `dev`.** O teste achou mais dois defeitos (N9 e N10), corrigidos no PR 402.
2. **Vários zeros num programa só,** pedido pelo Igor em 29/12. O trabalho passa a ter lados, cada um com seu G5x, um PR por etapa:
   - 4º eixo: um zero só com o giro calculado, ou um G5x por lado. Imagem aprovada em 29/12 (`docs/mockups/ZEROS.png` e `ZEROSb.png`). **Feito (CAM-ZEROS-01, PR 403), com teste no `.exe` em 29/12.**
   - Uma morsa, várias fixações com M00: Z no limite, mesa na posição de parada do perfil (`G0 G53 Y0`), e cada fixação começa com o que sobrou da anterior. Imagem aprovada em 29/12 (`docs/mockups/FIXACOES.png` e `FIXACOESb.png`). **Feito (CAM-FIXACOES-01, PR 404), com teste no `.exe` em 29/12.**
   - Sobra com a forma real entre as fixações, no CAM: o bolsão da fixação 1 aparece de lado na 2. **Feito (CAM-FIXACOES-02, PR 405).**
   - Peça girando no Code a cada M00, pela linha de comentário que o CAM grava no programa. Imagem aprovada em 29/12 (`docs/mockups/CODE-M00.png` e `CODE-M00b.png`). **Feito no mesmo PR (CAM-FIXACOES-02).** Teste no `.exe` feito em 29/12.
   - Achados do teste de 29/12: 2ª fixação travada numa peça já com o topo em Z 0 (N11) e G58 que ficava no programa ao trocar para Siemens (N12). **Corrigidos (CAM-FIXACOES-03, PR 406), testados no `.exe` e no `dev`.**
   - O Assist repetia na 2ª fixação o que a 1ª já tinha feito (N15). **Corrigido (ASSIST-REPETE-01, PR 407), testado no `.exe` e no `dev`.**
   - Siemens com mais zeros: depois do G57 vem o G505, até o G599 (Igor, 29/12), no CAM e no Code juntos. **Feito (CAM-FIXACOES-03), no mesmo PR.** Falta conferir numa máquina Siemens.
   - Duas morsas ao mesmo tempo (G54 e G55), juntando as operações da mesma ferramenta.
3. **Validar na tela:** roteiros da F1 e da T1 no Windows, com STEP real e dados de corte revisados pelo Igor.
4. **Publicar:** levar o `dev` para a `main`, com o texto de novidades em dia. Feito em 30/12 (PRs 414 e 416), antes de fechar o passo 3; repete a cada lote. Antes de publicar, abrir um programa na web compilada: os testes do Core não pegam erro que só aparece no navegador.
5. **Validar em máquina:** F1 e T1 no ar, depois em alumínio, medindo as peças. Siemens só conta como validado depois de rodar numa máquina Siemens.
6. **Melhorar o produto:** simulação dentro do CAM (com a peça girada, N3), contorno aberto e acabamento 3D completo. O Assist tem ordem própria, abaixo.
7. **Preparar a distribuição:** a lista abaixo.

**Ordem do Assist na fresa** (Igor, 29/12). Os passos 3 a 6 ainda pedem ficha e imagem; isto registra a ordem, não manda começar:
1. Não repetir o que já foi usinado (ASSIST-REPETE-01). **Feito, no `dev`.**
2. Etapa 2 da PECA-EXATA-01: um reconhecimento só para o CAM e o Assist, cada região com nome fixo, igual nos dois, e o porquê de cada escolha. **Feito, no `dev`**, em dois PRs (ficha `docs/tarefas/PECA-EXATA-01B.md`), os dois testados no `.exe`: a leitura da peça (PR 408) e a peça virada, os nomes e o porquê nas telas (PR 409).
3. Plano da peça inteira: comparar com o bruto, ver por onde cada região abre e separar por fixação na morsa. Depois, por giro do 4º eixo. Inclui sugerir o **faceamento**: com sobra em cima, é a primeira operação. **Ficha e imagens aprovadas em 29/12 (`docs/tarefas/PECA-INTEIRA-01.md`), em três PRs. O primeiro, com o faceamento, é o PR 411, no `dev` sem o teste no `.exe`, dispensado pelo Igor.** As 9 telas do Assist dentro do CAM foram aprovadas em 29/12 e entram em 6 partes. A parte 1, escolher regiões inteiras no 3D com as cores por fixação, é a CAM-ASSIST-01 (PR 413): **feita, testada no `.exe` e na `main`.** A parte 2, o painel do Assist na fresa, não começou.
4. Regras da oficina, que o usuário vê, edita e apaga.
5. Comparar dois planos da mesma peça.
6. Sugerir o **chanfro**. Só depende da leitura exata das faces do STEP (etapa 3 da PECA-EXATA-01), que dá o lugar e a medida; a malha da etapa 2 não basta. Entra quando ela estiver no produto.

O CAM já faz faceamento e chanfro. O Assist sugere o faceamento na peça em STEP ou STL (PECA-INTEIRA-01A) e ainda não sugere o chanfro.

**Em paralelo, desde já:** assinatura, termos, documentos da empresa e parecer sobre a licença do OpenCASCADE, que dependem de terceiros. O parecer vem antes de levar as faces exatas do STEP para o produto.
**Aberto, fora dos passos:** a web publica sem depender dos testes (D3, alto).

## Para distribuir
- [ ] Passos 1 a 5 feitos, com a F1 e a T1 medidas.
- [ ] Conta e licença: entrar já funciona no PC. Falta conferir criar conta, código de ativação e uso sem internet.
- [ ] Instalador: pronto, mas sem assinatura digital, e o Windows mostra aviso. Falta assinar.
- [ ] Aviso de versão nova dentro do programa. A atualização automática continua parada.
- [ ] Termos de uso revisados.
- [ ] Licenças de terceiros: fechar as pendências de [LIC-01](transicao/LIC-01-licencas.md) e o parecer do OpenCASCADE.
- [ ] Assist: Igor revisar os dados de corte e das morsas, hoje rascunho.
- [ ] Manual do CAM fresa: Igor revisar.
- [ ] DNC: testar com cabo e máquina, ou avisar que não foi testado.
- [ ] Texto de novidades em dia ([novidades-desktop](novidades-desktop.md)): escrito até o PR 416, falta o Igor revisar.

## Parado por decisão do Igor
Só volta quando ele pedir.

| O quê | Desde |
|---|---|
| Conferir batida na morsa e no porta-ferramenta (C5, B17). O Assist responde "não conferido" | 28/12 |
| Code web: não recebe trabalho novo | 27/12 |
| Atualização automática dentro do programa | 23/12 |
| Code avisar que o suporte bate quando o Setup salvo difere do programa | 23/12 |

**Sem ordem ainda:** torno em dois lados (reaberto pelo Igor em 29/12, só estudo, sem código), usar as faces exatas do STEP (a ponte em C++ passou no teste), a trava do Gerar no torno e afastar a mesa em X e Y antes de girar.

## Como manter
- **Todo PR que muda um produto atualiza este plano e a lista de defeitos no mesmo PR.** Defeito corrigido leva o número do PR; defeito novo ganha o próximo N. Mudou uma parte do programa, muda também a ARQUITETURA.
- Este plano fica em até duas páginas. O que saiu daqui está no histórico do GitHub.
- A auditoria é a foto de 27/12: só a situação dos defeitos muda.
- Outros documentos: [decisões](transicao/decisoes.md), [fichas e relatórios](tarefas/), [peças de teste](testes/), [estados antigos](historico/).
