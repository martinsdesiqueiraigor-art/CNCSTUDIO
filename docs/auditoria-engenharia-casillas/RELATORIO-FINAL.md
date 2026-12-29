# Relatório final da auditoria

> **Foto de 27/12/2026.** Parte dos defeitos citados aqui já foi corrigida: ver a [situação de cada um](CAM/11-diagnostico-tecnico.md#situação-dos-achados-em-28122026). Os sete críticos foram corrigidos em 27/12.

Commit auditado: `0d5765b` (CNCSTUDIO, `dev`, com o PR 386) · 27/12/2026 · **Situação: concluída, com as pendências do item 9**

## 1. Resumo para o dono do produto

O Casillas tem uma base boa. CAM, Code e Assist usam o mesmo núcleo, escrito em casa, e os 3.573 testes que rodaram nele passaram. **Não precisa reescrever.**

Mas a auditoria achou **sete defeitos críticos**, que podem gerar programa errado ou esconder uma batida. Todos foram reproduzidos duas vezes. Os testes não pegam nenhum deles.

1. **Volta inteira no lugar de um cantinho.** Em desenho DXF com cantos redondos girados, um arco minúsculo pode virar um círculo completo. No teste a fresa passou 10 mm da parede.
2. **Entrada em arco bate na parede da frente** quando o rasgo é estreito.
3. **Acabamento 3D por varredura morde a peça** ao lado de parede em pé: de 0,13 a 0,33 mm.
4. **Torno ignora a segunda velocidade.** Duas operações seguidas com a mesma ferramenta usam a Vc e o limite de rotação da primeira.
5. **O "✓ G00 no material: nenhum" pode mentir.** A primeira descida depois da troca de ferramenta não é conferida, no CAM nem no Code.
6. **Furação pela peça 3D** pode aproximar em rápido por dentro da peça, quando o furo não abre em cima.
7. **O Assist fura por cima um furo que só abre por baixo.**

**O que fazer primeiro:** corrigir esses sete, cada um com um teste. Depois criar um conferidor único de trajetória, porque quase todos nasceram da mesma falta. Só então estratégia nova.

**Comparado com a lista do hyperMILL:** das 19 estratégias, temos 3 completas (bolsão, contorno e facear), 9 em parte e 7 faltam. O 2.5D está perto do uso normal. O 3D faz desbaste e dois acabamentos, e o maior limite é o programa trabalhar só com triângulos, sem a superfície original do CAD.

Nada foi testado em máquina real. Até a correção: conferir na tela a primeira descida de cada ferramenta e rodar no ar.

## 2. Estado real de cada módulo

| Módulo | O que está firme | O que está frágil |
|---|---|---|
| **CAM fresa** | Facear, bolsões em 5 estratégias, adaptativo, resto 2D e 3D, desbaste 3D, nível Z, chanfro, furação | Contorno (A1, A2), varredura 3D (A3), furação do 3D (C2), 3+2 experimental, ligação entre operações (A12) |
| **CAM torno** | Externo, interno, face, furo, rosca, canais e corte, com G-code de referência em Fanuc | Troca de velocidade (A4), sem estoque no cálculo, sem referência completa em Siemens |
| **Code** | Lê Fanuc, Siemens e MCS; macro; ciclos; remove material nos três tipos de bruto | Primeira descida (B1 a B3), peça girada (B4, D1), G41/G42 em caso difícil (B5, B6), alguns ciclos e códigos Siemens |
| **Assist** | Furo passante, bolsão com ilha, degrau, contorno e plano de torno; revisão obrigatória | Lado de abertura do furo (C3), furo cego grande (C4), morsa (C5), rebaixo (C7). Não faceia nem faz 3D |

O Assist usa **regras fixas, não IA**. Tela do desktop, tela da web e leitura no Windows: não validadas aqui.

## 3. Estratégias e comparação com o mercado

Referência só de conceito. Evidência no código e detalhe de cada linha: [CAM/02](CAM/02-catalogo-estrategias.md#comparação-com-o-mercado).

| 2.5D | Situação | O que falta |
|---|---|---|
| Bolsões | **Temos** | Corrigir A1 e A2 |
| Bolsões retangulares e inclinados | Em parte | Fundo ou parede inclinada; ler o plano do 3D |
| Contorno | **Temos** | Corrigir A1 e A2; contorno aberto; vários passes laterais |
| Contorno em modelo 3D | Em parte | Conferir contra o resto da peça; Z variável |
| Contorno inclinado | Falta | Parede com ângulo de saída |
| Restos | Em parte | Só cantos por contorno; face girada; bruto STEP |
| Facear | **Temos** | Seguir o contorno real; escolher o ângulo |
| Mergulho | Falta | Desbaste em mergulhos |
| Indexação multieixos | Em parte | Corrigir A5; plano lido do 3D; prova em máquina |

| 3D | Situação | O que falta |
|---|---|---|
| Desbaste de estoque arbitrário | Em parte | Bruto STEP ou STL e sobra da operação anterior |
| Desbaste otimizado | Em parte | Carga constante em 3D |
| Acabamento completo | Em parte | Juntar varredura e nível Z pelo ângulo |
| Equidistante | Falta | Distância medida na superfície |
| Nível Z | Em parte | Parede em pé; fresa toroidal e de topo |
| Forma em nível Z | Falta | Reconhecer superfícies íngremes |
| Caminho livre | Falta | Seguir curva aberta |
| Fluxo de curva | Falta | Precisa da superfície do CAD |
| Nervuras e ranhuras | Falta | O botão Ranhura é "em breve" |
| Restos automático | Em parte | Escolher sozinho a sequência de fresas |

**Resultado:** 3 temos, 9 em parte, 7 faltam. "Temos" quer dizer que faz o caso normal, não que está sem defeito.

## 4. Estoque, simulação e integração

- **A operação recebe o bruto da anterior?** Por padrão, não. Só no resto 2D, no resto 3D e em "começar no material". Provado rodando nos bolsões e no resto 2D; no resto da lista, por leitura. [CAM/05](CAM/05-estoque-evolutivo.md)
- **O CAM simula o G-code, não a trajetória interna.** É bom, porque erro do pós aparece. O limite é que CAM e Code usam o mesmo leitor: se ele erra, os dois erram. [CAM/06](CAM/06-simulacao-virtual.md)
- **Integração:** o Assist entrega operações no formato do próprio CAM, sem segundo motor. O CAM passa ao Code o programa e um pacote com bruto, ferramentas e zero. [INTEGRATION](INTEGRATION/README.md)
- **Perdas no caminho:** superfícies do STEP na leitura; lado de abertura do furo no Assist; material e medidas da morsa na ida ao Code.
- **Web e desktop** usam o mesmo motor com ajustes diferentes e podem dar resultados diferentes (B16, D1).

## 5. Problemas por gravidade

Lista completa com evidência e como reproduzir: [CAM/11](CAM/11-diagnostico-tecnico.md).

### Críticos: G-code errado ou colisão escondida

| # | Problema | Achado | Onde |
|---|---|---|---|
| 1 | Arco minúsculo vira volta inteira (fresa e torno) | A1 | `src/CncStudio.Core/Cam/CamPost.cs:377-436`, `src/CncStudio.Core/Cam/Contour.cs:155-168` |
| 2 | Arco de entrada invade a parede oposta | A2 | `src/CncStudio.Core/Cam/Operations.cs:291-399` |
| 3 | Varredura 3D corta a peça entre dois pontos | A3 | `src/CncStudio.Core/Cam3D/SurfaceFinish.cs:132-144` |
| 4 | Torno mantém Vc e limite de rotação da operação anterior | A4 | `src/CncStudio.Core/Cam/LathePost.cs:132,159` |
| 5 | Primeira descida em rápido não é conferida | B1, B2, B3, C1, D4 | `src/CncStudio.Core/Execution/MachineExecutor.cs:243-249`, `src/CncStudio.Core/Simulation/MaterialSimulator.cs:297` |
| 6 | Furação da peça 3D aproxima dentro da peça | C2 | `src/CncStudio.Core/Cam/JobFromGeometry.cs:551-585` |
| 7 | Assist fura por cima o que só abre por baixo | C3 | `src/CncStudio.Core/Assist/StepPlanSource.cs:98-102` |

### Altos

| Problema | Achado |
|---|---|
| Com a peça girada, nenhum rápido no material é acusado; no desktop sem perfil de máquina, nada é cortado | B4, D1 |
| Pré-furo aceito sem comparar Ø e profundidade: a fresa mergulha em material cheio | A6, C4 |
| Giro do 4º eixo e 3+2 não considera a quina da peça | A5 |
| Rápido em diagonal entre operações da mesma ferramenta | A12 |
| DXF com entidade espelhada lido no lugar errado | A8 |
| Conferência da morsa aprova degrau que entra no mordente | C5 |
| G41 para G42 sem G40 desenhado do lado errado; contorno estreito demais sem aviso | B5, B6 |
| Desenho válido recusado por "deslocamento não cabe" | A7 |
| Arquivo de configuração estragado vira padrão e é regravado: perde zeros, setups e perfis | D2 |
| No `main`, a web é publicada mesmo com teste falhando | D3 |

### Médios e baixos

São 33 médios e 16 baixos. Os que mais pesam: textos da tela que induzem a erro de zero (A10, C6), desbaste 3D em linhas que mergulha a prumo (A9), falta de referência Siemens (D5) e itens de licença de terceiros (D9 a D12).

## 6. Arquitetura recomendada

Manter o Core único e acrescentar três peças: **validador de trajetória**, **estoque que toda operação aceite** e **superfície do CAD junto da malha**. Hoje e proposta, separados: [CAM/12](CAM/12-arquitetura-alvo.md).

## 7. Roadmap

Esforço P, M ou G é julgamento do coordenador, não medida. Risco é o de mexer.

| # | Item | Benefício | Esforço | Risco | Depende de |
|---|---|---|---|---|---|
| 1 | Conferir a primeira descida e nunca dar ✓ no que não foi conferido (B1, B4, D1) | A simulação volta a ser confiável | P | Baixo: vai acusar programas antigos | nada |
| 2 | Arco minúsculo e deslocamento quase tangente (A1, A7) | Fim da volta inteira | P | Médio: pode mudar G-code de referência | nada |
| 3 | Vc e limite de rotação no torno (A4) | Segurança do fuso | P | Baixo | nada |
| 4 | Entrada em arco e pré-furo (A2, A6, C4) | Fim do corte na parede e do mergulho cego | M | Médio | nada |
| 5 | Lado de abertura do furo, no CAM e no Assist (C2, C3) | Furação certa pela peça 3D | M | Médio | nada |
| 6 | Varredura conferida entre os pontos (A3) | Acabamento sem morder | M | Médio: mais tempo de cálculo | nada |
| 7 | Proteger o arquivo de configuração; web só publica com teste verde (D2, D3) | Sem perda de dados nem publicação quebrada | P | Baixo | nada |
| 8 | Validador de trajetória, com trava para "Grave" | Pega a família inteira de defeitos | M a G | Médio | 1 a 6 |
| 9 | Demais altos: quina no giro, rápido entre operações, DXF espelhado, morsa, G41/G42 | Menos risco de batida | M | Médio | nada |
| 10 | Contorno aberto e vários passes laterais | Completa o 2.5D | M | Baixo | 2, 4 |
| 11 | Acabamento completo: varredura no raso, nível Z no íngreme | Maior ganho no 3D com o que já existe | M | Médio | 6, 8 |
| 12 | Estoque em toda operação e bruto STEP | Menos corte no ar; desbaste de fundido | G | Alto | 8 |
| 13 | Superfície do CAD junto da malha | Abre fluxo de curva e forma em nível Z | G | Alto | estudo do pacote STEP |

## 8. Testes

Detalhe e passos: [CAM/10](CAM/10-testes-desempenho.md).

| Ação | O quê |
|---|---|
| **Criar** | Um para cada crítico e alto; Siemens de referência para 3D, chanfro, adaptativo, resto e torno; nível Z e resto 3D; `config.json` estragado; montagem da simulação no desktop |
| **Religar** | `T1Tests.Trabalho_T1_sem_rapido_no_material`: o motivo de estar desligado não vale mais |
| **Juntar ou remover** | 3 repetidos, 1 sem nenhuma conferência, 1 que quase só mede tempo e 1 com nome que promete tempo e não confere |
| **Rever** | `RenderingTests.G00DentroDaBarraEhColisaoMasOPrimeiroMovimentoNao`: fixa de propósito parte do problema 5 |

**Há teste demais?** Não. Os repetidos somam menos de 0,1 s; apagar não acelera. O tempo está em `AdaptiveTests`, com 182 dos 568 segundos somados.

## 9. O que não foi validado

- **Máquina real:** nada.
- **Telas:** nenhuma foi aberta. Os testes de tela do desktop só rodam no Windows e aqui abortaram. A web não foi compilada.
- **STEP no Windows, porta serial, OpenGL e velocidade de tela.**
- **A1 em contorno vindo de STEP.** Os programas da F1 não mostram o caso, mas não foi medido.
- **C2 e C3** usaram malhas criadas para a prova, sem passar pelo leitor de STEP.
- **Dados de corte** do Assist: rascunho, não comparados com catálogo.
- **Regras de Fanuc e Siemens** citadas: conhecimento geral, não conferidas em manual.
- **Licenças:** o que o pacote declara foi lido; a LGPL do OpenCASCADE dentro do `.exe` pede parecer jurídico.

## Ficha da auditoria

| Item | Valor |
|---|---|
| Commit | `0d5765bc2a7029abbd5e5f2f879e09a4400dcc3f` |
| Agentes | Coordenador e 4 em paralelo: A (CAM e geometria), B (Code, estoque, simulação, gráfico), C (Assist e integração), D (arquitetura, dependências, testes) |
| Revisão | 16 causas (críticas e altas) reabertas pelo coordenador; provas rodadas de novo onde havia prova. Citações de arquivo e linha conferidas por script |
| Core | 3.575 testes: 3.573 passaram, 0 falharam, 2 desligados |
| STEP | 9 de 9 |
| Tela do desktop | Sem resultado (precisa de Windows) |
| JavaScript do DNC e firmware | 7 de 7 e 37 de 37, rodados à mão |
| Ajustes ao pedido | "Validada" nunca quer dizer máquina real. A pasta foi copiada para `docs/` por ordem do Igor, depois da auditoria |
