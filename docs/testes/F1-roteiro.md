# Roteiro F1 no .exe (peça-teste de fresa CASILLAS-F1)

Para o Claude rodar pela tela do Igor (computer use) a cada PR que mexe no CAM ou no Code. Não é teste automático: os testes do Core (`PecasTeste/F1*Tests`) cobrem o G-code, a edição e o Code; aqui se confere o que só a tela mostra. Tempo: ≈10 min. Prints: só onde diz **print**.

## Antes
1. O Igor roda `Testar PR.cmd` com o número do PR (só ele digita no terminal).
2. Arquivos no PC: `Desktop\Missoes Casillas\pecas-teste\F1\` (cópia de `tests/pecas-teste/F1/` do ramo do PR: `F1.step`, `F1.casillas-job`, `F1-lateral.casillas-job`, `F1-lateral.maquina.json`, `F1.casillas-ferramentas`, `F1.nc`, `F1-lateral.nc`). Copiar de novo se o PR mudou a referência.
3. Pedir acesso ao app `c:\users\usuario\appdata\local\casillasteste\pr-N\casillascode.exe`, com leitura da área de transferência.

## A. Banco e trabalho F1
1. CAM → Ferramentas → Importar banco → `F1.casillas-ferramentas`. Esperado: "Banco "F1 aluminio" importado", 7 ferramentas (T5 "Broca de centro (só cadastro)").
2. Início → Abrir trabalho → `F1.casillas-job`. Na faixa, Banco ativo = **F1 aluminio**. Esperado: os avisos de conflito de T somem.
3. Preparação → Peça pronta → STEP da peça. Se aparecer "O arquivo da peça sumiu" (achado 7), "Localizar de novo" → `F1.step`. Esperado: "Pronto para gerar: 13 operações"; árvore com 13 operações, todas com bruto ✓.
4. Operações: o 3D mostra a peça; clicar em "4 · BOLSAO ADAPTATIVO" → linhas Geometria (ilha Ø16). **print** do 3D com o bruto depois da operação 8 (resto).

## B. Código NC do F1
1. Código NC → Copiar → ler a área de transferência (programa grande: o texto vem em arquivo; comparar por Python).
2. Esperado: igual ao `F1.nc` linha a linha, **menos a operação 10 (ACABAMENTO 3D CALOTA)**, que no .exe usa a malha do STEP (no teste, a do STL; achado 8). Conferir que as seções antes e depois dela são idênticas.
3. Console: anotar os Erros. Hoje: "Gouge … 0,0 cm³" da operação 10 em diante (achado 9). Qualquer gouge maior que 0,1 cm³ ou em outra operação é defeito.

## C. Code com o F1
1. Enviar ao Code para simular. Esperado: Erros (0); bruto 124 × 94 × 42.
2. Simular até o fim (⏭). Esperado: sem rápido no material; volume removido coerente com o CAM (o teste `F1CodeTests` compara os números). **print** da vista Iso no fim: bolsão com ilha, furo Ø20, canal, calota, 4 furos Ø9 vazados.

## D. Trabalho lateral (4º eixo B)
1. Início → Perfil de máquina: criar (ou escolher) "F1: 4o eixo B na mesa" com os dados de `F1-lateral.maquina.json` (eixo 1 = B na mesa, −360 a 360, pivô X0 Y0 Z−25; eixo 2 desligado) → Salvar perfil → Usar este perfil.
2. Abrir `F1-lateral.casillas-job` **depois** de escolher o perfil (achado 10: trocar com o trabalho aberto não atualiza). Esperado: "Máquina: F1: 4o eixo B…"; 2 operações prontas.
3. Código NC → Copiar. Esperado: idêntico ao `F1-lateral.nc` (G0 B90 antes dos furos, G0 B0 antes do chanfro e no fim).
4. Enviar ao Code. Esperado: Erros (0). **Conferir na simulação se os 2 furos Ø6 saem na face X+ (Y ±20, Z−25).** Em 29/11 o Code simulou sem girar o B (furou no ar, acima da peça): até isso ser resolvido, anotar como achado e não como falha do PR.

## Depois
- Não salvar os trabalhos no .exe (a referência é a do repositório).
- Anotar na Volta do PR: o que bateu, o que mudou e os prints.
