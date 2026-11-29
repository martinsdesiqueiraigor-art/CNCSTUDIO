# TESTE-T1-01 — Volta (peça-teste de torno CASILLAS-T1)

Ficha G aprovada pelo Igor (29/11, 06:44, com a observação do perfil por operação). Base: `dev` em `024c059`. Commits: a (peça, banco, trabalho, `T1.nc`), b (edição), c (Code), d (DXF, STL, roteiro e Volta). Nada em `src/`. Os 8 G-codes de referência e a F1 não mudaram.

## Peça
- Eixo de alumínio, barra Ø50 × 90 com 1 mm na face (Z+1), zero na face pronta, Fanuc. Perfil em (Z, raio): chanfro 1 × 45°, Ø30 até Z−23, R2 côncavo até Ø34 em Z−25, face até Ø40, Ø40 até Z−45, cone até Ø46 em Z−55, Ø46 até Z−70.
- 9 operações:
  - faceamento (T1);
  - desbaste G71 (T1) e acabamento (T2);
  - canal de alívio Ø30 → Ø27, Z−21 a Z−25 (T3);
  - rosca M30 × 1,5, G76 (T4);
  - furo de centro (T5) e furo Ø12 até Z−30 com bicada (T6);
  - canal de face Ø21 a Ø27 × 3 (T8);
  - sangramento em Z−70 (T9).
- O sangramento ficou em Z−70, e não em Z−73 como dizia a ficha: Z é a aresta de maior Z do bedame, e a peça fica com os 70 do perfil.
- O canal de alívio (Z−21 a Z−25) tira o arco R2 do ombro na peça pronta. O arco continua no perfil e no G-code do torneamento (G02), que é o que a peça testa.
- O torneamento interno (Ø12 → Ø18) ficou fora do trabalho (achado 6). Ele aparece só no STL da peça pronta.
- Arquivos em `tests/pecas-teste/T1/`:
  - `T1.casillas-job`, `T1.casillas-ferramentas` (9 ferramentas de torno) e `T1.nc` (186 linhas);
  - `T1.dxf` (meio perfil, X = Z, Y = raio);
  - `T1.stl` (revolução da seção pronta, 6480 triângulos, 75.345 mm³) e o script `gera_T1_stl.py`.
- **Diferença da ficha:** o STEP não saiu. O SolidCraft não está na VM desta sessão. O STL foi feito por um script de revolução. O STEP fica para a TORNO-3D-01, junto com a leitura 3D.
- Regravar a referência só com `T1_REGRAVAR=1`.

## Testes (8: 4 verdes e 4 em Skip com o achado)
- a: `Trabalho_T1_gera_igual_a_referencia` (verde); `Dxf_e_stl_da_peca` (verde: o DXF volta ao mesmo perfil pela rota do "Abrir DXF", e o STL é fechado); `Trabalho_T1_sem_rapido_no_material` (Skip, achado 1).
- b: `Apagar_o_canal_de_alivio_tira_so_o_canal` (verde); `Trocar_o_raio_da_ponta_da_T2_muda_so_o_acabamento` (Skip, achado 2); `Rosca_sem_canal_de_alivio_avisa` (Skip, achado 5).
- c: `Code_simula_o_T1_ate_o_fim_e_a_barra_fica_com_os_diametros_da_peca` (verde). Com o pacote, a simulação vai até o fim com 0 erros. A barra simulada fica com Ø40 em Z−35, Ø42,73 no meio do cone (peça Ø43; o simulador rebaixa a fatia de trás no cone), Ø46 em Z−62, Ø27 no início do canal, furo Ø12 e fundo da rosca Ø28,16.
- c: `Code_abre_o_T1_sem_pacote` (Skip, achado 3).
- d: roteiro `docs/testes/T1-roteiro.md` (partes A a D).

## Achados
1. **Simulador do torno corta só na fatia da ponta.** O faceamento de 1 mm em Z0 deixa a camada de Z0 a Z+1 na barra simulada, e o recuo `G00 X54. Z0.5` (linha 27) conta como rápido no material. No cone, a fatia de trás fica 0,27 mm abaixo no Ø. É defeito do simulador do Code, não do programa.
2. **Raio da ponta não entra no torno.** Trocar R0,4 por R0,8 na T2 dá o mesmo programa: sem G41/G42 e sem percurso compensado. No cone e no arco R2, o acabamento real fica fora da medida no valor do raio da ponta. O cabeçalho também não traz o R nem o Ø das brocas.
3. **Bruto do torno sem posição no programa.** O cabeçalho sai `(BRUTO D50 X 90)`, sem o "EM Z…" que a fresa ganhou na CODE-CAM-01. Sem o `.casillas-cam`, o Code não monta a barra.
4. **Bedame sem largura no pacote ou no cabeçalho.** O simulador corta o canal só no ponto programado (Z−21 a Z−22 de um canal Z−21 a Z−25).
5. **Rosca sem canal de alívio não avisa** (sugestão; a rosca vai até Z−21,5).
6. **Um perfil só por trabalho.** O torneamento usa o perfil inteiro, sem perfil interno nem escolha de trecho por operação. Vai para a TORNO-PERFIL-01; leitura do 3D na TORNO-3D-01.
7. Pequenos no G-code: rápido repetido (`G00 X54. Z3.` duas vezes no faceamento; `G00 X34. Z-21.1` duas vezes no canal) e um `G1 X10. Z-70.` parado no sangramento.

## Sugestão de fichas
- TORNO-ACHADOS-01: achados 2, 3 e 4 (cabeçalho com R, Ø, largura e posição da barra; compensação do raio da ponta), mais o 7.
- CODE-TORNO-01: achado 1 (simulador do torno com a ferramenta, não só a ponta).
- TORNO-PERFIL-01 e TORNO-3D-01: achado 6.
- Core 2325 verdes e 4 em Skip (achados); teste mestre intacto.
