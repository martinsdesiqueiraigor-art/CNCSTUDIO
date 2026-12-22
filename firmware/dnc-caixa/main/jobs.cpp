#include "jobs.h"

#include <cstdio>
#include <cstring>
#include <memory>
#include <mutex>

#include "disk.h"
#include "dnc_sender.h"
#include "driver/uart.h"
#include "esp_log.h"
#include "esp_timer.h"
#include "freertos/FreeRTOS.h"
#include "freertos/queue.h"
#include "freertos/task.h"
#include "nvs.h"

namespace jobs {

static constexpr uart_port_t kUart = UART_NUM_1;

struct Request {
    Kind kind;
    char arg[256];
};

static QueueHandle_t s_requests;
static std::mutex s_mutex;
static Status s_status;
static volatile bool s_stop = false;
static dnc::Profile s_profile;
static bool s_has_profile = false;
static int s_counter = 0;  // número da transmissão no registro (a placa não tem relógio)

static double now() { return esp_timer_get_time() / 1e6; }

template <typename F>
static void update(F f) {
    std::lock_guard<std::mutex> lock(s_mutex);
    f(s_status);
}

Status status() {
    std::lock_guard<std::mutex> lock(s_mutex);
    return s_status;
}

void clear() {
    update([](Status& s) { s = Status{}; });
}

// ---- perfil guardado na memória da placa ----
static void load_saved_profile() {
    nvs_handle_t h;
    if (nvs_open("dnc", NVS_READONLY, &h) != ESP_OK) return;
    size_t size = 0;
    if (nvs_get_str(h, "json", nullptr, &size) == ESP_OK && size > 0) {
        std::string json(size, '\0');
        nvs_get_str(h, "json", json.data(), &size);
        json.resize(size ? size - 1 : 0);
        char name[128] = {};
        size_t name_size = sizeof name;
        if (nvs_get_str(h, "nome", name, &name_size) == ESP_OK) {
            auto r = dnc::parse_profiles(json);
            for (auto& p : r.list.profiles)
                if (p.name == name) { s_profile = p; s_has_profile = true; }
        }
    }
    int32_t counter = 0;
    if (nvs_get_i32(h, "contador", &counter) == ESP_OK) s_counter = counter;
    nvs_close(h);
}

static void save_counter() {
    nvs_handle_t h;
    if (nvs_open("dnc", NVS_READWRITE, &h) != ESP_OK) return;
    nvs_set_i32(h, "contador", s_counter);
    nvs_commit(h);
    nvs_close(h);
}

bool has_profile() {
    std::lock_guard<std::mutex> lock(s_mutex);
    return s_has_profile;
}

dnc::Profile profile() {
    std::lock_guard<std::mutex> lock(s_mutex);
    return s_profile;
}

static std::string profiles_path() { return std::string(disk::kRoot) + "/casillas-dnc.json"; }

dnc::ParseResult read_profiles_from_disk() {
    dnc::ParseResult r;
    FILE* f = std::fopen(profiles_path().c_str(), "rb");
    if (!f) return r;
    std::string text;
    char buf[512];
    size_t n;
    while ((n = std::fread(buf, 1, sizeof buf, f)) > 0 && text.size() <= 64 * 1024) text.append(buf, n);
    std::fclose(f);
    if (text.size() > 64 * 1024) {
        r.warning = "O arquivo casillas-dnc.json é grande demais para o aparelho.";
        return r;
    }
    return dnc::parse_profiles(text);
}

std::string save_profiles_to_disk(const dnc::ProfileList& list) {
    if (!disk::mounted()) return "Espete o pendrive.";
    std::string json = dnc::write_profiles(list);
    std::string tmp = std::string(disk::kRoot) + "/.casillas-dnc.tmp";
    FILE* f = std::fopen(tmp.c_str(), "wb");
    if (!f) return "Não consegui gravar no pendrive.";
    bool ok = std::fwrite(json.data(), 1, json.size(), f) == json.size();
    ok = std::fclose(f) == 0 && ok;
    if (!ok) { std::remove(tmp.c_str()); return "Não consegui gravar no pendrive (cheio?)."; }
    // No FAT o rename não troca arquivo que já existe: tira o antigo só depois do novo estar inteiro.
    std::remove(profiles_path().c_str());
    if (std::rename(tmp.c_str(), profiles_path().c_str()) != 0) return "Gravei .casillas-dnc.tmp mas não consegui trocar o casillas-dnc.json.";
    return "";
}

void choose_profile(const dnc::Profile& p) {
    dnc::ProfileList one;
    one.profiles.push_back(p);
    std::string json = dnc::write_profiles(one);
    nvs_handle_t h;
    if (nvs_open("dnc", NVS_READWRITE, &h) == ESP_OK) {
        nvs_set_str(h, "json", json.c_str());
        nvs_set_str(h, "nome", p.name.c_str());
        nvs_commit(h);
        nvs_close(h);
    }
    std::lock_guard<std::mutex> lock(s_mutex);
    s_profile = p;
    s_has_profile = true;
}

// ---- porta ----
static std::string open_port(const dnc::Profile& p) {
    uart_config_t cfg = {};
    cfg.baud_rate = *p.baud_rate;
    cfg.data_bits = *p.data_bits == 7 ? UART_DATA_7_BITS : UART_DATA_8_BITS;
    cfg.parity = *p.parity == dnc::Parity::Even ? UART_PARITY_EVEN : *p.parity == dnc::Parity::Odd ? UART_PARITY_ODD : UART_PARITY_DISABLE;
    cfg.stop_bits = *p.stop_bits == 2 ? UART_STOP_BITS_2 : UART_STOP_BITS_1;
    cfg.flow_ctrl = UART_HW_FLOWCTRL_DISABLE;  // XON/XOFF é feito pelo ritmo (dnc_sender)
    cfg.source_clk = UART_SCLK_DEFAULT;
    if (uart_is_driver_installed(kUart)) uart_driver_delete(kUart);
    if (uart_driver_install(kUart, 8192, 8192, 0, nullptr, 0) != ESP_OK) return "Não consegui ligar a porta serial.";
    if (uart_param_config(kUart, &cfg) != ESP_OK) return "Ajuste de porta não aceito pela placa.";
    if (uart_set_pin(kUart, kTxGpio, kRxGpio, UART_PIN_NO_CHANGE, UART_PIN_NO_CHANGE) != ESP_OK) return "Pinos da porta não aceitos.";
    uart_flush_input(kUart);
    return "";
}

static std::string base_name(const std::string& path) {
    size_t slash = path.find_last_of('/');
    return slash == std::string::npos ? path : path.substr(slash + 1);
}

static void finish(bool ok, const std::string& message) {
    update([&](Status& s) {
        s.phase = Phase::Finished;
        s.ok = ok;
        s.message = message;
        s.paused = false;
    });
}

static void log_result(const char* what, const std::string& file, const std::string& result) {
    s_counter++;
    save_counter();
    char head[48];
    std::snprintf(head, sizeof head, "#%d %s ", s_counter, what);
    disk::log_line(head + file + " | " + result + " | perfil " + s_profile.name);
}

// ---- analisar (primeira passada) ----
static void do_analyze(const std::string& path) {
    dnc::Profile p = profile();
    update([&](Status& s) { s = Status{}; s.kind = Kind::Analyze; s.phase = Phase::Running; s.file = path; });
    FILE* f = std::fopen(path.c_str(), "rb");
    if (!f) return finish(false, "Não consegui abrir o programa no pendrive.");
    dnc::LineSplitter split;
    dnc::Scanner scan;
    auto on = [&](std::string_view l) { scan.line(l); };
    char buf[1024];
    size_t n;
    while ((n = std::fread(buf, 1, sizeof buf, f)) > 0) split.feed(buf, n, on);
    bool error = std::ferror(f);
    std::fclose(f);
    if (error) return finish(false, "Erro ao ler o pendrive.");
    split.finish(on);
    std::vector<dnc::Problem> problems = dnc::Emitter::check(p, base_name(path), scan, nullptr);
    if (p.flow == dnc::Flow::RtsCts)
        problems.insert(problems.begin(), {0, "Este aparelho não tem os fios RTS/CTS: no perfil, use XON/XOFF ou nenhum."});
    update([&](Status& s) {
        s.line_count = scan.line_count();
        s.problems = problems;
    });
    finish(problems.empty(), problems.empty() ? "Pronto para enviar." : "O programa não pode ser enviado.");
}

// ---- enviar (em fluxo: serve para gotejamento) ----
static void do_send(const std::string& path) {
    dnc::Profile p = profile();
    update([&](Status& s) { s = Status{}; s.kind = Kind::Send; s.phase = Phase::Running; s.file = path; });
    // Primeira passada de novo: o arquivo pode ter mudado desde a análise.
    FILE* f = std::fopen(path.c_str(), "rb");
    if (!f) return finish(false, "Não consegui abrir o programa no pendrive.");
    dnc::LineSplitter split;
    dnc::Scanner scan;
    auto on = [&](std::string_view l) { scan.line(l); };
    char buf[1024];
    size_t n;
    while ((n = std::fread(buf, 1, sizeof buf, f)) > 0) split.feed(buf, n, on);
    split.finish(on);
    dnc::Emitter emitter;
    auto problems = dnc::Emitter::check(p, base_name(path), scan, &emitter);
    if (!problems.empty() || p.flow == dnc::Flow::RtsCts) {
        std::fclose(f);
        return finish(false, "O programa ou o perfil tem problema. Analise de novo.");
    }
    std::rewind(f);
    std::string err = open_port(p);
    if (!err.empty()) { std::fclose(f); return finish(false, err); }

    update([&](Status& s) { s.line_count = scan.line_count(); });
    dnc::Sender sender(p, emitter, scan.line_count(), [f](char* b, size_t size) -> long {
        size_t got = std::fread(b, 1, size, f);
        if (got == 0 && std::ferror(f)) return -1;
        return long(got);
    });
    s_stop = false;
    uint8_t rx[64];
    std::string result;
    bool ok = false;
    for (;;) {
        if (s_stop) sender.stop();
        int got = uart_read_bytes(kUart, rx, sizeof rx, 0);
        if (got > 0) sender.received(rx, size_t(got));
        dnc::Step step = sender.next(now());
        switch (step.action) {
            case dnc::Action::Write:
                uart_write_bytes(kUart, step.data.data(), step.data.size());
                break;
            case dnc::Action::Wait:
                vTaskDelay(std::max<TickType_t>(1, pdMS_TO_TICKS(int(step.wait_seconds * 1000))));
                break;
            case dnc::Action::Paused:
                vTaskDelay(pdMS_TO_TICKS(50));
                break;
            case dnc::Action::Done:
                uart_wait_tx_done(kUart, pdMS_TO_TICKS(int(step.wait_seconds * 1000) + 2000));
                ok = true;
                result = "Enviado inteiro.";
                break;
            case dnc::Action::Stopped:
                uart_flush(kUart);
                result = "Parado no meio.";
                break;
            case dnc::Action::Failed:
                result = "Erro ao ler o pendrive no meio do envio. Ele foi retirado?";
                break;
        }
        update([&](Status& s) {
            s.lines_sent = sender.lines_sent();
            s.paused = step.action == dnc::Action::Paused;
            s.long_pause = step.long_pause;
            s.paused_seconds = int(step.paused_seconds);
        });
        if (!result.empty()) break;
    }
    std::fclose(f);
    char lines[48];
    std::snprintf(lines, sizeof lines, " (%d de %d linhas)", sender.lines_sent(), sender.line_count());
    log_result("envio", base_name(path), result + lines);
    finish(ok, result);
}

// ---- receber ----
static void do_receive(const std::string& folder) {
    dnc::Profile p = profile();
    update([&](Status& s) { s = Status{}; s.kind = Kind::Receive; s.phase = Phase::Running; });
    std::string tmp_path = folder + "/.recebendo.tmp";
    FILE* tmp = std::fopen(tmp_path.c_str(), "wb");
    if (!tmp) return finish(false, "Não consegui gravar no pendrive.");
    std::string err = open_port(p);
    if (!err.empty()) { std::fclose(tmp); return finish(false, err); }
    dnc::ReceiveWatcher watcher(p);
    s_stop = false;
    long total = 0;
    double last = 0;
    uint8_t buf[256];
    std::string why;
    while (why.empty()) {
        int got = uart_read_bytes(kUart, buf, sizeof buf, pdMS_TO_TICKS(100));
        if (got > 0) {
            std::fwrite(buf, 1, size_t(got), tmp);
            total += got;
            last = now();
            update([&](Status& s) { s.bytes = total; });
            if (watcher.feed(buf, size_t(got))) why = "fim";
        } else if (total > 0 && p.receive_end == dnc::ReceiveEnd::Silence && now() - last >= *p.silence_seconds) {
            why = "fim";
        }
        if (s_stop) why = "parado";
    }
    std::fclose(tmp);
    if (total == 0) {
        std::remove(tmp_path.c_str());
        return finish(false, "Nada chegou da máquina.");
    }
    // Limpa (tira nulos e controles, guarda do % ao %) e grava com nome novo.
    std::string out_path = disk::next_received_path(folder);
    if (out_path.empty()) return finish(false, "A pasta já tem 999 recebidos.");
    FILE* in = std::fopen(tmp_path.c_str(), "rb");
    dnc::StartFinder finder(p);
    size_t n;
    while (in && (n = std::fread(buf, 1, sizeof buf, in)) > 0) finder.feed(buf, n);
    finder.finish();
    FILE* out = std::fopen(out_path.c_str(), "wb");
    if (!in || !out) {
        if (in) std::fclose(in);
        if (out) std::fclose(out);
        return finish(false, "Não consegui gravar no pendrive (o bruto ficou em .recebendo.tmp).");
    }
    std::rewind(in);
    long written = 0;
    dnc::Cleaner cleaner(p, finder.found(), [&](std::string_view s) {
        // No pendrive o fim de linha é CR LF, para abrir bem no Bloco de Notas.
        for (char c : s) {
            if (c == '\n') { std::fputc('\r', out); written++; }
            std::fputc(c, out);
            written++;
        }
    });
    while ((n = std::fread(buf, 1, sizeof buf, in)) > 0) cleaner.feed(buf, n);
    cleaner.finish();
    std::fclose(in);
    std::fclose(out);
    std::remove(tmp_path.c_str());
    if (written == 0) {
        std::remove(out_path.c_str());
        return finish(false, "Chegaram bytes, mas nenhuma linha de programa.");
    }
    update([&](Status& s) { s.file = out_path; });
    std::string result = why == "parado" ? "Parado; o que chegou foi gravado." : "Recebido.";
    log_result("recepção", out_path.substr(std::strlen(disk::kRoot)), result);
    finish(true, result);
}

// ---- testar cabo (jumper 2–3 no DB9) ----
static void do_test() {
    update([&](Status& s) { s = Status{}; s.kind = Kind::Test; s.phase = Phase::Running; });
    dnc::Profile p = profile();
    if (!s_has_profile || !p.missing_for_receive().empty()) {
        // Sem perfil completo, testa em 9600 8N1 (o teste não depende da máquina).
        p.baud_rate = 9600; p.data_bits = 8; p.parity = dnc::Parity::None; p.stop_bits = 1;
    }
    std::string err = open_port(p);
    if (!err.empty()) return finish(false, err);
    const char* text = "CASILLAS TESTE 0123456789 G01 X-12.5 Z3.\r\n";
    size_t len = std::strlen(text);
    uart_write_bytes(kUart, text, len);
    std::string back;
    double deadline = now() + 1.5 + len * dnc::byte_seconds(p);
    uint8_t buf[64];
    while (back.size() < len && now() < deadline) {
        int got = uart_read_bytes(kUart, buf, sizeof buf, pdMS_TO_TICKS(50));
        if (got > 0) back.append(reinterpret_cast<char*>(buf), size_t(got));
    }
    if (back.empty()) return finish(false, "Nada voltou. Confira o jumper 2-3 e os fios TX/RX (troque os dois e teste de novo).");
    if (back != text) return finish(false, "Voltou diferente: confira a velocidade e a ligação.");
    finish(true, "Cabo OK: o que saiu voltou igual.");
}

static void worker(void*) {
    Request r;
    for (;;) {
        if (xQueueReceive(s_requests, &r, portMAX_DELAY) != pdTRUE) continue;
        switch (r.kind) {
            case Kind::Analyze: do_analyze(r.arg); break;
            case Kind::Send: do_send(r.arg); break;
            case Kind::Receive: do_receive(r.arg); break;
            case Kind::Test: do_test(); break;
            default: break;
        }
    }
}

static void request(Kind kind, const std::string& arg) {
    Request r{kind, {}};
    std::strncpy(r.arg, arg.c_str(), sizeof r.arg - 1);
    update([&](Status& s) { s = Status{}; s.kind = kind; s.phase = Phase::Running; });
    xQueueSend(s_requests, &r, portMAX_DELAY);
}

void start() {
    load_saved_profile();
    s_requests = xQueueCreate(2, sizeof(Request));
    xTaskCreate(worker, "dnc_jobs", 8192, nullptr, 6, nullptr);
}

void analyze(const std::string& path) { request(Kind::Analyze, path); }
void send(const std::string& path) { request(Kind::Send, path); }
void receive(const std::string& folder) { request(Kind::Receive, folder); }
void test_cable() { request(Kind::Test, ""); }
void stop() { s_stop = true; }

}  // namespace jobs
