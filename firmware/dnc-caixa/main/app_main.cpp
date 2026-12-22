// Aparelho DNC da Casillas: lê programas de um pendrive e envia ao comando pela RS-232; recebe e grava no pendrive.
// Placa: Waveshare ESP32-P4-WIFI6-Touch-LCD-4.3. Ficha: docs/tarefas/DNC-CAIXA-01.md.
#include "bsp/esp-bsp.h"
#include "disk.h"
#include "esp_log.h"
#include "jobs.h"
#include "nvs_flash.h"
#include "ui.h"

extern "C" void app_main(void) {
    esp_err_t err = nvs_flash_init();
    if (err == ESP_ERR_NVS_NO_FREE_PAGES || err == ESP_ERR_NVS_NEW_VERSION_FOUND) {
        ESP_ERROR_CHECK(nvs_flash_erase());
        ESP_ERROR_CHECK(nvs_flash_init());
    }
    jobs::start();
    disk::start();

    bsp_display_start();
    bsp_display_backlight_on();
    bsp_display_lock(0);
    ui::start();
    bsp_display_unlock();
    ESP_LOGI("dnc", "Casillas DNC pronto");
}
