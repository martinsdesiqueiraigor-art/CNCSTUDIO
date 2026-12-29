# CAM 12: Arquitetura-alvo (AS-IS e TO-BE)

> **Foto de 27/12/2026.** Parte dos defeitos citados aqui já foi corrigida: ver a [situação de cada um](11-diagnostico-tecnico.md#situação-dos-achados-em-28122026). O alvo com o que já saiu está em [ARQUITETURA](../../ARQUITETURA.md).

Commit auditado: 0d5765b

**Isto é recomendação, não decisão.** O AS-IS resume os outros documentos; o TO-BE é proposta do coordenador da auditoria.

## 1. Conclusão

**Não recomendo reescrever.** Um Core só, sem dependência de terceiros e com 3.573 testes passando é uma base boa. Os defeitos críticos são locais: cada um está em um ou dois métodos. O que falta são três peças que hoje não existem ou estão espalhadas:

1. um **validador de trajetória** que confira o movimento inteiro contra peça, bruto e fixação;
2. um **estoque que toda operação possa receber**;
3. a **superfície do CAD** guardada junto da malha.

## 2. AS-IS

```mermaid
flowchart LR
  STEP["STEP"] --> M["Malha de triângulos"]
  M --> REC1["Reconhecimento do CAM"]
  M --> REC2["Reconhecimento do Assist"]
  REC1 --> OP["Operações"]
  REC2 --> OP
  OP --> CALC["Cálculo de cada operação, sozinha"]
  CALC --> POS["Pós Fanuc ou Siemens"]
  POS --> G["G-code"]
  G --> SIM["Interpretador e remoção"]
  SIM --> AV["Avisos: não travam"]
  SIM -. "só resto 2D, resto 3D e começar no material" .-> CALC
```

## 3. TO-BE

```mermaid
flowchart LR
  STEP["STEP"] --> PECA["Modelo da peça: superfície exata + malha"]
  PECA --> REC["Reconhecimento único"]
  REC --> AS["Assist: planeja"]
  REC --> CAM["CAM: usuário cria"]
  AS --> OP["Lista de operações"]
  CAM --> OP
  OP --> CALC["Motor CAM"]
  EST["Estoque evolutivo"] --> CALC
  PECA --> CALC
  CALC --> VAL["Validador de trajetória"]
  PECA --> VAL
  EST --> VAL
  VAL -- "aprovado ou liberado de propósito" --> POS["Pós-processador"]
  POS --> G["G-code"]
  G --> SIM["Interpretador e remoção (Code)"]
  SIM --> EST
  SIM --> CMP["Compara com a trajetória do CAM"]
```

As responsabilidades não mudam: o **Assist** decide e propõe, o **CAM** calcula e gera, o **Code** lê o texto final e simula. O validador fica no Core e serve aos três.

## 4. Componente por componente

| Componente | Hoje | Precisa de peça nova? | Proposta |
|---|---|---|---|
| Core geométrico | 2D próprio; 3D só em triângulos | **Sim, em parte** | Guardar face, tipo e medida exata que o OpenCASCADE já lê, ligadas aos triângulos. É a base para fluxo de curva, forma em nível Z e medida exata de furo. O pacote atual dá pouco acesso: avaliar antes |
| Motor CAM | Funções puras, uma por estratégia | Não | Manter. Limpar trechos minúsculos num ponto só, antes do pós, e conferir de novo no pós |
| Gerenciador de operações | `CamJobBuilder` e `CamStockTimeline` | Não | Passar a ligação entre operações pela mesma regra dos rápidos; levar o bloqueio do banco para o Core |
| Assist | Regras fixas, reconhecimento próprio | Não | Um reconhecimento só com o CAM; cada feição diz de que lado abre |
| Estoque evolutivo | Existe, mas entra no cálculo em três casos | **Sim, uma interface** | Um tipo "material atual" aceito por qualquer operação, com escolha visível do usuário |
| Remoção de material | Mapa de alturas, voxels e torno | Não | Manter os três; acusar rápido também nos voxels |
| Simulador | Um motor, montado de dois jeitos | Não | O desktop usar `SimulationFactory.Create`, como web e CAM; um só conjunto de ajustes |
| Validador de trajetória | Não existe como peça; há conferências soltas | **Sim** | Ver a seção 5 |
| Pós-processadores | Dois, em código | Mais adiante | Só separar em arquivo quando houver uma terceira máquina real |
| Motor gráfico | OpenGL no desktop, three.js na web | Não | Manter. A cena já é descrita no Core, sem biblioteca gráfica |

## 5. O validador de trajetória

É a peça de maior retorno. Os críticos A2, A3, B1/C1, C2 e C3, e os altos A5, A6, A12, C4 e C5, têm a mesma raiz: **ninguém confere o movimento inteiro contra o que está em volta**.

| Pergunta | Entrada | Pegaria |
|---|---|---|
| O movimento de corte entra na peça pronta em algum ponto do caminho? | Trajetória, peça ou contorno | A2, A3, C3 |
| O rápido, inclusive o primeiro, passa por material? | Trajetória, estoque | B1, C1, C2, A12 |
| A descida vertical cai em material cheio? | Trajetória, estoque, tipo de ferramenta | A6, A9, C4 |
| A ferramenta passa pelo mordente ou pela castanha? | Trajetória, fixação | C5 |
| O giro cabe? | Bruto, distância ao eixo | A5 |
| O texto lido de volta é a mesma trajetória? | G-code, trajetória | A1, A4 em parte |

Regras:
- Roda sobre a trajetória do CAM **e** sobre o G-code lido. A diferença entre as duas é, ela mesma, um erro do pós.
- Resultado em três estados: conferido, com problema, **não conferido**. Nunca mostrar ✓ no que não foi conferido.
- "Grave" trava a geração, com liberação consciente. Hoje a regra escrita no código é só avisar (A14): mudar é decisão do Igor.

## 6. Ordem

| Passo | O que é | Depende de | Esforço |
|---|---|---|---|
| 1 | Corrigir os críticos, cada um com seu teste | nada | M |
| 2 | Primeira versão do validador: rápido, corte contra contorno e peça, texto igual à trajetória | 1 | M |
| 3 | Um caminho só de simulação e de ajustes, desktop e web | nada | P |
| 4 | Um reconhecimento só para CAM e Assist, com o lado de abertura | 1 | M |
| 5 | Estoque aceito por toda operação | 2 | G |
| 6 | Acabamento completo: varredura no raso, nível Z no íngreme | 2 | M |
| 7 | Superfície do CAD guardada com a malha | estudo do pacote STEP | G |
| 8 | Fluxo de curva, forma em nível Z, equidistante | 7 (equidistante pode sair da malha) | G |

## 7. O que não recomendo agora

- Dividir o Core em várias bibliotecas: há ciclos entre as pastas (D20) e nenhum ganho para o usuário.
- Trocar o desenho 3D ou a interface.
- IA no Assist antes de o reconhecimento dizer o lado de abertura de cada furo.
- Estratégia 3D nova antes do validador: herdaria o defeito do A3.

## Questões pendentes

- Quanto da superfície exata o pacote `OcctNet.Wrapper` 0.1.1 deixa ler. Sem isso, o passo 7 não tem esforço confiável.
- Custo de tempo do validador em peça grande: não medido.
- Os esforços P, M e G são julgamento, não medida.
