// Telas do aparelho (LVGL, tela de 4,3" em pé, 480 x 800, toque).
// Básico da fatia A2: pastas do pendrive, enviar, receber na pasta escolhida, criar pasta, testar cabo, escolher perfil.
// O acabamento das telas é a fatia A3.
#include "ui.h"

#include <cstdio>
#include <string>
#include <vector>

#include "disk.h"
#include "jobs.h"
#include "lvgl.h"

LV_FONT_DECLARE(font_pt_22);
LV_FONT_DECLARE(font_pt_32);

namespace ui {

enum class Screen { Home, Browse, Confirm, Sending, Receiving, Test, Profile, NewFolder, Actions, Rename, ConfirmDelete };
enum class BrowseMode { Send, ReceiveFolder, Manage, MoveTarget };

static Screen s_screen = Screen::Home;
static BrowseMode s_mode = BrowseMode::Send;
static std::string s_dir = disk::kRoot;  // pasta aberta
static std::string s_file;               // programa escolhido
static std::string s_note;               // aviso curto na lista (pasta criada, erro)
static std::string s_profiles_json;      // texto do casillas-dnc.json lido
static dnc::ParseResult s_profiles;
static std::vector<disk::Entry> s_entries;
static disk::Entry s_item;          // item escolhido em Organizar
static std::string s_item_dir;      // pasta onde ele está
static lv_obj_t* s_root = nullptr;
static lv_obj_t* s_dynamic = nullptr;  // rótulo que o relógio atualiza
static lv_obj_t* s_bar = nullptr;
static lv_obj_t* s_textarea = nullptr;
static lv_obj_t* s_action_row = nullptr;
static bool s_shown_finish = false;
static bool s_last_mounted = false;

static const lv_color_t kBlue = lv_color_hex(0x1F5FA8);
static const lv_color_t kGreen = lv_color_hex(0x2E7D32);
static const lv_color_t kRed = lv_color_hex(0xB3261E);
static const lv_color_t kGray = lv_color_hex(0x5F6368);

static void show(Screen s);

static std::string relative(const std::string& dir) {
    std::string r = dir.substr(std::string(disk::kRoot).size());
    return r.empty() ? "/ (raiz do pendrive)" : r;
}

static lv_obj_t* label(lv_obj_t* parent, const std::string& text, const lv_font_t* font = &font_pt_22, lv_color_t color = lv_color_black()) {
    lv_obj_t* l = lv_label_create(parent);
    lv_label_set_text(l, text.c_str());
    lv_obj_set_width(l, lv_pct(100));
    lv_label_set_long_mode(l, LV_LABEL_LONG_MODE_WRAP);
    lv_obj_set_style_text_font(l, font, 0);
    lv_obj_set_style_text_color(l, color, 0);
    return l;
}

static lv_obj_t* button(lv_obj_t* parent, const std::string& text, lv_event_cb_t cb, void* data = nullptr, lv_color_t color = kBlue, int width_pct = 100) {
    lv_obj_t* b = lv_button_create(parent);
    lv_obj_set_width(b, lv_pct(width_pct));
    lv_obj_set_height(b, 76);
    lv_obj_set_style_bg_color(b, color, 0);
    lv_obj_t* l = lv_label_create(b);
    lv_label_set_text(l, text.c_str());
    lv_obj_set_style_text_font(l, &font_pt_22, 0);
    lv_obj_center(l);
    lv_obj_add_event_cb(b, cb, LV_EVENT_CLICKED, data);
    return b;
}

static lv_obj_t* row(lv_obj_t* parent) {
    lv_obj_t* r = lv_obj_create(parent);
    lv_obj_remove_style_all(r);
    lv_obj_set_size(r, lv_pct(100), LV_SIZE_CONTENT);
    lv_obj_set_flex_flow(r, LV_FLEX_FLOW_ROW);
    lv_obj_set_style_pad_column(r, 10, 0);
    return r;
}

static void title(const std::string& text) { label(s_root, text, &font_pt_32, kBlue); }

// ---------- eventos ----------
static void go_home(lv_event_t*) { jobs::clear(); show(Screen::Home); }
static void go_send(lv_event_t*) { s_mode = BrowseMode::Send; s_note.clear(); show(Screen::Browse); }
static void go_receive(lv_event_t*) { s_mode = BrowseMode::ReceiveFolder; s_note.clear(); show(Screen::Browse); }
static void go_manage(lv_event_t*) { s_mode = BrowseMode::Manage; s_note.clear(); show(Screen::Browse); }
static void go_test(lv_event_t*) { jobs::clear(); show(Screen::Test); }
static void go_profile(lv_event_t*) {
    s_profiles = jobs::read_profiles_from_disk();
    s_profiles_json.clear();
    if (s_profiles.warning.empty()) {
        FILE* f = std::fopen((std::string(disk::kRoot) + "/casillas-dnc.json").c_str(), "rb");
        if (f) {
            char buf[512];
            size_t n;
            while ((n = std::fread(buf, 1, sizeof buf, f)) > 0) s_profiles_json.append(buf, n);
            std::fclose(f);
        }
    }
    show(Screen::Profile);
}

static void entry_clicked(lv_event_t* e) {
    size_t i = size_t(reinterpret_cast<uintptr_t>(lv_event_get_user_data(e)));
    if (i >= s_entries.size()) return;
    s_note.clear();
    if (s_mode == BrowseMode::Manage) {
        s_item = s_entries[i];
        s_item_dir = s_dir;
        show(Screen::Actions);
    } else if (s_entries[i].folder) {
        s_dir += "/" + s_entries[i].name;
        show(Screen::Browse);
    } else if (s_mode == BrowseMode::Send) {
        s_file = s_dir + "/" + s_entries[i].name;
        jobs::analyze(s_file);
        s_shown_finish = false;
        show(Screen::Confirm);
    }
}

static void folder_up(lv_event_t*) {
    s_note.clear();
    if (s_dir == disk::kRoot) {
        if (s_mode == BrowseMode::MoveTarget) { s_mode = BrowseMode::Manage; s_dir = s_item_dir; show(Screen::Browse); return; }
        show(Screen::Home);
        return;
    }
    s_dir = s_dir.substr(0, s_dir.find_last_of('/'));
    show(Screen::Browse);
}

static void new_folder(lv_event_t*) { show(Screen::NewFolder); }

static void receive_here(lv_event_t*) {
    jobs::receive(s_dir);
    s_shown_finish = false;
    show(Screen::Receiving);
}

static void confirm_send(lv_event_t*) {
    jobs::send(s_file);
    s_shown_finish = false;
    show(Screen::Sending);
}

static void stop_job(lv_event_t*) { jobs::stop(); }

static void run_test(lv_event_t*) {
    jobs::test_cable();
    s_shown_finish = false;
    show(Screen::Test);
}

static void profile_clicked(lv_event_t* e) {
    size_t i = size_t(reinterpret_cast<uintptr_t>(lv_event_get_user_data(e)));
    if (i >= s_profiles.list.profiles.size()) return;
    jobs::choose_profile(s_profiles.list.profiles[i], s_profiles_json);
    show(Screen::Home);
}

static void keyboard_event(lv_event_t* e) {
    lv_event_code_t code = lv_event_get_code(e);
    if (code == LV_EVENT_CANCEL) { show(Screen::Browse); return; }
    if (code != LV_EVENT_READY) return;
    std::string name = lv_textarea_get_text(s_textarea);
    if (s_screen == Screen::Rename) {
        std::string err = disk::rename_entry(s_item_dir, s_item.name, name);
        s_note = err.empty() ? "\"" + s_item.name + "\" agora é \"" + name + "\"." : err;
    } else {
        std::string err = disk::make_folder(s_dir, name);
        s_note = err.empty() ? "Pasta \"" + name + "\" criada." : err;
    }
    show(Screen::Browse);
}

static void open_item(lv_event_t*) { s_dir = s_item_dir + "/" + s_item.name; s_note.clear(); show(Screen::Browse); }
static void rename_item(lv_event_t*) { show(Screen::Rename); }
static void move_item(lv_event_t*) { s_mode = BrowseMode::MoveTarget; s_dir = disk::kRoot; s_note.clear(); show(Screen::Browse); }
static void ask_delete(lv_event_t*) { show(Screen::ConfirmDelete); }
static void back_to_manage(lv_event_t*) { s_mode = BrowseMode::Manage; s_dir = s_item_dir; show(Screen::Browse); }
static void move_here(lv_event_t*) {
    std::string err = disk::move_entry(s_item_dir, s_item.name, s_dir);
    s_note = err.empty() ? "\"" + s_item.name + "\" foi para esta pasta." : err;
    if (!err.empty()) s_dir = s_item_dir;
    s_mode = BrowseMode::Manage;
    show(Screen::Browse);
}
static void delete_item(lv_event_t*) {
    std::string err = disk::remove_entry(s_item_dir, s_item.name, s_item.folder);
    s_note = err.empty() ? "\"" + s_item.name + "\" apagado." : err;
    s_mode = BrowseMode::Manage;
    s_dir = s_item_dir;
    show(Screen::Browse);
}

// ---------- telas ----------
static void build_home() {
    title("Casillas DNC");
    if (jobs::has_profile()) {
        dnc::Profile p = jobs::profile();
        label(s_root, "Máquina: " + p.name);
    } else {
        label(s_root, "Sem perfil de máquina. Toque em Perfil da máquina.", &font_pt_22, kRed);
    }
    s_dynamic = label(s_root, disk::mounted() ? "Pendrive pronto." : "Espete o pendrive.", &font_pt_22, disk::mounted() ? kGreen : kRed);
    bool ready = disk::mounted() && jobs::has_profile();
    lv_obj_t* b = button(s_root, "Enviar programa", go_send);
    if (!ready) lv_obj_add_state(b, LV_STATE_DISABLED);
    b = button(s_root, "Receber da máquina", go_receive);
    if (!ready) lv_obj_add_state(b, LV_STATE_DISABLED);
    b = button(s_root, "Organizar pendrive", go_manage, nullptr, kGray);
    if (!disk::mounted()) lv_obj_add_state(b, LV_STATE_DISABLED);
    button(s_root, "Testar cabo", go_test, nullptr, kGray);
    b = button(s_root, "Perfil da máquina", go_profile, nullptr, kGray);
    if (!disk::mounted()) lv_obj_add_state(b, LV_STATE_DISABLED);
}

static void build_browse() {
    const char* titles[] = {"Escolha o programa", "Onde gravar o que chegar", "Organizar pendrive", "Mover para onde?"};
    title(titles[int(s_mode)]);
    if (s_mode == BrowseMode::MoveTarget) label(s_root, "Movendo: " + s_item.name);
    if (s_mode == BrowseMode::Manage) label(s_root, "Toque no arquivo ou na pasta para renomear, mover ou apagar.", &font_pt_22, kGray);
    label(s_root, "Pasta: " + relative(s_dir), &font_pt_22, kGray);
    if (!s_note.empty()) label(s_root, s_note, &font_pt_22, kGreen);
    s_entries = disk::list(s_dir);
    lv_obj_t* list = lv_list_create(s_root);
    lv_obj_set_width(list, lv_pct(100));
    lv_obj_set_flex_grow(list, 1);
    int shown = 0;
    for (size_t i = 0; i < s_entries.size(); i++) {
        const auto& en = s_entries[i];
        bool folders_only = s_mode == BrowseMode::ReceiveFolder || s_mode == BrowseMode::MoveTarget;
        if (folders_only && !en.folder) continue;
        std::string text = en.folder ? "[pasta]  " + en.name : en.name;
        lv_obj_t* b = lv_list_add_button(list, nullptr, text.c_str());
        lv_obj_set_style_text_font(b, &font_pt_22, 0);
        lv_obj_set_height(b, 64);
        if (en.folder) lv_obj_set_style_text_color(b, kBlue, 0);
        lv_obj_add_event_cb(b, entry_clicked, LV_EVENT_CLICKED, reinterpret_cast<void*>(uintptr_t(i)));
        shown++;
    }
    if (shown == 0) lv_list_add_text(list, s_mode == BrowseMode::Send ? "Nenhum programa nesta pasta." : s_mode == BrowseMode::Manage ? "Pasta vazia." : "Nenhuma pasta aqui.");
    lv_obj_t* r = row(s_root);
    button(r, s_dir == disk::kRoot && s_mode != BrowseMode::MoveTarget ? "Início" : "Voltar", folder_up, nullptr, kGray, 48);
    button(r, "Nova pasta", new_folder, nullptr, kGray, 48);
    if (s_mode == BrowseMode::ReceiveFolder) button(s_root, "Receber nesta pasta", receive_here, nullptr, kGreen);
    if (s_mode == BrowseMode::MoveTarget) {
        lv_obj_t* r2 = row(s_root);
        button(r2, "Cancelar", back_to_manage, nullptr, kGray, 48);
        button(r2, "Mover para cá", move_here, nullptr, kGreen, 48);
    }
}

static void build_confirm() {
    title("Enviar?");
    label(s_root, relative(s_file));
    s_dynamic = label(s_root, "Conferindo o programa…", &font_pt_22, kGray);
    s_action_row = row(s_root);
    button(s_action_row, "Voltar", go_send, nullptr, kGray, 48);
}

static void build_sending() {
    title("Enviando");
    label(s_root, relative(s_file));
    s_bar = lv_bar_create(s_root);
    lv_obj_set_size(s_bar, lv_pct(100), 28);
    s_dynamic = label(s_root, "");
    label(s_root, "Não tire o pendrive nem desligue o aparelho enquanto a máquina usina.", &font_pt_22, kRed);
    s_action_row = row(s_root);
    button(s_action_row, "Parar", stop_job, nullptr, kRed, 100);
}

static void build_receiving() {
    title("Recebendo");
    label(s_root, "Pasta: " + relative(s_dir), &font_pt_22, kGray);
    label(s_root, "Mande o programa pelo comando da máquina.");
    s_dynamic = label(s_root, "Aguardando…");
    s_action_row = row(s_root);
    button(s_action_row, "Parar", stop_job, nullptr, kRed, 100);
}

static void build_test() {
    title("Testar cabo");
    label(s_root, "Ponha um jumper (fio ou clipe) entre os pinos 2 e 3 do DB9 do módulo e toque em Testar.");
    s_dynamic = label(s_root, "", &font_pt_22, kGray);
    s_action_row = row(s_root);
    button(s_action_row, "Início", go_home, nullptr, kGray, 48);
    button(s_action_row, "Testar", run_test, nullptr, kBlue, 48);
}

static void build_profile() {
    title("Perfil da máquina");
    if (!s_profiles.warning.empty()) label(s_root, s_profiles.warning, &font_pt_22, kRed);
    else label(s_root, "Perfis do arquivo casillas-dnc.json. Toque no da máquina onde o aparelho fica.", &font_pt_22, kGray);
    for (size_t i = 0; i < s_profiles.list.profiles.size(); i++) {
        const auto& p = s_profiles.list.profiles[i];
        auto missing = p.missing_for_send();
        std::string text = p.name.empty() ? "(sem nome)" : p.name;
        if (!missing.empty()) text += "  (falta: " + missing[0] + ")";
        lv_obj_t* b = button(s_root, text, profile_clicked, reinterpret_cast<void*>(uintptr_t(i)), missing.empty() ? kBlue : kGray);
        if (!missing.empty()) lv_obj_add_state(b, LV_STATE_DISABLED);
    }
    button(s_root, "Início", go_home, nullptr, kGray);
}

static void build_actions() {
    title(s_item.folder ? "Pasta" : "Arquivo");
    label(s_root, s_item.name, &font_pt_32);
    label(s_root, "Em: " + relative(s_item_dir), &font_pt_22, kGray);
    if (s_item.folder) button(s_root, "Abrir pasta", open_item, nullptr, kBlue);
    button(s_root, "Renomear", rename_item, nullptr, kBlue);
    button(s_root, "Mover", move_item, nullptr, kBlue);
    button(s_root, "Apagar", ask_delete, nullptr, kRed);
    button(s_root, "Voltar", back_to_manage, nullptr, kGray);
}

static void build_confirm_delete() {
    title("Apagar?");
    label(s_root, s_item.name, &font_pt_32);
    label(s_root, s_item.folder ? "A pasta precisa estar vazia. Não tem como desfazer." : "O arquivo sai do pendrive. Não tem como desfazer.", &font_pt_22, kRed);
    lv_obj_t* r = row(s_root);
    button(r, "Cancelar", back_to_manage, nullptr, kGray, 48);
    button(r, "Apagar", delete_item, nullptr, kRed, 48);
}

static void build_new_folder() {
    bool rename = s_screen == Screen::Rename;
    title(rename ? "Renomear" : "Nova pasta");
    label(s_root, rename ? "Nome atual: " + s_item.name : "Em: " + relative(s_dir), &font_pt_22, kGray);
    s_textarea = lv_textarea_create(s_root);
    lv_textarea_set_one_line(s_textarea, true);
    lv_textarea_set_max_length(s_textarea, 60);
    lv_textarea_set_placeholder_text(s_textarea, rename ? "Nome novo" : "Nome da pasta");
    if (rename) lv_textarea_set_text(s_textarea, s_item.name.c_str());
    lv_obj_set_width(s_textarea, lv_pct(100));
    lv_obj_set_style_text_font(s_textarea, &font_pt_22, 0);
    lv_obj_t* kb = lv_keyboard_create(lv_screen_active());
    lv_keyboard_set_textarea(kb, s_textarea);
    lv_obj_add_event_cb(kb, keyboard_event, LV_EVENT_ALL, nullptr);
}

static void show(Screen s) {
    s_screen = s;
    lv_obj_t* scr = lv_screen_active();
    lv_obj_clean(scr);
    s_dynamic = s_bar = s_textarea = s_action_row = nullptr;
    s_root = lv_obj_create(scr);
    lv_obj_set_size(s_root, lv_pct(100), s == Screen::NewFolder || s == Screen::Rename ? lv_pct(50) : lv_pct(100));
    lv_obj_set_flex_flow(s_root, LV_FLEX_FLOW_COLUMN);
    lv_obj_set_style_pad_all(s_root, 16, 0);
    lv_obj_set_style_pad_row(s_root, 14, 0);
    lv_obj_set_style_border_width(s_root, 0, 0);
    switch (s) {
        case Screen::Home: build_home(); break;
        case Screen::Browse: build_browse(); break;
        case Screen::Confirm: build_confirm(); break;
        case Screen::Sending: build_sending(); break;
        case Screen::Receiving: build_receiving(); break;
        case Screen::Test: build_test(); break;
        case Screen::Profile: build_profile(); break;
        case Screen::NewFolder: case Screen::Rename: build_new_folder(); break;
        case Screen::Actions: build_actions(); break;
        case Screen::ConfirmDelete: build_confirm_delete(); break;
    }
}

// ---------- relógio da tela: mostra o andamento ----------
static void finished_buttons(bool back_to_list) {
    if (!s_action_row) return;
    lv_obj_clean(s_action_row);
    if (back_to_list) button(s_action_row, "Voltar à lista", go_send, nullptr, kGray, 100);
    else button(s_action_row, "Início", go_home, nullptr, kGray, 100);
}

static void tick(lv_timer_t*) {
    bool m = disk::mounted();
    if (m != s_last_mounted) {
        s_last_mounted = m;
        if (s_screen == Screen::Home) { show(Screen::Home); return; }
        if (!m && s_screen != Screen::Home && s_screen != Screen::Sending && s_screen != Screen::Receiving && s_screen != Screen::Test) {
            s_dir = disk::kRoot;
            show(Screen::Home);
            return;
        }
    }
    if (!s_dynamic) return;
    jobs::Status st = jobs::status();
    char buf[160];
    switch (s_screen) {
        case Screen::Confirm:
            if (st.kind != jobs::Kind::Analyze || st.phase != jobs::Phase::Finished || s_shown_finish) break;
            s_shown_finish = true;
            if (st.ok) {
                std::snprintf(buf, sizeof buf, "%d linhas. Confira na máquina se ela está pronta para receber.", st.line_count);
                lv_label_set_text(s_dynamic, buf);
                lv_obj_set_style_text_color(s_dynamic, lv_color_black(), 0);
                button(s_action_row, "Enviar", confirm_send, nullptr, kGreen, 48);
            } else {
                std::string text = st.message;
                int shown = 0;
                for (auto& p : st.problems) {
                    if (shown++ == 6) { text += "\n…"; break; }
                    text += "\n" + (p.line > 0 ? "Linha " + std::to_string(p.line) + ": " : std::string()) + p.message;
                }
                lv_label_set_text(s_dynamic, text.c_str());
                lv_obj_set_style_text_color(s_dynamic, kRed, 0);
            }
            break;
        case Screen::Sending:
            if (st.kind != jobs::Kind::Send) break;
            if (st.line_count > 0) lv_bar_set_value(s_bar, int(100LL * st.lines_sent / st.line_count), LV_ANIM_OFF);
            if (st.phase == jobs::Phase::Finished) {
                if (s_shown_finish) break;
                s_shown_finish = true;
                std::snprintf(buf, sizeof buf, "%s\nLinha %d de %d.", st.message.c_str(), st.lines_sent, st.line_count);
                lv_label_set_text(s_dynamic, buf);
                lv_obj_set_style_text_color(s_dynamic, st.ok ? kGreen : kRed, 0);
                finished_buttons(true);
            } else if (st.paused) {
                std::snprintf(buf, sizeof buf, "Linha %d de %d\nA máquina pausou há %d min %02d s%s", st.lines_sent, st.line_count,
                              st.paused_seconds / 60, st.paused_seconds % 60, st.long_pause ? "\n(normal no gotejamento durante o corte)" : "");
                lv_label_set_text(s_dynamic, buf);
            } else {
                std::snprintf(buf, sizeof buf, "Linha %d de %d", st.lines_sent, st.line_count);
                lv_label_set_text(s_dynamic, buf);
            }
            break;
        case Screen::Receiving:
            if (st.kind != jobs::Kind::Receive) break;
            if (st.phase == jobs::Phase::Finished) {
                if (s_shown_finish) break;
                s_shown_finish = true;
                std::string text = st.message;
                if (st.ok) text += "\nGravado em " + relative(st.file);
                lv_label_set_text(s_dynamic, text.c_str());
                lv_obj_set_style_text_color(s_dynamic, st.ok ? kGreen : kRed, 0);
                finished_buttons(false);
            } else if (st.bytes > 0) {
                std::snprintf(buf, sizeof buf, "Chegando: %ld bytes", st.bytes);
                lv_label_set_text(s_dynamic, buf);
            }
            break;
        case Screen::Test:
            if (st.kind != jobs::Kind::Test) break;
            if (st.phase == jobs::Phase::Running) lv_label_set_text(s_dynamic, "Testando…");
            else if (st.phase == jobs::Phase::Finished && !s_shown_finish) {
                s_shown_finish = true;
                lv_label_set_text(s_dynamic, st.message.c_str());
                lv_obj_set_style_text_color(s_dynamic, st.ok ? kGreen : kRed, 0);
            }
            break;
        default: break;
    }
}

void start() {
    s_last_mounted = disk::mounted();
    show(Screen::Home);
    lv_timer_create(tick, 250, nullptr);
}

}  // namespace ui

#ifdef DNC_PREVIEW
namespace ui {
void preview(int screen, int mode) {
    s_mode = BrowseMode(mode);
    if (Screen(screen) == Screen::Profile) s_profiles = jobs::read_profiles_from_disk();
    if (Screen(screen) == Screen::Browse && (mode == 0 || mode == 2)) s_dir = std::string(disk::kRoot) + "/TORNO MCS";
    if (Screen(screen) == Screen::Browse && mode == 3) s_dir = disk::kRoot;
    s_item = {"EIXO-12.NC", false};
    s_item_dir = std::string(disk::kRoot) + "/TORNO MCS";
    s_file = std::string(disk::kRoot) + "/TORNO MCS/EIXO-12.NC";
    s_shown_finish = false;
    show(Screen(screen));
    tick(nullptr);
}
}  // namespace ui
#endif
