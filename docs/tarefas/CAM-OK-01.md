# Ficha CAM-OK-01: OK, Cancelar e valores iniciais no CAM da fresa
Tamanho: G · Aprovada pelo Igor em 24/12 ("Aprovar como está")
Base: origin/dev em a987cec · Ramo: ajuste-CAM-OK-01
Objetivo: mudar um campo da operação não recalcula nada até o OK, Cancelar volta como estava, e a operação nova começa com os valores do usuário em vez de números fixos do programa.
Pode mexer: `CamJob`, `CamJobJson`, `CamJobInfo` e classe nova no Core; `JobView`, `CamTree`, `CamOpRow`, `JobBar`, `MillJobSceneView`, `CamView`, `AppSettings` e a ligação em `MainWindow` no App.
Não pode mexer: torno, cálculo de trajetória, Assist, tela do Code.
Testes autorizados a mudar: nenhum. Se algum precisar: parar e perguntar.
Programas de referência: nenhum previsto para mudar.

## O que muda
- **OK e Cancelar:** mudar um campo só o marca em amarelo, com "era 25" ao lado. OK (ou Enter) aplica tudo de uma vez: um cálculo e um Desfazer. Cancelar devolve todos os campos. Campo vazio não trava o OK.
- **Com mudança à espera:** Gerar, Enviar, Copiar, Salvar programa e Desfazer ficam bloqueados, com "Falta aplicar" na barra. O 3D diz que a trajetória é a de antes, e a árvore marca a operação com "sem aplicar". A caixa e o olho da árvore continuam valendo na hora.
- **Sair com mudança à espera** (outra operação, outra aba, ação na árvore, Validar, salvar, abrir, novo, fechar o programa): pergunta Aplicar, Descartar ou Continuar editando. Esc não cancela as mudanças.
- **Valores iniciais:** linha na árvore entre Ferramentas e a fixação, com 10 campos que nascem vazios. Alturas: Z seguro e Z de aproximação (acima do topo), Z topo da peça, Passe em Z. Contorno: Sobremetal, Raio de entrada. Bolsão: Passo lateral, Sobremetal de acabamento, Raio de entrada. Faceamento: Passo lateral.
- **Operação nova:** nasce com o valor do usuário ou vazia. O topo e o fundo lidos da peça ganham. Vazio só fica pendente onde a operação usa o campo. Rotação e avanços continuam vindo do armário.
- **Onde ficam:** no trabalho. "Usar também em trabalhos novos" guarda uma cópia no PC. Mudar depois não mexe nas operações que já existem.

Fora: campos próprios do 3D, do adaptativo, do chanfro e da furação nascem como hoje; texto no cilindro não muda; operações do Assist ficam com os valores que ele mostra.

## Fatias
1. OK e Cancelar nas Propriedades.
2. Bloqueios e pergunta ao sair.
3. Valores iniciais.
4. Conferência: fotos com a F1 e relatório.

## Pronto quando (Windows)
- F1, op. 10: mudar Z seguro e Z de aproximação não recalcula nada; OK calcula uma vez; Desfazer volta os dois juntos.
- Cancelar devolve os campos, e o programa fica igual.
- F1, op. 7: escolher o limite na peça e cancelar deixa "Peça inteira", sem contorno sobrando na árvore.
- Com mudança à espera, Gerar fica bloqueado e trocar de operação abre a pergunta.
- Sem valores iniciais, um contorno novo do desenho nasce com as alturas vazias; com eles, nasce preenchido, menos o Z fundo.
- Salvar e abrir de novo mantém os valores iniciais.
