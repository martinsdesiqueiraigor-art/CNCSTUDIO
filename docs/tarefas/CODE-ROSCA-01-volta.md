<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoVyxBWKn4bCH5b4JuTeSpQe)_

## CODE-ROSCA-01: relatório
**Feito:** ficha `docs/tarefas/CODE-ROSCA-01.md` (G), aprovada pelo Igor em 16/12 junto com a imagem `code-rosca-01/referencia-cadastro-rosca-v3.png`. Rosca externa (SER) e interna (barra SNR) com suporte e pastilha reais.
- **S1 forma (Core):** `ThreadHolder` (lista SER2525M16, SER2020K16, SNR0010K11, SNR0016Q16, SNR0025S16, SNR0032T16). `LatheToolShape.Thread` desenha a pastilha laydown com dente de 60° na ponta (bissetriz no raio) e o suporte com as medidas: externa com cabeça B e L1, chanfro, degrau até o cabo e encosto atrás da pastilha; interna com barra Ød, eixo a f da ponta e na altura do centro, cabeça rebaixada até a pastilha (`CylinderSegment` em `SceneMeshes`). Pino e calço próprios. Sem suporte informado, o desenho usa o SER2525M16 ou o SNR0016Q16 como ilustração (como o 80° padrão do torneamento).
- **S2 dados:** `SetupTool.ThreadShank/ThreadB/ThreadBarDiameter/ThreadF/ThreadL/ThreadL1/ThreadDmin` (vazio = valor da lista; não gravados quando vazios). O cabeçalho escreve e lê `SUP` e a pastilha da rosca: `(FERRAMENTA T5 ROSCA-INTERNA 16NR ... SUP SNR0016Q16)`. O setup recebe o suporte da rosca do programa quando não tem o seu (o setup manda).
- **S3 web:** cadastro da rosca com "Pastilha" (16ER, 11ER / 11NR, 16NR), "Suporte"/"Barra" da lista ou "Outro: digitar as medidas", e as medidas (externa Cabo, L, L1, B; interna Ød, f, L, L1, Dmin). Desenho 2D: externa vista de cima e de lado; interna barra no furo mínimo em corte. O cabeçalho do programa só com o suporte (T1: `SUP SER2525M16`) já aparece no desenho.
- **S4 peças:** T1 lida pela suíte (T4 com SER2525M16 do cabeçalho); F1 sem mudança. Foto do 3D pela malha do Core: `code-rosca-01/fotos/s1-3d-lado.png`; cadastro web: `code-rosca-01/fotos/s3-cadastro-web.png`.

**Testes:**
- Suíte do Core inteira uma vez: 2726 aprovados, 2 pulados de sempre, 4 falhas, que eram os 2 testes autorizados (abaixo). Depois da mudança, os testes da área e o teste mestre passaram juntos (93, CamJobGoldenTests verde, nenhum G-code mudou).
- Novos: `CodeRosca01Tests` (dente 60°, medidas SER/SNR, pastilha 11/16, medidas digitadas, JSON do setup, cabeçalho de ida e volta, T1, malha, calço dentro da pastilha).
- **Alterados, autorizados pelo Igor em 16/12 (cartão "Autorizar os 2 testes"):** `LatheToolTypesTests.ShapeIsConvexQuadsWithTipAtOrigin` e `CodeTorno02Tests.CalcoMenorQueAPastilha` não exigem mais quadrilátero convexo da rosca (a pastilha real tem um canto para dentro ao lado do dente); a ponta na origem continua conferida e o calço da rosca passou para `CodeRosca01Tests`.
- Não executados: `Step.Tests` (STEP não mudou).

**Limitações e pendências:**
- A simulação continua cortando pela ponta (cilindro liso no Ø da raiz); perfil em V e avisos de Dmin, barra na parede e cabeça no ressalto ficam para a CODE-ROSCA-02.
- O banco do torno guarda só o código do suporte e o da pastilha (campos que já existiam); medidas fora da lista ficam só no setup.
- O assento a 10° e a inclinação de 1° aparecem só no desenho 2D; no 3D a pastilha fica plana na altura do centro.
- S1 e S2 foram num commit só (as duas mexem em `LatheToolShape`).
- O lado da pastilha no 3D segue a imagem v3; a foto da malha foi enviada ao Igor para confirmar.
- O .exe do Windows usa o mesmo Core: conferir o 3D da rosca quando o Igor voltar ao PC. O Code web não foi publicado aqui; conferir na prévia do PR.

**Como validar:** prévia do PR, Code web → Exemplos → T1 → Setup → T4 (Rosca externa): desenho com SER2525M16. Trocar para uma rosca interna com a barra SNR0016Q16 e mudar f: o desenho acompanha. Simular → 3D: a T4 aparece com a cabeça e a pastilha triangular de dente 60°.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DxTgH6JguCoSJdpWat
