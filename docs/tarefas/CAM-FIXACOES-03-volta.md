## CAM-FIXACOES-03: relatório
Correção dos achados do teste das fixações no Windows, em 29/12/2026. Sem ficha: o Igor deu a ordem na conversa.

**Base:** `dev` em 7537978 (PRs 404 e 405 dentro).

**Feito:**
1. **2ª fixação na F1 (N11).** A trava olhava a caixa "Topo da peça em Z 0". Ela existe porque o bruto e a sobra contam a partir do topo em Z 0. Agora olha onde o topo está de verdade: se já está em Z 0, deixa criar; se não está, continua travando e diz por quê. Peça, Z e operações da 1ª fixação não mudam. A caixa continua travada com operações feitas, porque marcá-la moveria a peça em X e Y embaixo delas.
2. **G58 e G59 no Siemens (N12).** Trocar o controle limpa o zero que o controle novo não tem: na fixação aberta, nas outras, nos lados do 4º eixo e no torno. Um arquivo Siemens com G58 ou G59 trava o Gerar até escolher outro zero, na fresa e no torno.
3. **Zeros G505 a G599 no Siemens.** A lista segue do G57 para o G505, nas fixações, nos lados do 4º eixo e no torno. O Code lê esses zeros, usa o valor da tabela e entende a linha da fixação e a do lado. No passo Posição do Setup, os G5xx que o programa chama ganham linha. Quantos existem depende da máquina, e o programa não confere isso.
4. **Texto do cartão da fixação.** Dizia que o Code não simula a troca de posição. Agora diz como ver a peça virar no `M00`.

**Investigado, sem corrigir (N13):** na F1 em STEP com duas fixações, o Code acusou G00 no material. O aviso é **falso**: o rápido para em Z2, que é exatamente o topo do bruto, e com várias fixações a simulação usa cubinhos que arredondam para cima. A fixação 1 sozinha não acusa nada, e com o rápido em Z2,2 o aviso some. Mas a folga ali é zero: um bruto um pouco mais alto que o desenho seria tocado em rápido.

**Testes:**
- Novos: `CamFixacoes3Tests` e `SiemensG505Tests` (Core) e `Fixacoes3ViewTests` (janela real, fotos em 1280×720).
- Os 8 G-codes de referência e as peças F1 e T1 não mudaram.
- Suíte do Core: 3.923 aprovados, 2 ignorados (já eram). O único que reprovou foi o do limite de lados, ajustado depois (abaixo), e passou.
- Tela: `FixacoesViewTests`, `Fixacoes3ViewTests` e `ZerosPorLadoViewTests`. Um caso do último falhou uma vez, rodando junto com os outros (leu a barra enquanto ainda dizia "Conferindo o percurso…"). Sozinho, passou três vezes seguidas.
- **Testes antigos alterados (4), com o sim do Igor na conversa em 29/12/2026. Nenhum foi apagado:**
  - `CamJobProgramTests.Lista_do_G5x_depende_do_controle`: o G58 trava, e a lista do Siemens vai até o G599.
  - `CamJobProgramTests.Arquivo_Siemens_com_G58_gera_o_mesmo_texto_de_antes`, agora `Arquivo_Siemens_com_G58_trava_ate_escolher_outro`.
  - `ZerosPorLadoTests.Limite_de_lados_e_o_do_controle`: o Siemens não para mais em 4 lados.
  - `LatheT1PrepTests.Aviso_de_valor_do_arquivo_fora_da_lista_nao_trava`, agora `Numero_do_arquivo_fora_da_faixa_so_avisa_e_zero_fora_da_lista_trava`.

**Não conferido:**
- O `.exe` do Windows e a máquina.
- A troca de controle no torno e as linhas G5xx no Setup: compilam, mas não têm teste de tela próprio.

**Pendente:**
- N13, sem ordem de correção.

**Como validar:** abrir a F1, clicar em "+ Fixação" e conferir que a 1ª não mudou. Com G58 numa das fixações, trocar para Siemens e conferir que o zero ficou vazio e o Gerar travou.
