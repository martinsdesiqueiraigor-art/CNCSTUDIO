## ASSIST-FIXAR-01: relatório

**Feito:**
- S1: o Assist confere a morsa escolhida contra o bruto e o plano: abertura, pega, comprimento do mordente e quantos mm cada operação entra nele. A conta do contorno usa o percurso que o CAM gera, com o raio da fresa e as entradas e saídas.
- S2: quadro "Morsa (opcional)" na tela Revisar, com os três campos vazios no começo. Avisa e deixa aplicar, como o Igor escolheu em 22/12. Imagem aprovada pelo Igor em 22/12.
- S3: F1 em STEP pelo App sem tela, com pega de 10 mm: o contorno entra 10 mm no mordente e pode ir até 30 mm. Com 30 mm o aviso some. Na Morsa 4", avisa que o bruto de 124 mm sobra do mordente de 100 mm; na de 5", não avisa. Ao aplicar, a Fixação do Trabalho ficou "Morsa 5" (125 mm), aperto em Y, pega 10 mm".

**Testes:**
- Suíte completa do Core, em quatro partes: nenhuma falha, 2 ignorados, com o teste mestre (8 G-codes intactos). Build do App.
- Novos: `ViseCheckTests` (6).
- Alterados: nenhum.

**Limitações e pendências:**
- Não testado no .exe do Windows.
- A conferência é só de medidas. Força de aperto, calço, corpo da morsa e suporte da ferramenta não entram.
- Só bruto em bloco. Cilindro, tubo e STEP: a tela diz que não confere.
- Se a Fixação do Trabalho já tem texto, ele fica como está, mesmo diferente da morsa escolhida.
- O "Teste rápido" não mudou: continua comparando o comprimento do mordente com a largura digitada, porque não pede o comprimento da peça.
- As medidas das morsas da biblioteca são rascunho e esperam a revisão do Igor.

**Como validar:**
1. CAM › Fresa: banco ativo "F1 aluminio", abrir `F1.step` como peça e definir o bruto de 124 × 94 × 40.
2. Assist: sugerir o plano pela peça STEP e ir em Revisar. Digitar o topo da peça 0.
3. No quadro Morsa: Morsa 5", aperto em Y, pega 10. A tela avisa os 10 mm no mordente.
4. Trocar a profundidade do contorno para 30: o aviso some.
5. Aplicar e abrir a Fixação do Trabalho: a morsa está lá.
