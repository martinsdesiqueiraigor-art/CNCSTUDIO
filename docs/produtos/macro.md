# Macro

**O que é:** geradores de programa. Você preenche os campos e recebe o programa pronto para abrir no Code.
**Onde roda:** web e desktop. Pede conta com teste ou licença.

## Pronto
Nove geradores de fresa, com saída Fanuc:
- furação em círculo e em grade;
- bolsão retangular e circular;
- rasgo e faceamento;
- furo helicoidal e rosca helicoidal;
- texto em gravação.

## Limites
- Só fresa e só Fanuc: sem torno e sem Siemens.
- Os programas não rodaram em máquina: simule antes.

## Próximos passos
- O Igor decidiu em 18/12 que Macro e Otimizador passam a ser recursos do Code, sem cartão próprio (CODE-RECURSOS-01, ainda sem ficha).
- MACRO-4EIXO-01, também sem ficha: trazer para cá o texto no cilindro e a face girada do CAM rápido.

## Código
Core `src/CncStudio.Core/Generators/`; web `MainView.Generators.cs` e `wwwroot/generators-ui.js`; desktop `Modules/MacroView`. Ajuda de geradores em `samples/macros/geradores/`.
