# Ficha TORNO-PERFIL-02: castanha e folga, barra ou tubo, Validar e Sequência
Tamanho: G · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em ec44cfd (o plano antigo partia de c753ddb; os 7 pontos de código foram reconferidos em ec44cfd e valem) · Ramo: claude/project-thread-ykhajv · Pasta: nuvem
Origem: `docs/transicao/ficha-TORNO-PERFIL-02.md` e `plano-TORNO-PERFIL-02.md` (ramo doc-TRANSICAO-01). Esta ficha é a antiga com três mudanças, marcadas com **(novo)**.
Objetivo: frente da castanha e folga; bruto maciço ou tubo; desenho com castanha, folga e cotas; botão Validar; aba Sequência editável com motivo da pendência.
Ler: @docs/transicao/plano-TORNO-PERFIL-02.md, @docs/tarefas/TORNO-PERFIL-01-volta.md, @src/CncStudio.Core/Cam/LatheJob.cs
Pode mexer: `src/CncStudio.Core/Cam/Lathe*.cs`, `CamHandoff.cs`, `CamHandoffProgram.cs`, `src/CncStudio.App/Modules/LatheJobView*.cs`, `LatheProfileView.cs`, `LatheSetupSketch.cs`, novo `LatheSequenceView.cs`, `tests/CncStudio.Core.Tests/` (novos), `tests/CncStudio.Core.Tests/PecasTeste/T1Part.cs`, `tests/pecas-teste/T1/T1.casillas-job`, `docs/testes/T1-roteiro.md`
Não pode mexer: fresa, web, banco de ferramentas, os 8 G-codes do teste mestre, `T1.nc`.
Testes autorizados a mudar: nenhum existente. Só o arquivo `T1.casillas-job` muda (fixação). Outro teste: perguntar.
Imagens de referência (já aprovadas no quadro https://claude.ai/artifact/RCwEkj2CpH88xfFrag4oMW): `Torno-Preparacao` (Bruto e fixação: Maciço/Tubo, castanha dura/mole, preso, balanço, contraponto, zero), `Torno-Setup` (castanha, frente Z-76, folga 2, "Validar · placa"), `Torno-Trabalho` (cotas e lista Validar com "Ir ao campo") e `Torno-Passes-Sequencia` (aba Sequência editável). A tela segue o quadro; a linha "G00 no material" entra na lista do Validar no mesmo estilo.
Decisões já tomadas:
- Igor escolheu a PERFIL-02 em 10/12/2026.
- **(novo)** Igor, 10/12: o produto não foi distribuído; arquivo antigo pode mudar e não precisa abrir nem gerar igual.

## Comportamento
- **Tubo:** Ø interno obrigatório (vazio = "Bruto incompleto: falta Ø interno", trava Gerar), > 0 e < externo. Faceamento novo nasce com ele em "Ø interno"; torneamento interno em "Ø do pré-furo". Operações existentes não mudam. Comentário: `BRUTO D50 X D20 X 90 EM Z1`.
- **Fixação:** "Frente da castanha (Z)" e "Folga mínima", opcionais e vazios. Campos atuais continuam.
- **Desenho:** peça, bruto tracejado, castanha cinza ("altura ilustrativa"), folga âmbar, cotas (comprimento da peça e do bruto com "+1 na face", Ø maior e Ø do bruto), faixa do sangramento. Sem valor inventado.
- **Validar** (grupo CONFERIR; ✓ ! ✗ com "Ir ao campo"; não trava nada):
  1. peça e bruto (Ø e Z);
  2. fixação e zero (fixação vazia é aviso, nunca erro);
  3. balanço × frente da castanha (diferença > 0,01 mm avisa);
  4. folga: só G1/G2/G3, no referencial do desenho; bedame e canal contam o lado de trás (Z − largura); sem frente, a linha some; sem folga, "folga não verificada";
  5. operações incompletas e ferramentas do banco;
  6. programa (pós, número, G5x, refrigeração);
  7. rotação acima do fuso e avisos do gerador;
  8. **(novo)** G00 no material: simula o programa gerado pelo Core (o mesmo do Code) e conta os G00 que entram no bruto; sem programa gerado, a linha diz "não simulado".
  Legenda: a forma da pastilha e do suporte não entra.
- **Sequência** (ao lado de Perfil): `#`, Operação, Ferramenta (só pelo banco), Vc ou rpm, Avanço (dois no torneamento; passo só leitura na rosca), Estado com motivo. Vazio amarelo; arrastar respeita o sangramento por último; entra no Desfazer; rodapé com contagem.

## Fora
Aba Vínculos (vai para RESTO-01); filhos da operação na árvore; torre dianteira/traseira; colisão pela pastilha e 3D do tubo (CODE-TORNO-01); dados por material (MAT-01); STEP/STL (3D-01); trajetórias; web.

## Testes
Novo `TornoPerfil02Tests.cs`. Só o `T1.casillas-job` muda (fixação: castanhas, frente Z-76, folga 2). **`T1.nc` não muda.** Outro teste: perguntar.

## Pronto quando (Linux, fotos 1280×720; .exe fica para o Igor quando voltar ao PC)
1. T1 abre com Ø50 × 90, frente Z-76, folga 2 e as cotas 70, 90, Ø46, Ø50.
2. Validar todo ✓; "Corte vai até Z-73: 3 mm da castanha" (op. 10, sangrar); G00 no material: nenhum.
3. Folga 5 vira aviso e Gerar continua; folga vazia avisa.
4. Tubo Ø50×Ø20×90: Faceamento novo com 20; Ø interno 50 é inválido.
5. Sequência com 10 linhas; editar, esvaziar, desfazer e arrastar funcionam.
6. **(novo)** Os 8 G-codes do teste mestre e o `T1.nc` não mudam (no lugar de "trabalhos antigos geram igual").

## Fatias
F1 Core: tubo e fixação · F2 Core: Validar (com G00 no material) e Sequência · F3 App: Preparação, desenho, Validar · F4 App: Sequência · F5: T1, roteiro parte H, Volta, PR rascunho.
Detalhe de cada fatia, riscos e divergências: `docs/transicao/plano-TORNO-PERFIL-02.md`.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
