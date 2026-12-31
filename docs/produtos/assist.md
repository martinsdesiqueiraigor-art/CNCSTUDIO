# Assist

**O que é:** ajuda a planejar peças de fresa e de torno, e a orçar as de fresa.
**Onde roda:** só no desktop. Na web o cartão avisa que ele está no Code para Windows.

**Atualizado em** 31/12/2026, até o PR 416.

## Pronto
- **Plano:** abre DXF ou STEP, sugere as operações e mostra o plano para revisar. O material é obrigatório; profundidades, alturas e soltura da peça são digitadas por você.
- **Ferramentas do plano:** só as dos armários da fresa, os mesmos do CAM (F). Sem ferramenta certa, a operação fica fora e a tela diz o que cadastrar. A fresa usa o corte calculado pelo material; a broca, o do cadastro e, no que faltar, o dado de broca do material. Sem nenhum dos dois, o furo fica fora e a tela pede o dado. O T no magazine é sugerido e pode ser trocado na revisão.
- **Estratégias (STEP ou STL):** um cartão por parte da peça, com até três opções e a recomendada marcada. Trocar refaz o plano.
- **Banco da peça:** o Assist procura em todos os bancos da fresa; ao aplicar, cria um banco com as ferramentas do plano e o deixa ativo. Os outros não mudam.
- **Conferência do percurso:** a revisão mostra, antes de aplicar, o que o conferidor do CAM achou. Só informa; quem trava é o Gerar do CAM.
- **Limites da escolha:** avanço por dente até 0,8% do Ø da fresa, e fresa com profundidade acima de 5 vezes o Ø só se nenhuma outra fizer, com aviso.
- **Peça STEP:** lê contorno, furos, bolsões (fechados e abertos de um lado), degraus, rebaixos e janelas passantes, com a profundidade do modelo. O rebaixo com furo no meio é da fresa, com fundo plano; a broca começa dali. Na janela de canto vivo, o cartão diz o raio que a fresa deixa. O fundo de furo cego não vira bolsão, e só vira ilha o que sobe do fundo. Ficam fora, com aviso: furo a mais de 0,5° (com Ø e ângulo), furo de lado (com o lado), face com a peça por cima e superfície curva.
- **Nome das regiões (STEP ou STL):** degrau, bolsão, rebaixo, janela e furo têm nome fixo, o mesmo da árvore do CAM. Não muda ao virar a peça nem ao trocar de fixação. O cartão diz por onde a região abre, e Renomear troca o nome nas duas telas; ele fica salvo no trabalho. Se o arquivo da peça mudar e a região não estiver no mesmo lugar, a tela avisa.
- **Por quê:** cada cartão escolhido diz a regra que levou à ferramenta: Ø, canto, alcance ou o que cabe. Não fala de rigidez nem de potência, que o Assist não calcula.
- **Peça virada:** o que não abre por cima aparece numa lista, com o nome, por onde abre agora e se já foi usinado.
- **Peça deitada:** quando a borda lida não cobre a peça toda, o contorno fica fora do plano, com o motivo.
- **Já usinado (STEP ou STL):** o que uma operação desta fixação ou das anteriores já fez fica fora do plano, com quem fez. Precisa de duas provas: a operação e a simulação sem material ali. Com uma só, a parte continua sugerida, com aviso. Dá para mandar fazer de novo.
- **Faceamento (STEP ou STL):** com sobra em cima no bruto do Trabalho, é a primeira operação, em qualquer fixação. Cobre o bruto todo e passa 1 mm em cada lado. Usa a maior fresa de facear ou de topo do armário com o cadastro completo, e dá para recusar. A altura vem do bruto, sem digitar. O "já usinado" conta com essa sobra fora: na peça virada, o que foi feito antes não volta.
- **Comprimento de corte:** ferramenta que não alcança o fundo não entra; a tela diz quantos milímetros faltam. Vale para DXF e STEP.
- **Furo passante:** a ponta da broca desce além do fundo, mais a saída que você digita na revisão (uma para todos os furos). Vale quando a profundidade é igual à espessura da peça; mais fundo que isso fica como digitado.
- **Bolsão de canto pequeno e canal:** desbaste adaptativo, com a fresa maior no desbaste e a que entra no canto só no resto. Largura de corte sugerida: 15% do diâmetro.
- **Morsa:** na revisão, você escolhe a morsa da biblioteca, o sentido do aperto e a pega. O Assist confere abertura, pega e comprimento, e avisa quando acha uma operação que entra no mordente. Quando não acha, diz "não conferida", porque o degrau de borda aberta não é visto. Ao aplicar, a morsa vai para a Fixação do Trabalho se ela estiver vazia.
- **Torno:** lê o perfil, a barra e a fixação do Trabalho torno do CAM e sugere facear, desbaste e acabamento externo, furo de centro, furo, interno, canal de face e sangramento, na ordem de máquina. As ferramentas vêm do banco ativo do torno e podem ser trocadas. O torneamento usa os dados de torno do material; a broca, os do cadastro. O que não foi informado aparece como "Falta" e impede aplicar.
- **Orçamento:** usa o tempo simulado do Trabalho fresa do CAM ou do programa aberto no Code (o usuário escolhe) e os valores digitados pelo usinador, e gera a proposta. Avisa as partes que o plano aplicado deixou fora e quando o resultado ficou desatualizado.
- **Bibliotecas:** materiais, morsas e castanhas de torno, com arquivo próprio para salvar e abrir.
- **Teste rápido:** sugere o corte e a fixação pela medida da peça.

## Limites
- O plano de fresa é só 2D. Não sugere chanfro, que o CAM já faz. No DXF também não sugere faceamento.
- O plano de torno não vê rosca nem canal de alívio: eles são acrescentados no CAM. Tubo, furo com rebaixo e segunda fixação ficam fora.
- Os dados de torno e os de broca dos materiais começam vazios.
- "Já usinado" compara o programado e o simulado. Não sabe se a peça foi cortada de verdade nem a medida real. No plano por DXF não há essa conferência.
- Janela com parede inclinada ou com raio na borda fica fora, com aviso.
- Bolsão aberto com outra parte da peça no caminho da saída fica fora, com aviso.
- O bolsão com resto só gera no CAM depois de definir o bruto.
- Os outros passos do plano da peça inteira (separar por fixação) e o painel do Assist dentro do CAM ainda não existem.
- Da fixação, só as medidas da morsa são conferidas, com bruto em bloco. Força, calço, corpo da morsa, grampos e vácuo não são verificados.
- Os itens iniciais das bibliotecas são rascunho, sem revisão.

## Falta conferir
- O faceamento como primeira operação, no `.exe` com a F3 (PECA-INTEIRA-01A, PR 411). Teste dispensado pelo Igor.
- Uso no `.exe` com DXF e STEP de peças reais, na fresa e no torno.
- Revisão dos dados de material, morsa e castanha pelo Igor.

## Próximos passos
Ordem registrada no [plano mestre](../PLANO-MESTRE.md).

## Código
Core `src/CncStudio.Core/Assist/`; telas `src/CncStudio.App/Modules/AssistView*.cs`.
