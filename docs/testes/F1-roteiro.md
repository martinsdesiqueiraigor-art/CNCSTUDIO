# Roteiro F1 no .exe (peça-teste de fresa CASILLAS-F1)

Para o Claude rodar pela tela do Igor (computer use) a cada PR que mexe no CAM ou no Code. Não é teste automático: os testes do Core (`PecasTeste/F1*Tests`) cobrem o G-code, a edição e o Code; aqui se confere o que só a tela mostra. Tempo: ≈10 min. Prints: só onde diz **print**.

## Antes
1. O Igor roda `Testar PR.cmd` com o número do PR (só ele digita no terminal).
2. Arquivos no PC: `Desktop\Missoes Casillas\pecas-teste\F1\` (cópia de `tests/pecas-teste/F1/` do ramo do PR: `F1.stl`, `F1.step`, `F1.casillas-job`, `F1-lateral.casillas-job`, `F1-lateral.maquina.json`, `F1.casillas-ferramentas`, `F1.nc`, `F1-lateral.nc`). Copiar de novo se o PR mudou a referência.
3. Pedir acesso ao app `c:\users\usuario\appdata\local\casillasteste\pr-N\casillascode.exe`, com leitura da área de transferência.

## A. Banco e trabalho F1
1. CAM → Ferramentas → Importar banco → `F1.casillas-ferramentas`. Esperado: "Banco "F1 aluminio" importado", 7 ferramentas, numeradas por F (F5 "Broca de centro (só cadastro)").
2. Início → Abrir trabalho → `F1.casillas-job`. Na faixa, Banco ativo = **F1 aluminio**. Sem o banco certo ativo o programa não sai: cada operação pede a ferramenta F do armário (desde a BANCO-T-01). Esperado: em poucos segundos, o bruto por operação e o resto se refazem sozinhos (desde a CAM-ACHADOS-03; antes era preciso desligar e ligar "Bruto por operação").
3. O trabalho aponta `F1.stl` (a mesma malha dos testes). Esperado: a peça é achada sozinha ao lado do trabalho (console: Info "Peça achada ao lado do trabalho"; desde a CAM-ACHADOS-02), "Pronto para gerar: 13 operações", árvore com 13 operações, todas com bruto ✓, e o Conferir "Peça em STL lida em mm".
4. Operações: o 3D mostra a peça; clicar em "4 · BOLSAO ADAPTATIVO" → linhas Geometria (ilha Ø16). **print** do 3D com o bruto depois da operação 8 (resto).

## B. Código NC do F1
1. Código NC → Copiar → ler a área de transferência (programa grande: o texto vem em arquivo; comparar por Python).
2. Esperado: igual ao `F1.nc` linha a linha, **inteiro** (com a peça em STL o acabamento 3D usa a mesma malha do teste). Com a peça trocada para `F1.step` (Preparação → trocar), só a operação 10 (ACABAMENTO 3D CALOTA) muda: malha do STEP.
3. Console: nenhum Erro de gouge. Gouge desprezível (menos de 1 mm³ ou de 0,05 mm) aparece como Conferir "Gouge pequeno…" (no STEP, em 29/11: 1 região em X15–16 Y30, da operação 10 em diante). Gouge Erro em qualquer operação é defeito.

## C. Code com o F1
1. Enviar ao Code para simular. Esperado: Erros (0); bruto 124 × 94 × 42.
2. Simular até o fim (⏭). Esperado: sem rápido no material; volume removido coerente com o CAM (o teste `F1CodeTests` compara os números). **print** da vista Iso no fim: bolsão com ilha, furo Ø20, canal, calota, 4 furos Ø9 vazados.

## D. Trabalho lateral (4º eixo B)
1. Início → Perfil de máquina: criar (ou escolher) "F1: 4o eixo B na mesa" com os dados de `F1-lateral.maquina.json` (eixo 1 = B na mesa, −360 a 360, pivô X0 Y0 Z−25; eixo 2 desligado) → Salvar perfil → Usar este perfil.
2. Abrir `F1-lateral.casillas-job` e escolher o perfil (antes ou depois: desde a CAM-ACHADOS-02 o trabalho aberto se atualiza na hora). Esperado: "Máquina: F1: 4o eixo B…"; 2 operações prontas.
3. Código NC → Copiar. Esperado: idêntico ao `F1-lateral.nc` (G0 B-90. antes dos furos, G0 B0 antes do chanfro e no fim). Com o B na mesa, B−90° deixa a face X+ para cima.
4. Enviar ao Code (com o mesmo perfil ativo). Esperado: Erros (0); no fim, os 2 furos Ø6 na face X+ (Y ±20, Z−25), nenhum na X−. O teste `F1Tests` confere o mesmo no bruto por operação.

## E. F1 num trabalho só (desde a CAM-VOXEL-01)
1. Com o perfil "F1: 4o eixo B na mesa" ativo, abrir `F1-unico.casillas-job` (aponta `F1.stl`). Esperado: 15 operações prontas; o resto (op. 8) gera, sem "indisponível com o bruto em voxel"; o faceamento sem nota de "fica pelo digitado".
2. Código NC → Copiar: igual ao `F1-unico.nc` (O1003).
3. Aba Verificação de uma operação: aviso amarelo "comparação vista de cima"; sem gouge no fim.
4. Enviar ao Code: 0 erros; no fim, a peça inteira com os 2 furos Ø6 na face X+.

## F. Limite nas operações 3D (desde a CAM-LIMITE3D-01)
1. No `F1.casillas-job`, clicar em "10 · ACABAMENTO 3D CALOTA" → aba Estratégia: Limite = o círculo Ø40 da calota; Contenção "Ferramenta dentro"; Folga 0. Na árvore, selo "limite".
2. Código NC: igual ao `F1.nc` (a operação 10 tem ≈2560 linhas, em Nível Z de 0,5 mm desde a CAM-DESBASTE-ENTRADAS-01); no 3D o corte fica só dentro do Ø40.
3. Trocar o Limite para "Peça inteira": a operação volta a varrer a peça toda (como antes da ficha). Não salvar.
4. A operação 7 (desbaste 3D) usa o mesmo limite, com a T2 Ø6 (desde a CAM-DESBASTE-ENTRADAS-01; a Ø16 não cabia entre a calota e a parede). Percurso "Voltas no contorno", Entrada "Rampa" de 3°, "De Z2 a Z-10: 5 camadas de 2,4 mm". Trocar a Descida máx. por camada para 1: 12 camadas de 1 mm.

## G. Rampa no contorno (desde a CAM-RAMPA-CONT-01)
1. No `F1.casillas-job`, clicar em "9 · CANAL 8" → aba Estratégia: Entrada = "Rampa no contorno", Ângulo da rampa do contorno 3°. Sem o aviso "desce na vertical".
2. Código NC: igual ao `F1.nc`; em cada passe, `G1 Z` só até o fundo do passe anterior e depois a descida inclinada ao longo do canal (ex.: `X36.01 Z-0.708`).
3. Trocar a Entrada para "Vertical": volta o mergulho vertical e o aviso. Não salvar.

## H. Bolsão aberto num lado (desde a CAM-ABERTO-01)
1. No `F1.casillas-job`, clicar em "6 · BOLSAO ABERTO" → aba Estratégia: lista de laços com "borda parcialmente aberta" (laranja), sem o erro de limite misto.
2. Código NC: igual ao `F1.nc`; a operação 6 fica entre X−2 e X12 e de Y28 a Y48 (passa a borda Y40 da peça até o bruto + raio + 1 mm); não corta as paredes X−5, X15 e Y25.
3. Opcional, num trabalho novo: clicar na face do fundo do bolsão aberto (Z−8) → Bolsão: gera sem erro.

## Depois
- Não salvar os trabalhos no .exe (a referência é a do repositório).
- Anotar na Volta do PR: o que bateu, o que mudou e os prints.
