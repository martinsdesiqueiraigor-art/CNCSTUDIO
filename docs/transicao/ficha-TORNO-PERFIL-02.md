# Ficha TORNO-PERFIL-02 (versão enxuta da de 02/12)
> Histórico: a tarefa foi feita no PR 266 (10/12). Valem `docs/tarefas/TORNO-PERFIL-02.md` e a Volta dela.

G · base antiga `c753ddb` (rever) · ramo `ajuste-TORNO-PERFIL-02`

**Objetivo:** frente da castanha e folga; bruto maciço ou tubo; desenho com castanha, folga e cotas; botão Validar; aba Sequência editável com motivo da pendência.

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
  7. rotação acima do fuso e avisos do gerador.
  Legenda: a forma da pastilha e do suporte não entra.
- **Sequência** (ao lado de Perfil): `#`, Operação, Ferramenta (só pelo banco), Vc ou rpm, Avanço (dois no torneamento; passo só leitura na rosca), Estado com motivo. Vazio amarelo; arrastar respeita o sangramento por último; entra no Desfazer; rodapé com contagem.

## Fora
Aba Vínculos (vai para RESTO-01); filhos da operação na árvore; torre dianteira/traseira; colisão pela pastilha e 3D do tubo (CODE-TORNO-01); dados por material (MAT-01); STEP/STL (3D-01); trajetórias; web.

## Testes
Novo `TornoPerfil02Tests.cs`. Só o `T1.casillas-job` muda (fixação: castanhas, frente Z-76, folga 2). **`T1.nc` não muda.** Outro teste: perguntar.

## Pronto quando (Linux, fotos 1280×720)
1. T1 abre com Ø50 × 90, frente Z-76, folga 2 e as cotas 70, 90, Ø46, Ø50.
2. Validar todo ✓; "Corte vai até Z-73: 3 mm da castanha" (op. 10, sangrar).
3. Folga 5 vira aviso e Gerar continua; folga vazia avisa.
4. Tubo Ø50×Ø20×90: Faceamento novo com 20; Ø interno 50 é inválido.
5. Sequência com 10 linhas; editar, esvaziar, desfazer e arrastar funcionam.
6. Trabalhos antigos geram igual.

## Fatias
F1 Core: tubo e fixação · F2 Core: Validar e Sequência · F3 App: Preparação, desenho, Validar · F4 App: Sequência · F5: T1, roteiro parte H, Volta, PR rascunho.
