#include "disk.h"

#include <dirent.h>
#include <sys/stat.h>

#include <algorithm>
#include <atomic>
#include <cerrno>
#include <cstdio>
#include <cstring>

#include "bsp/esp-bsp.h"
#include "esp_log.h"
#include "esp_vfs_fat.h"
#include "usb/msc_host.h"
#include "usb/msc_host_vfs.h"

namespace disk {

static const char* TAG = "disk";
static std::atomic<bool> s_mounted{false};
static msc_host_device_handle_t s_device = nullptr;
static msc_host_vfs_handle_t s_vfs = nullptr;
static QueueHandle_t s_events = nullptr;

static void msc_event(const msc_host_event_t* event, void*) {
    // Só repassa: montar e desmontar acontece na tarefa do disco.
    xQueueSend(s_events, event, 0);
}

static void disk_task(void*) {
    msc_host_event_t ev;
    for (;;) {
        if (xQueueReceive(s_events, &ev, portMAX_DELAY) != pdTRUE) continue;
        if (ev.event == msc_host_event_t::MSC_DEVICE_CONNECTED) {
            if (s_device) continue;
            if (msc_host_install_device(ev.device.address, &s_device) != ESP_OK) {
                ESP_LOGE(TAG, "pendrive não reconhecido");
                s_device = nullptr;
                continue;
            }
            const esp_vfs_fat_mount_config_t cfg = {
                .format_if_mount_failed = false,  // nunca formatar o pendrive do usuário
                .max_files = 4,
                .allocation_unit_size = 0,
                .disk_status_check_enable = false,
                .use_one_fat = false,
            };
            if (msc_host_vfs_register(s_device, kRoot, &cfg, &s_vfs) != ESP_OK) {
                ESP_LOGE(TAG, "pendrive sem FAT32 (ou com defeito)");
                msc_host_uninstall_device(s_device);
                s_device = nullptr;
                continue;
            }
            s_mounted = true;
            ESP_LOGI(TAG, "pendrive montado em %s", kRoot);
        } else if (ev.event == msc_host_event_t::MSC_DEVICE_DISCONNECTED) {
            s_mounted = false;
            if (s_vfs) msc_host_vfs_unregister(s_vfs);
            if (s_device) msc_host_uninstall_device(s_device);
            s_vfs = nullptr;
            s_device = nullptr;
            ESP_LOGI(TAG, "pendrive retirado");
        }
    }
}

void start() {
    s_events = xQueueCreate(4, sizeof(msc_host_event_t));
    ESP_ERROR_CHECK(bsp_usb_host_start(BSP_USB_HOST_POWER_MODE_USB_DEV, true));
    const msc_host_driver_config_t cfg = {
        .create_backround_task = true,
        .task_priority = 5,
        .stack_size = 4096,
        .core_id = tskNO_AFFINITY,
        .callback = msc_event,
        .callback_arg = nullptr,
    };
    ESP_ERROR_CHECK(msc_host_install(&cfg));
    xTaskCreate(disk_task, "disk", 4096, nullptr, 5, nullptr);
}

bool mounted() { return s_mounted; }

static std::string lower(std::string s) {
    for (auto& c : s) c = (c >= 'A' && c <= 'Z') ? char(c + 32) : c;
    return s;
}

static bool is_program(const std::string& name) {
    if (name.empty() || name[0] == '.') return false;
    std::string n = lower(name);
    if (n == "casillas-dnc.json" || n == "casillas-dnc-registro.txt") return false;
    size_t dot = n.find_last_of('.');
    if (dot == std::string::npos) return true;
    std::string ext = n.substr(dot);
    return ext == ".nc" || ext == ".txt" || ext == ".mpf" || ext == ".spf";
}

std::vector<Entry> list(const std::string& dir) {
    std::vector<Entry> out;
    if (!s_mounted) return out;
    DIR* d = opendir(dir.c_str());
    if (!d) return out;
    while (dirent* e = readdir(d)) {
        std::string name = e->d_name;
        if (name == "." || name == ".." || name.empty() || name[0] == '.') continue;
        if (lower(name) == "system volume information") continue;
        bool folder = e->d_type == DT_DIR;
        if (!folder && !is_program(name)) continue;
        Entry en;
        en.name = name;
        en.folder = folder;
        struct stat st;
        if (stat((dir + "/" + name).c_str(), &st) == 0) {
            if (!folder) en.size = uint64_t(st.st_size);
            en.mtime = st.st_mtime;
        }
        out.push_back(std::move(en));
    }
    closedir(d);
    std::sort(out.begin(), out.end(), [](const Entry& a, const Entry& b) {
        if (a.folder != b.folder) return a.folder;
        return lower(a.name) < lower(b.name);
    });
    return out;
}

static void search_in(const std::string& dir, const std::string& text, size_t limit, std::vector<Entry>& out, int depth) {
    if (depth > 16 || out.size() >= limit) return;
    for (Entry& e : list(dir)) {
        if (out.size() >= limit) return;
        if (lower(e.name).find(text) != std::string::npos) {
            Entry hit = e;
            hit.dir = dir;
            out.push_back(hit);
        }
        if (e.folder) search_in(dir + "/" + e.name, text, limit, out, depth + 1);
    }
}

std::vector<Entry> search(const std::string& dir, const std::string& text, size_t limit) {
    std::vector<Entry> out;
    std::string t = lower(text);
    if (!s_mounted || t.empty()) return out;
    search_in(dir, t, limit, out, 0);
    return out;
}

std::string folder_name_problem(const std::string& name) {
    if (name.empty()) return "Digite o nome da pasta.";
    if (name.size() > 60) return "Nome muito comprido (até 60 letras).";
    if (name.front() == ' ' || name.back() == ' ' || name.back() == '.') return "O nome não pode começar ou terminar com espaço nem terminar com ponto.";
    for (char c : name)
        if (std::strchr("\\/:*?\"<>|", c) || (unsigned char)c < 0x20) return "O nome não pode ter \\ / : * ? \" < > |";
    return "";
}

std::string make_folder(const std::string& dir, const std::string& name) {
    if (!s_mounted) return "Sem pendrive.";
    std::string problem = folder_name_problem(name);
    if (!problem.empty()) return problem;
    std::string path = dir + "/" + name;
    struct stat st;
    if (stat(path.c_str(), &st) == 0) return "Já existe uma pasta ou arquivo com esse nome.";
    if (mkdir(path.c_str(), 0777) != 0) return std::string("O pendrive não deixou criar a pasta (") + std::strerror(errno) + ").";
    return "";
}

static bool exists(const std::string& path) {
    struct stat st;
    return stat(path.c_str(), &st) == 0;
}

std::string rename_entry(const std::string& dir, const std::string& old_name, const std::string& new_name) {
    if (!s_mounted) return "Sem pendrive.";
    std::string problem = folder_name_problem(new_name);
    if (!problem.empty()) return problem == "Digite o nome da pasta." ? "Digite o nome novo." : problem;
    if (new_name == old_name) return "";
    std::string to = dir + "/" + new_name;
    // Só muda maiúscula/minúscula: o FAT acha o mesmo arquivo, então não conta como "já existe".
    if (exists(to) && lower(new_name) != lower(old_name)) return "Já existe um arquivo ou pasta com esse nome.";
    if (std::rename((dir + "/" + old_name).c_str(), to.c_str()) != 0) return std::string("O pendrive não deixou renomear (") + std::strerror(errno) + ").";
    return "";
}

std::string move_entry(const std::string& from_dir, const std::string& name, const std::string& to_dir) {
    if (!s_mounted) return "Sem pendrive.";
    std::string from = from_dir + "/" + name;
    if (to_dir == from_dir) return "Já está nesta pasta.";
    // Pasta não pode ir para dentro dela mesma.
    if (to_dir == from || to_dir.rfind(from + "/", 0) == 0) return "Uma pasta não pode ir para dentro dela mesma.";
    std::string to = to_dir + "/" + name;
    if (exists(to)) return "A pasta de destino já tem um arquivo ou pasta com esse nome.";
    if (std::rename(from.c_str(), to.c_str()) != 0) return std::string("O pendrive não deixou mover (") + std::strerror(errno) + ").";
    return "";
}

std::string remove_entry(const std::string& dir, const std::string& name, bool folder) {
    if (!s_mounted) return "Sem pendrive.";
    std::string path = dir + "/" + name;
    if (folder) {
        DIR* d = opendir(path.c_str());
        if (!d) return "Não consegui abrir a pasta.";
        bool empty = true;
        while (dirent* e = readdir(d)) {
            std::string n = e->d_name;
            if (n != "." && n != "..") { empty = false; break; }
        }
        closedir(d);
        if (!empty) return "A pasta não está vazia. Apague ou mova o que tem dentro primeiro.";
        if (rmdir(path.c_str()) != 0) return std::string("O pendrive não deixou apagar (") + std::strerror(errno) + ").";
        return "";
    }
    if (std::remove(path.c_str()) != 0) return std::string("O pendrive não deixou apagar (") + std::strerror(errno) + ").";
    return "";
}

std::string next_received_path(const std::string& dir) {
    char name[32];
    for (int n = 1; n < 1000; n++) {
        std::snprintf(name, sizeof name, "RECEBIDO_%03d.NC", n);
        std::string path = dir + "/" + name;
        struct stat st;
        if (stat(path.c_str(), &st) != 0) return path;
    }
    return "";
}

void log_line(const std::string& line) {
    if (!s_mounted) return;
    FILE* f = std::fopen((std::string(kRoot) + "/casillas-dnc-registro.txt").c_str(), "a");
    if (!f) return;
    std::fprintf(f, "%s\r\n", line.c_str());
    std::fclose(f);
}

}  // namespace disk
