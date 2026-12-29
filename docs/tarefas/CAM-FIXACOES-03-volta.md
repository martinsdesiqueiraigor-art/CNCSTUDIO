## CAM-FIXACOES-03: relatório
Correção dos achados do teste das fixações no Windows, em 29/12/2026. Sem ficha: o Igor deu a ordem na conversa.

**Base:** `dev` em 7537978 (PRs 404 e 405 dentro).

**Feito:**
1. **2ª fixação na F1 (N11).** A trava olhava a caixa "Topo da peça em Z 0". Ela existe porque o bruto e a sobra contam a partir do topo em Z 0. Agora olha onde o topo está de verdade: se já está em Z 0, deixa criar; se não está, continua travando e diz por quê. Peça, Z e operações da 1ª fixação não mudam. A caixa continua travada com operações feitas, porque marcá-la moveria a peça em X e Y embaixo delas.
2. **G58 e G59 no Siemens (N12).** Trocar o controle limpa o zero que o controle novo não tem: na fixação aberta, nas outras, nos lados do 4º eixo e no torno. Na fresa, um arquivo Siemens com G58 ou G59 trava o Gerar até escolher outro zero.
3. **Texto do cartão da fixação.** Dizia que o Code não simula a troca de posição. Agora diz como ver a peça virar no `M00`.

**Investigado, sem corrigir (N13):** na F1 em STEP com duas fixações, o Code acusou G00 no material. O aviso é **falso**: o rápido para em Z2, que é exatamente o topo do bruto, e com várias fixações a simulação usa cubinhos que arredondam para cima. A fixação 1 sozinha não acusa nada, e com o rápido em Z2,2 o aviso some. Mas a folga ali é zero: um bruto um pouco mais alto que o desenho seria tocado em rápido.

**Testes:**
- Novos: `CamFixacoes3Tests` (Core) e `Fixacoes3ViewTests` (janela real, fotos em 1280×720).
- Os 8 G-codes de referência e as peças F1 e T1 não mudaram.
- Suíte do Core: 3.920 aprovados, 0 falhas, 2 ignorados (já eram).
- Tela: `FixacoesViewTests`, `Fixacoes3ViewTests` e `ZerosPorLadoViewTests`. Um caso do último falhou uma vez, rodando junto com os outros (leu a barra enquanto ainda dizia "Conferindo o percurso…"). Sozinho, passou três vezes seguidas.
- **Testes antigos alterados (2), com o sim do Igor na conversa em 29/12/2026**, em `CamJobProgramTests`: `Lista_do_G5x_depende_do_controle` e `Arquivo_Siemens_com_G58_gera_o_mesmo_texto_de_antes` (agora `Arquivo_Siemens_com_G58_trava_ate_escolher_de_G54_a_G57`). Os dois esperavam que o programa saísse com aviso.

**Não conferido:**
- O `.exe` do Windows e a máquina.
- A troca de controle no torno: compila, mas não tem teste de tela próprio.

**Pendente:**
- Torno em Siemens com G58 ou G59 vindo de arquivo: só avisa (N14). Um teste antigo garante isso, e falta a decisão do Igor.
- Zeros G505 a G599 no Siemens: feitos à parte, esperando o sim do Igor para mudar dois testes antigos.
- N13, sem ordem de correção.

**Como validar:** abrir a F1, clicar em "+ Fixação" e conferir que a 1ª não mudou. Com G58 numa das fixações, trocar para Siemens e conferir que o zero ficou vazio e o Gerar travou.
