## ASSIST-TORNO-01: relatório

**Feito:**
- S1: cada material do Assist ganhou campos de torno (velocidade, avanço, passe e sobremetal), vazios até o usuário preencher. O arquivo da biblioteca continua na versão 1 e os antigos abrem iguais.
- S2: as operações e a ordem saem do perfil, da barra e da face do Trabalho torno: facear, desbaste e acabamento externo, furo de centro, furo, interno, canal de face e sangrar. O que a peça tem e o plano não cobre aparece em "Fora do plano".
- S3: ferramentas só do banco ativo do torno. A pastilha precisa alcançar o perfil; o raio do acabamento, caber nos cantos; a broca, ter Ø e comprimento de corte; a barra interna, caber no pré-furo e respeitar 4 × Ø; o bedame, caber na largura. Torneamento usa os dados do material; broca, os do cadastro (o avanço em mm/min vira mm por volta).
- S4: escolha Fresa ou Torno no alto do Assist, com as mesmas etapas. O que falta impede aplicar e a tela diz onde preencher. Aplicar troca as operações do Trabalho torno; se já houver, pergunta antes, e Desfazer volta. Imagens aprovadas pelo Igor em 22/12.
- S5: a T1 sem operações, com dados de corte preenchidos no teste, recebe as 8 operações com F1, F1, F2, F5, F6, F7, F8 e F9. O programa é gerado, a simulação não acusa G00 no material, aresta de trás nem suporte, e o corte termina em Z-73, a 3 mm da castanha.

**Testes:**
- Suíte completa do Core, em quatro partes: nenhuma falha, 2 ignorados, com o teste mestre (8 G-codes intactos). Build do App.
- Novos: `AssistTurningDataTests` (8), `LathePlanShapeTests` (12) e `LathePlannerTests` (18).
- Alterados: nenhum. Os arquivos da T1 não mudaram.
- App sem tela em 1280×720: preparar, sugerir, revisar, aplicar, cancelar a troca, trocar e desfazer.

**Limitações e pendências:**
- Não testado no .exe do Windows.
- Rosca e canal de alívio ficam para o CAM, antes do sangramento.
- No banco da T1 as brocas não têm rotação nem avanço: o plano mostra "Falta" até o cadastro ser completado.
- O banco não separa bedame de canal e de sangrar: com dois iguais, vale o que tem "sangr" no nome, e a tela deixa trocar. A profundidade que o bedame alcança também não está no cadastro e aparece em "Conferir".
- A bicada da broca é de 1 × Ø, como no plano da fresa. O interno usa o passe do material, que pode ser grande para uma barra fina.
- Abrir outro perfil apaga as distâncias digitadas na revisão.
- Achado, sem mudança aqui: o `T1.casillas-job` fura até Z-30 na ponta da broca, mas o perfil mostra o Ø12 cheio até Z-30 e a ponta em Z-33,605. O plano segue o perfil.

**Como validar:**
1. CAM › Torno: banco ativo "T1 aluminio", abrir `T1.casillas-job` e remover as operações.
2. Ferramentas: na F5 e na F6, preencher a rotação e o avanço Z.
3. Assist › Bibliotecas › Materiais: em Alumínio 6061, preencher os campos de torno.
4. Assist › Torno: escolher o material, ver as 8 operações em Sugerir e digitar as distâncias em Revisar.
5. Aplicar. No CAM: 8 operações prontas. Validar e Enviar ao Code para simular.
6. Aplicar de novo: a tela pergunta antes de trocar. Desfazer volta as de antes.
