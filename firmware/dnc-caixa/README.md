# Firmware do aparelho DNC (DNC-CAIXA-01)
Placa: Waveshare ESP32-P4-WIFI6-Touch-LCD-4.3 (chip revisão 3). ESP-IDF 5.5. Fora da .sln e do CI.

- `core/`: regras do DNC em C++ puro (perfil, preparo do texto, ritmo do envio, recepção), iguais às de `src/CncStudio.Core/Dnc/`, em fluxo.
- `test/`: testes do `core/` no PC: `cmake -S firmware/dnc-caixa/test -B /tmp/dnc-test -G Ninja && cmake --build /tmp/dnc-test && /tmp/dnc-test/dnc_tests`.
- `main/`: placa (pendrive na USB OTG, RS-232 em GPIO21/22, telas LVGL, memória do perfil).

Compilar (com o ESP-IDF 5.5 instalado e `export.sh` carregado):
```
cd firmware/dnc-caixa
idf.py set-target esp32p4
idf.py build
idf.py merge-bin -o casillas-dnc-p4.bin   # arquivo único, gravar em 0x0
```
As dependências (BSP da placa, LVGL, usb_host_msc) vêm do gerenciador de componentes da Espressif; as versões ficam em `dependencies.lock`.
Fontes `main/font_pt_*.c`: DejaVu Sans (licença livre), geradas com `lv_font_conv` (ASCII + Latin-1).
Montagem e gravação: `docs/hardware/dnc-caixa/montagem.md`.
