# Ficha CONFERIDOR-01: conferidor único de percurso
Tamanho: G, em dois PRs · Aprovada pelo Igor em 27/12 ("Aprovar, grave trava")
Base: origin/dev em a711dd3 (já com os PRs 388, 389 e 391)
Objetivo: uma só peça do Core confere o movimento inteiro, e o CAM, o Code e o Assist mostram o mesmo resultado.
Ler: `docs/auditoria-engenharia-casillas/CAM/12-arquitetura-alvo.md` (seção 5) e `docs/tarefas/CAM-AVISOS-01.md`
Imagens: `docs/tarefas/conferidor-01/`, feitas sobre fotos do `dev` de hoje

## Decisão do Igor
**Aviso grave trava o G-code?** Recomendo travar, com "Liberar e gerar" (imagens 1 e 2).
- Trava só o botão Gerar do CAM da fresa. Salvar e "Enviar ao Code para simular" continuam livres, porque simular é o jeito de entender o aviso. O Code consegue salvar esse programa: isso não fica travado.
- Liberar pede uma marca de "conferi", vale só para aquele programa e não fica guardado no trabalho. Mudou algo, trava de novo. A folha de setup diz que foi liberado.
- Vale para os 8 graves da CAM-AVISOS-01 (G1 a G8). A F1 e a F2 têm 0 grave hoje e continuariam gerando direto.
- "Não conferido" nunca trava, mas tira o verde: "Pode gerar · 2 não conferidos".

Se a resposta for só avisar, sai a fatia 5; o resto não muda.

## O que ele responde
Cada pergunta tem um de três estados: **conferido** (✓), **com problema** (✕ ou !) ou **não conferido** (–), com o motivo. Sem dado, nunca sai ✓.

| Pergunta | Problema vira | De onde vem |
|---|---|---|
| O rápido entra no material? | Grave | Já existe (PR 388); muda de lugar |
| O corte entra na peça pronta em algum ponto? | Grave | **Novo**, movimento por movimento. Hoje só se compara a altura do material no fim da operação |
| Só com DXF: o corte passa do contorno? | Grave | **Novo**. Usa a medida que o PR 389 criou para a entrada, agora no percurso todo |
| O programa lido de volta é a trajetória calculada? | Grave | **Novo**. Pega erro do pós |
| A descida a prumo cai em material cheio? | Conferir | **Novo** |
| O porta-ferramenta encosta? | Grave | Já existe; muda de lugar |
| Morsa, giro do 4º eixo | Não conferido, com o motivo | Segunda versão |

## O que o rascunho mostrou
Rascunho descartável, na nuvem (4 núcleos). O PC do Igor não foi medido.

| Peça | Calcular hoje | Conferir o corte contra a peça | Falso alarme |
|---|---|---|---|
| F1, 13 operações | 3,2 s | + 0,15 s | 0 |
| F2 | 1,5 s | + 0,06 s | 0 |
| Molde de teste, 64 mil triângulos | 5,6 s | + 0,4 s | 0 |
| O mesmo molde, 478 mil triângulos | 8,6 s | + 3 s | 0 |

- **Folga lateral de 0,05 mm.** Sem ela, a F1 correta dá 8 operações com falso alarme, porque a fresa encosta na parede e a malha é feita de triângulos. Com ela, deu zero e ainda acusou erro de propósito de 0,2 mm, de lado e em Z. Invasão lateral abaixo de 0,05 mm não aparece.
- **Ferramenta sem forma no armário** deu falso alarme na esférica. Nesse caso, a resposta é "não conferido".
- **Ler o programa de volta** levou menos de 0,1 s. A comparação com a trajetória não foi feita no rascunho.
- **Descida a prumo:** feita à parte, custou 3,7 s no molde. Por isso entra na simulação que já roda.
- **Achado nas peças de teste:** no acabamento 3D da F1 (op. 10), a esférica Ø6 desce 8,2 mm a prumo em material cheio, em X33,5 Y-9,5, a F500. Na F2 há 6 casos, de 0,4 a 3 mm. É a família do A9. Se fosse grave, a própria F1 travaria; por isso começa como Conferir. Corrigir o percurso é outra ficha.

