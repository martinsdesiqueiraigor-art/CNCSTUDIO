<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoH9ENXxz5Zi8XeNDhvz1vvg)_

# Volta LINHA-SIM-01: a simulação acompanha a linha do editor

Pedido do Igor em 16/12 (tarefa P, sem ficha separada): mudando de linha no editor, a simulação 2D e 3D vai ao fim daquela linha, mesmo sem play; digitando, a simulação acompanha.

## O que mudou
- **Core** `Editing/LineStep.StepsForLine`: dada a linha do último movimento de cada passo, diz quantos passos executar para ficar no fim da linha do cursor.
  - Linha com movimento: fim dela; ciclo com vários passes (G71, G76, CYCLE95…): último passe.
  - Linha sem movimento (comentário, vazia, só M/S/T): fica no fim da última linha com movimento antes dela.
  - Antes do primeiro movimento: início (passo 0). Depois do último: simulação completa.
  - Linha que aparece mais de uma vez (sub-rotina chamada duas vezes): vale a primeira passagem.
- **Web** `MainView.axaml.cs`:
  - `BuildSteps` guarda `_stepLines` (linha de cada passo).
  - `FollowCaret()` é chamado quando o cursor muda (toque, setas, Teclado CNC, ◀T/T▶, busca, toque no 2D) e depois da análise que segue a digitação, do editor nativo do celular (Aplicar) e das ferramentas de texto (renumerar etc.).
  - Sem laço: o passo só rola o editor (`ScrollToLine`), não mexe no cursor.
  - Com play rodando, a simulação salta para a linha e continua tocando dali. Se o cursor for para depois do último movimento, o play para (simulação completa).
  - Ao abrir ou restaurar o programa (passo guardado em `cc.step`), não segue o cursor: vale o passo guardado.
  - Enquanto a análise está pendente (digitando), espera ela terminar para seguir, para não pular com a análise velha.

## Conferido
- Testes novos `LinhaSim01Tests` (8), incluindo um torno com G71 real (vários passes na mesma linha).
- Suíte do Core: 2715 aprovados, 2 pulados (já eram), teste mestre incluído.
- `CncStudio.Web` compila em Release sem aviso.

## Não conferido
- Na tela, no navegador: o Igor pediu para não testar com fotos; ele confere no celular.
- No celular o editor de texto nativo cobre a tela: a simulação vai à linha do cursor ao tocar em **Aplicar**, não letra a letra. Pelo Teclado CNC (que escreve direto no editor) acompanha letra a letra.
- Desktop (`CncStudio.App`) não mudou.

## Testes alterados
Nenhum. Nenhum G-code de referência mudou.

## Decisões pendentes
- Hoje sempre segue: tocar na linha 1 mostra o início (peça sem nada). Se incomodar, dá para pôr uma chave "Seguir o editor" nas Configurações.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dw58BdEyunW6uMFf4G
