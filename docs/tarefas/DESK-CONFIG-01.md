# DESK-CONFIG-01: Configurações no estilo novo (tela 10)

**Tamanho:** M. **Referência:** `desk-telas-02/10-configuracoes.png`. **Ramo:** `claude/desk-config-01` (ficha) → código só com OK do Igor.

## Hoje (conferido no código)
`MachineSettingsDialog` tem 4 abas (Ferramentas, Zeros de peça, Limites de curso, Programa) sobre **uma só configuração** (`AppSettings`: RapidRate, MaxSpindle, ToolChangeSeconds, WorkOffsets, TravelLimits*, números sem ponto). Não existe lista de perfis de máquina no desktop (`MachineProfiles` é do CAM). Ferramentas já foram para o Setup (DESK-CODE-01).

## O que a imagem pede e o que o Core usa
| Campo da imagem | Existe? |
|---|---|
| Rápido G00, troca de ferramenta, rotação máxima | sim (RapidRate, ToolChangeSeconds, MaxSpindle) |
| Limites de curso X/Y/Z, Zeros G54–G56 | sim (TravelLimits*, WorkOffsets) |
| Tipo (Fresa/Torno), Controle (Fanuc/Siemens/MCS) | só por programa (detecção); não é da configuração |
| Avanço máximo | **não** (nada na simulação usa) |
| Perfis nomeados (Nova/Duplicar/Exportar) | **não** |
| Editor, Cores, Simulação, Pastas, Atualizações, Sobre | parcial: fonte, fundo, HD/cores fortes existem em AppSettings; resto não |

## Fatias
- **S1 Casca nova:** janela 1000×640 com lista à esquerda (Máquinas, Editor, Cores, Simulação, Sobre) e rodapé Cancelar/Salvar; sem mudar os campos. Só aparência.
- **S2 Máquinas = perfis:** novo `MachineProfileSet` no Core (lista de perfis: nome, rápido, troca, rotação, limites, zeros; JSON; "em uso"), Nova/Duplicar/Excluir/Exportar/Importar arquivo. O perfil em uso alimenta os campos de hoje (`AppSettings` migra o atual para "Minha máquina"). Teste de JSON e migração.
- **S3 Editor, Cores, Simulação:** reunir as opções que já existem (fonte, fundo, cores fortes, HD, velocidade da simulação). Nada novo.
- **S4 Sobre:** versão (CasillasVersion), licenças de terceiros (já existe), pasta de registros.
- **Fora (decisão do Igor):** Avanço máximo, Tipo/Controle no perfil, Pastas e cópias, Atualizações (precisam de ficha própria; Atualizações é distribuição).

## Como trabalhar
Compilar o projeto mexido e rodar só os testes da área; Core completo uma vez no fim (S2 mexe no Core); foto só F1 1280×720; um commit por fatia; Volta em `DESK-CONFIG-01-volta.md`; PR rascunho para o dev.