## O que é reaproveitado e o que fica onde está
- **Muda para o conferidor:** rápido no material, porta-ferramenta e corte além da peça. O mapa de cores "Peça × bruto" e a sobra continuam iguais.
- **Continua nos geradores:** recusar entrada que não cabe, furo fechado por cima e pré-furo que não serve, e subir antes de andar. Eles impedem o erro; o conferidor é a segunda barreira, também para estratégia nova.

## PR 1: Core e CAM da fresa (G) · ramo ajuste-CONFERIDOR-01
1. **Conferidor no Core:** perguntas, três estados, operação e linha de cada achado. Rápido e porta passam para ele.
2. **Corte contra a peça:** com peça 3D, movimento por movimento; só com DXF, contra o contorno. Chanfro, furo de centro e texto cortam de propósito fora do desenho: viram Conferir. Contorno sobre a linha não tem lado da peça: não conferido.
3. **Texto igual à trajetória e descida a prumo.** Fanuc e Siemens.
4. **Tela do CAM** (imagens 1 e 3): grupo "Conferência do percurso" no Validar. A barra de baixo deixa de dizer "Pronto para gerar" quando há grave, item a conferir ou não conferido.
5. **Trava e liberação** (imagem 2), se aprovada. Enquanto confere, a barra diz "Conferindo o percurso…" e o Gerar espera.

## PR 2: Code desktop e Assist (M) · ramo ajuste-CONFERIDOR-02
1. **Code** (imagem 4): G00 no material entra no contador de Erros e na lista, e o clique leva à linha. A conferência roda até o fim ao abrir, sem esperar o play. O Code não tem a peça pronta: essa pergunta fica "não conferido".
2. **Assist** (imagem 5): o Revisar mostra a mesma conferência antes de aplicar. Não trava o Aplicar; quem trava é o CAM.

## Fica para depois, cada um com ficha
- **Morsa e grampos** (C5): o Trabalho do CAM só guarda o nome da fixação. Primeiro precisa das medidas.
- **Peça girada** (A5, B4, D1): giro contra a quina e rápido no material.
- **Torno:** continua com o Validar próprio, sem trava nova.
- **Code web:** a tela não muda agora; falta medir o tempo no navegador e no celular.

## Limites
Não pode mexer: G-code, geradores, pós, formato do `.casillas-job`, torno e tela do Code web.
Testes que podem mudar, só no texto, no nível ou na ordem dos avisos: `CamAvisos01Tests`, `CamJobValidationTests`, `CamSuporte01Tests` e `CamCriticos01RapidoTests`. Outro: parar e perguntar.
Programas de referência: nenhum previsto para mudar.
Tempo: na nuvem, no máximo + 0,5 s na F1 e + 4 s no molde de 478 mil triângulos, sempre fora da tela. Se passar, parar e avisar.

## Pronto quando (o Igor no .exe)
1. A F1 abre sem grave, gera direto, e a barra diz "Pode gerar", com o que falta conferir.
2. Com a op. 8 da F1 4 mm mais funda, aparece um grave só nela e o Gerar trava. Liberar gera; mudar qualquer campo trava de novo.
3. Só com DXF, um corte que passa do contorno é acusado (teste com percurso alterado de propósito).
4. Ferramenta sem dado do porta aparece como "não conferido", nunca com ✓.
5. No Code, um programa com G00 no material abre já com Erros (1).
6. No Assist, uma profundidade maior que a da peça aparece no Revisar.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área. A suíte do Core com os 8 G-codes roda uma vez antes de cada PR (ritmo de 20/12).
- Cada pergunta tem teste com erro de propósito e teste sem falso alarme na F1 e na F2.
- Teste existente só muda se estiver na lista acima. A Volta lista cada um.
- Um commit por fatia, uma de cada vez. Parar em commit limpo se algo não fechar.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. F1 e F2 no fim.
- Volta em `docs/tarefas/CONFERIDOR-01-volta.md`, com o que não deu para conferir no .exe.
