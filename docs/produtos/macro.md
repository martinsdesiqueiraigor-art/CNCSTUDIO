# Macro

**O que é:** geradores de programa. Você preenche os campos e recebe o programa pronto para abrir no Code.
**Onde roda:** web e desktop. Pede conta com teste ou licença.

## Pronto
Nove geradores de fresa, com saída Fanuc ou Siemens:
- furação em círculo e em grade;
- bolsão retangular e circular;
- rasgo e faceamento;
- furo helicoidal e rosca helicoidal;
- texto em gravação.

Duas saídas em cada controle (o texto só tem a primeira):
- **Programa pronto:** cada posição e passe escritos.
- **Calculado no controle:** no Fanuc, chamada G65 com a macro junto; no Siemens, dados em R1, R2… no começo do programa, num arquivo só (`.mpf`).

## Limites
- Só fresa: sem torno.
- Siemens: sintaxe dos ciclos ainda não conferida no manual do comando.
- Os programas não rodaram em máquina: simule antes.

## Próximos passos
- O Igor decidiu em 18/12 que Macro e Otimizador passam a ser recursos do Code, sem cartão próprio (CODE-RECURSOS-01, ainda sem ficha).
- MACRO-4EIXO-01, também sem ficha: trazer para cá o texto no cilindro e a face girada do CAM rápido.

## Código
Core `src/CncStudio.Core/Generators/`; web `MainView.Generators.cs` e `wwwroot/generators-ui.js`; desktop `Modules/MacroView`. Macros Fanuc e ajuda em `samples/macros/geradores/`; modelos Siemens em `samples/macros/geradores/siemens/`. O que muda entre os controles fica em `ProgramWriter.cs`.
