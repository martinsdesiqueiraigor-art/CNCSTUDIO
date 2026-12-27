<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoXj1bdbhhFUaBJ5vzLW27H2)_

## CAM-CRITICOS-02: relatório
Corrige os defeitos 2, 3, 6 e 7 da auditoria (`docs/auditoria-engenharia-casillas/CAM/11-diagnostico-tecnico.md`: A2, A3, C2, C3). Base: `dev` em 2456091, já com o PR 388.

**Feito:**
- **Defeito 2 (A2), arco de entrada na parede oposta.** O caminho do centro da fresa na entrada e na saída é medido contra a peça. O que não cabe é recusado, com o quanto entraria e o maior raio que cabe: "O raio de entrada de 3 mm não cabe aqui: ... entraria 1 mm na peça. Use até 2 mm."
  - Vale para contorno por dentro e por fora, acabamento do bolsão (também contra as ilhas), chanfro, saída da rampa e compensação no controle.
  - O Assist passa a propor o maior raio que cabe e avisa. O CAM rápido da web, que não tem esse campo, diminui o raio e avisa.
  - **Achado junto, corrigido:** no chanfro com largura igual à profundidade (V de 90°), a entrada podia passar por cima da peça, conforme o sentido do desenho. Agora entra sempre pelo lado sem material.
- **Defeito 3 (A3), varredura 3D.** A reta entre dois pontos é conferida. Onde passaria por baixo da peça, o percurso sobe; ao lado de parede em pé, sobe ou desce a prumo. O que já passava por cima não muda.
- **Defeitos 6 e 7 (C2, C3), furo que só abre por baixo.** Uma conferência só, no reconhecedor de furos: há material da peça acima da boca do furo?
  - CAM: o furo aparece em "Não reconhecidos", e a Furação pela peça 3D (criar e trocar a seleção) é recusada, com a razão.
  - Assist: o furo fica fora do plano, com nota.

**Escolhas de comportamento:** entrada que não cabe é recusada, e não diminuída em silêncio. Furo fechado por cima é recusado; não há opção de "furar assim mesmo".

**Testes:**
- Suíte do Core: 3654 aprovados, 2 reprovados e 2 ignorados que já eram (peça T1). Teste mestre (8 G-codes) verde. Os 2 reprovados eram do teste abaixo; corrigido, rodei de novo só a classe dele e os testes novos, todos verdes.
- Teste alterado, **com autorização do Igor (27/12, no cartão)**: `CamRapidos02Tests.Contorno_nao_sobe_nem_desce_andando`, só nos 2 casos por dentro. Usava entrada de raio 6 num círculo Ø20 com fresa Ø10, que entra 1,08 e 1,32 mm na peça (é o defeito 2); agora usa o retângulo 80 × 60 que o teste já tinha.
- Novos: `CamCriticos02EntradaTests`, `CamCriticos02VarreduraTests` e `CamCriticos02FuroTests`. Rodados no `dev` sem a correção, os casos dos quatro defeitos reprovam.
- Programas de referência regravados: `F1.nc` e `F1-unico.nc`, só no acabamento 3D da calota, onde a reta passava um pouco por baixo da peça.
- App e Web compilam.

**Limitações e pendências:**
- Não testado: `.exe` do Windows, tela e máquina real.
- Contorno sobre a linha não tem lado da peça: a entrada continua sem conferência.
- Na varredura, a reta pode passar até 0,03 mm abaixo da peça (tolerância de 0,02 mais a da conferência).
- O programa da varredura cresce onde há parede em pé: na F1 inteira, com passo de 0,3, foram 32 mil movimentos em vez de 19 mil, e a conta foi de 0,3 para 0,5 s.
- Trabalho salvo antes com furo fechado por cima não é recusado ao abrir; o Validar é que acusa.

**Como validar no `.exe`:**
1. Rasgo 40 × 12, fresa Ø10, contorno por dentro, entrada R3: recusa e manda usar até 2 mm. Com 2, gera sem invadir.
2. Bloco com ressalto de parede em pé, esférica Ø6, varredura 3D: ao lado da parede o percurso sobe a prumo.
3. Peça Ø60 × 20 com furo Ø10 de 12 mm aberto embaixo: em Furação reconhecida, aparece em "Não reconhecidos"; pela seleção no 3D, o botão explica por que não dá.
4. A mesma peça no Assist: o furo fica fora do plano, com a nota.
5. Chanfro 1 × 45° por fora, V 90°: a entrada vem de fora da peça.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DwKjGhMmsUU6rRkYd4
