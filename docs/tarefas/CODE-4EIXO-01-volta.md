# Volta CODE-4EIXO-01: botão do 4º eixo e 3D certo ao reabrir o programa salvo

Ficha: `docs/tarefas/CODE-4EIXO-01.md` (caminho escolhido pelo Igor em 18/12: linha no programa + detecção).

## O que mudou
- **Core** `Scene/RotaryProgramHeader.cs` (novo): `Note`/`Insert` escrevem a linha `4O EIXO B NA MESA CENTRO X.. Z.. [INVERTIDO]` (A usa Y e Z) logo depois da marca do CAM, no comentário do comando (Fanuc "( )", Siemens ";"). `Read` lê a linha (letra e centro precisam casar). `Supposed` dá o giro com centro no zero da peça quando A/B giram e não há linha (só fresa; C sozinho não conta). `SupposedWarning` = aviso na primeira linha que gira a mesa.
- **Core** `CamQuickJson`: face girada e texto no cilindro escrevem a linha (`WithAxisNote`). `CamPost` não mudou.
- **Web** `MainView.axaml.cs` `Analyze`: giro do CAM recém-gerado; senão a linha; senão, com A/B girados, analisa de novo com o centro suposto e põe o aviso "4º eixo: o programa não diz onde fica o centro do eixo..." na lista de avisos.

## Conferido
- Suíte do Core: 2770 verdes (2 pulados de sempre), com o teste mestre (8 G-codes) dentro. `Code4Eixo01Tests` (10) e `CamQuickJsonTests` verdes depois do ajuste do aviso.
- Web publicada na nuvem (Chromium, 1280×720, "Usar sem conta"), abrindo o programa do Igor (`cam3`) pelo Abrir:
  - sem a linha: o botão do 4º eixo aparece e os avisos passam de 2 para 3 (o novo na linha `B90.`);
  - com a linha: botão aparece, 2 avisos;
  - 3D com a linha: os percursos ficam nas faces laterais (B90 e B180), não em cima.
- Fotos: project files `code-4eixo-01/fotos/`.

## Não deu para conferir
- Gerar pelo CAM web na tela e salvar/reabrir de ponta a ponta (sem conta não salva; o teste do Core cobre a linha gerada pelo CAM web).
- Simulação completa no 3D (sem conta a simulação não roda; a foto mostra os percursos).
- .exe: não mudou (usa o perfil da máquina).

## Testes alterados
Nenhum.

## Decisões pendentes
- Programas do Macro 4º eixo (MACRO-4EIXO-01) podem escrever a mesma linha.
- A lentidão da simulação com essa vista é da SIM-LEVE-01.
