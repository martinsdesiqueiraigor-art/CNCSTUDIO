// Telas do aparelho (LVGL, tela de 4,3" em pé, 480 x 800, toque).
// Básico da fatia A2: pastas do pendrive, enviar, receber na pasta escolhida, criar pasta, testar cabo, escolher perfil.
// O acabamento das telas é a fatia A3.
#include "ui.h"

#include <cstdio>
#include <cstdlib>
#include <optional>
#include <ctime>
#include <string>
#include <vector>

#include "disk.h"
#include "jobs.h"
#include "lvgl.h"

LV_FONT_DECLARE(font_pt_22);
LV_FONT_DECLARE(font_pt_32);
LV_FONT_DECLARE(font_pt_18);

namespace ui {

enum class Screen { Home, Browse, Confirm, Sending, Receiving, Test, Profile, NewFolder, Actions, Rename, ConfirmDelete, Search,
                    ProfileMenu, ProfileEdit, ProfileChoice, ProfileText, ProfileDelete };
enum class BrowseMode { Send, ReceiveFolder, Manage, MoveTarget };

static Screen s_screen = Screen::Home;
static BrowseMode s_mode = BrowseMode::Send;
static std::string s_dir = disk::kRoot;  // pasta aberta
static std::string s_file;               // programa escolhido
static std::string s_note;               // aviso curto na lista (pasta criada, erro)
static dnc::ParseResult s_profiles;
static std::vector<disk::Entry> s_entries;
static std::string s_search;        // texto pesquisado (vazio = lista da pasta)
static std::vector<std::string> s_crumbs;  // caminho do topo
static lv_obj_t* s_list = nullptr;
static dnc::Profile s_edit;         // perfil no formulário
static int s_edit_index = -1;       // posição dele na lista (-1 = novo)
static int s_pick = -1;             // perfil tocado na lista
static int s_tab = 0;               // aba do formulário: 0 Porta, 1 Texto, 2 Receber
static int s_field = -1;            // campo aberto (-1 = nome)
static std::string s_edit_note;     // aviso no formulário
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
    s_note.clear();
    show(Screen::Profile);
}

static void entry_clicked(lv_event_t* e) {
    size_t i = size_t(reinterpret_cast<uintptr_t>(lv_event_get_user_data(e)));
    if (i >= s_entries.size()) return;
    s_note.clear();
    const disk::Entry en = s_entries[i];
    const std::string where = en.dir.empty() ? s_dir : en.dir;
    if (s_mode == BrowseMode::Manage) {
        s_item = en;
        s_item_dir = where;
        show(Screen::Actions);
    } else if (en.folder) {
        s_dir = where + "/" + en.name;
        s_search.clear();
        show(Screen::Browse);
    } else if (s_mode == BrowseMode::Send) {
        s_file = where + "/" + en.name;
        jobs::analyze(s_file);
        s_shown_finish = false;
        show(Screen::Confirm);
    }
}

static void crumb_clicked(lv_event_t* e) {
    size_t k = size_t(reinterpret_cast<uintptr_t>(lv_event_get_user_data(e)));
    std::string d = disk::kRoot;
    for (size_t j = 0; j < k && j < s_crumbs.size(); j++) d += "/" + s_crumbs[j];
    s_dir = d;
    s_search.clear();
    s_note.clear();
    show(Screen::Browse);
}

static void page_up(lv_event_t*) { if (s_list) lv_obj_scroll_by_bounded(s_list, 0, lv_obj_get_height(s_list) - 70, LV_ANIM_ON); }
static void page_down(lv_event_t*) { if (s_list) lv_obj_scroll_by_bounded(s_list, 0, -(lv_obj_get_height(s_list) - 70), LV_ANIM_ON); }
static void open_search(lv_event_t*) { show(Screen::Search); }
static void clear_search(lv_event_t*) { s_search.clear(); show(Screen::Browse); }

static void folder_up(lv_event_t*) {
    s_note.clear();
    if (!s_search.empty()) { s_search.clear(); show(Screen::Browse); return; }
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

// ---------- perfis ----------
// Campos do formulário, na ordem das abas. Nada vem preenchido: vazio aparece como "a definir".
enum Field { FBaud, FData, FParity, FStop, FFlow, FLineEnd, FLeader, FTrailer, FMarker, FSiemens, FBlock, FPause,
             FRecvEnd, FSilence, FDrip, FCount };

struct FieldInfo {
    const char* label;
    int tab;
    bool number;
    int min, max;
    const char* unit;
    const char* hint;
};

static const FieldInfo kFields[FCount] = {
    {"Velocidade", 0, false, 0, 0, " baud", "A mesma do parâmetro da máquina."},
    {"Bits de dados", 0, false, 0, 0, "", "Conferir no parâmetro da máquina."},
    {"Paridade", 0, false, 0, 0, "", "Conferir no parâmetro da máquina."},
    {"Stop bits", 0, false, 0, 0, "", "Conferir no parâmetro da máquina."},
    {"Controle de fluxo", 0, false, 0, 0, "", "XON/XOFF: a máquina pede para parar e continuar pelo próprio fio de dados."},
    {"Fim de linha", 1, false, 0, 0, "", "O que vai no fim de cada linha enviada."},
    {"Nulos antes", 1, true, 0, 1000, "", "Caracteres nulos antes do programa (de 0 a 1000)."},
    {"Nulos depois", 1, true, 0, 1000, "", "Caracteres nulos depois do programa (de 0 a 1000)."},
    {"Início e fim", 1, false, 0, 0, "", "Se o programa vai entre dois %."},
    {"Cabeçalho Siemens", 1, false, 0, 0, "", "Só Siemens: primeira linha %_N_NOME_MPF."},
    {"Tamanho do bloco", 1, true, 1, 4096, " bytes", "Bytes por vez na porta (de 1 a 4096). Bloco pequeno para logo no XOFF."},
    {"Aviso de pausa", 1, true, 1, 86400, " s", "Segundos com a máquina parada até a caixa avisar."},
    {"Fim da recepção", 2, false, 0, 0, "", "Como a caixa sabe que o programa da máquina acabou."},
    {"Segundos de silêncio", 2, true, 1, 3600, " s", "Sem nada chegar por esse tempo, a recepção termina."},
    {"Gotejamento", 2, false, 0, 0, "", "Sim: a máquina executa enquanto recebe. Não: grava na memória."},
};

template <typename E>
static std::optional<int> as_int(const std::optional<E>& v) { return v ? std::optional<int>(int(*v)) : std::nullopt; }
template <typename E>
static void from_int(std::optional<E>& out, std::optional<int> v) { if (v) out = E(*v); else out.reset(); }

static std::optional<int> field_get(const dnc::Profile& p, int f) {
    switch (f) {
        case FBaud: return p.baud_rate;
        case FData: return p.data_bits;
        case FParity: return as_int(p.parity);
        case FStop: return p.stop_bits;
        case FFlow: return as_int(p.flow);
        case FLineEnd: return as_int(p.line_end);
        case FLeader: return p.leader_nulls;
        case FTrailer: return p.trailer_nulls;
        case FMarker: return as_int(p.marker);
        case FSiemens: return p.siemens_header ? std::optional<int>(*p.siemens_header ? 1 : 0) : std::nullopt;
        case FBlock: return p.block_size;
        case FPause: return p.pause_warning_seconds;
        case FRecvEnd: return as_int(p.receive_end);
        case FSilence: return p.silence_seconds;
        case FDrip: return p.drip_feed ? std::optional<int>(*p.drip_feed ? 1 : 0) : std::nullopt;
    }
    return std::nullopt;
}

static void field_set(dnc::Profile& p, int f, std::optional<int> v) {
    auto boolean = [&](std::optional<bool>& out) { if (v) out = *v != 0; else out.reset(); };
    switch (f) {
        case FBaud: p.baud_rate = v; break;
        case FData: p.data_bits = v; break;
        case FParity: from_int(p.parity, v); break;
        case FStop: p.stop_bits = v; break;
        case FFlow: from_int(p.flow, v); break;
        case FLineEnd: from_int(p.line_end, v); break;
        case FLeader: p.leader_nulls = v; break;
        case FTrailer: p.trailer_nulls = v; break;
        case FMarker: from_int(p.marker, v); break;
        case FSiemens: boolean(p.siemens_header); break;
        case FBlock: p.block_size = v; break;
        case FPause: p.pause_warning_seconds = v; break;
        case FRecvEnd: from_int(p.receive_end, v); break;
        case FSilence: p.silence_seconds = v; break;
        case FDrip: boolean(p.drip_feed); break;
    }
}

static std::vector<std::pair<int, std::string>> field_choices(int f) {
    switch (f) {
        case FBaud: {
            std::vector<std::pair<int, std::string>> r;
            for (int b : dnc::kBaudRates) r.push_back({b, std::to_string(b)});
            return r;
        }
        case FData: return {{7, "7"}, {8, "8"}};
        case FParity: return {{0, "Nenhuma"}, {1, "Par (even)"}, {2, "Ímpar (odd)"}};
        case FStop: return {{1, "1"}, {2, "2"}};
        case FFlow: return {{0, "Nenhum"}, {1, "XON/XOFF"}, {2, "RTS/CTS (só no Code; a caixa não usa)"}};
        case FLineEnd: return {{0, "LF"}, {1, "CR LF"}, {2, "CR"}};
        case FMarker: return {{0, "Sem %"}, {1, "% no início e no fim"}};
        case FSiemens: return {{0, "Não"}, {1, "Sim"}};
        case FRecvEnd: return {{0, "Pelo % do fim"}, {1, "Por silêncio"}};
        case FDrip: return {{0, "Não (grava na memória)"}, {1, "Sim (executa enquanto recebe)"}};
    }
    return {};
}

static std::string field_text(const dnc::Profile& p, int f) {
    std::optional<int> v = field_get(p, f);
    if (!v) return "a definir";
    if (kFields[f].number) return std::to_string(*v) + kFields[f].unit;
    for (auto& [k, text] : field_choices(f))
        if (k == *v) return text + (f == FBaud ? kFields[f].unit : "");
    return std::to_string(*v);
}

static bool in_use(const dnc::Profile& p) { return jobs::has_profile() && jobs::profile().name == p.name; }

static void open_editor(const dnc::Profile& p, int index) {
    s_edit = p;
    s_edit_index = index;
    s_tab = 0;
    s_edit_note.clear();
    show(Screen::ProfileEdit);
}

static void new_profile(lv_event_t*) { open_editor(dnc::Profile{}, -1); }

static void profile_clicked(lv_event_t* e) {
    size_t i = size_t(reinterpret_cast<uintptr_t>(lv_event_get_user_data(e)));
    if (i >= s_profiles.list.profiles.size()) return;
    s_pick = int(i);
    s_note.clear();
    show(Screen::ProfileMenu);
}

static void use_profile(lv_event_t*) {
    jobs::choose_profile(s_profiles.list.profiles[s_pick]);
    show(Screen::Home);
}

static void edit_profile(lv_event_t*) { open_editor(s_profiles.list.profiles[s_pick], s_pick); }

static void copy_profile(lv_event_t*) {
    dnc::Profile p = s_profiles.list.profiles[s_pick];
    std::string base = p.name + " (cópia)";
    p.name = base;
    for (int n = 2; !dnc::profile_name_problem(s_profiles.list, p.name, -1).empty() && n < 100; n++)
        p.name = base + " " + std::to_string(n);
    open_editor(p, -1);
}

static void ask_delete_profile(lv_event_t*) { show(Screen::ProfileDelete); }
static void back_to_profiles(lv_event_t*) { show(Screen::Profile); }
static void back_to_editor(lv_event_t*) { show(Screen::ProfileEdit); }

static void delete_profile(lv_event_t*) {
    dnc::ProfileList list = s_profiles.list;
    std::string name = list.profiles[s_pick].name;
    list.profiles.erase(list.profiles.begin() + s_pick);
    std::string err = jobs::save_profiles_to_disk(list);
    s_profiles = jobs::read_profiles_from_disk();
    s_note = err.empty() ? "Perfil \"" + name + "\" apagado do pendrive." : err;
    show(Screen::Profile);
}

static void save_profile(lv_event_t*) {
    std::string problem = dnc::profile_name_problem(s_profiles.list, s_edit.name, s_edit_index);
    if (!problem.empty()) { s_edit_note = problem; show(Screen::ProfileEdit); return; }
    dnc::ProfileList list = s_profiles.list;
    bool was_in_use = false;
    if (s_edit_index >= 0) {
        was_in_use = in_use(list.profiles[s_edit_index]);
        list.profiles[s_edit_index] = s_edit;
    } else {
        list.profiles.push_back(s_edit);
    }
    std::string err = jobs::save_profiles_to_disk(list);
    if (!err.empty()) { s_edit_note = err; show(Screen::ProfileEdit); return; }
    if (was_in_use) jobs::choose_profile(s_edit);  // a máquina passa a usar o perfil já corrigido
    s_profiles = jobs::read_profiles_from_disk();
    s_note = "Perfil \"" + s_edit.name + "\" salvo no pendrive.";
    show(Screen::Profile);
}

static void tab_clicked(lv_event_t* e) {
    s_tab = int(reinterpret_cast<uintptr_t>(lv_event_get_user_data(e)));
    show(Screen::ProfileEdit);
}

static void field_clicked(lv_event_t* e) {
    s_field = int(reinterpret_cast<intptr_t>(lv_event_get_user_data(e)));
    s_edit_note.clear();
    show(s_field < 0 || kFields[s_field].number ? Screen::ProfileText : Screen::ProfileChoice);
}

static void choice_clicked(lv_event_t* e) {
    intptr_t v = reinterpret_cast<intptr_t>(lv_event_get_user_data(e));
    field_set(s_edit, s_field, v < 0 ? std::nullopt : std::optional<int>(int(v)));
    show(Screen::ProfileEdit);
}

static void keyboard_event(lv_event_t* e) {
    lv_event_code_t code = lv_event_get_code(e);
    if (code == LV_EVENT_CANCEL) { show(s_screen == Screen::ProfileText ? Screen::ProfileEdit : Screen::Browse); return; }
    if (code != LV_EVENT_READY) return;
    std::string name = lv_textarea_get_text(s_textarea);
    if (s_screen == Screen::ProfileText) {
        if (s_field < 0) {
            s_edit.name = name;
        } else if (name.empty()) {
            field_set(s_edit, s_field, std::nullopt);
        } else {
            long v = std::strtol(name.c_str(), nullptr, 10);
            const FieldInfo& fi = kFields[s_field];
            if (name.size() > 6 || v < fi.min || v > fi.max)
                s_edit_note = std::string(fi.label) + ": de " + std::to_string(fi.min) + " a " + std::to_string(fi.max) + ".";
            else
                field_set(s_edit, s_field, int(v));
        }
        show(Screen::ProfileEdit);
        return;
    }
    if (s_screen == Screen::Search) {
        s_search = name;
        s_note.clear();
    } else if (s_screen == Screen::Rename) {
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

static std::string size_text(uint64_t bytes) {
    char buf[32];
    if (bytes < 1024) std::snprintf(buf, sizeof buf, "%u bytes", unsigned(bytes));
    else if (bytes < 1024 * 1024) std::snprintf(buf, sizeof buf, "%.1f KB", bytes / 1024.0);
    else std::snprintf(buf, sizeof buf, "%.1f MB", bytes / (1024.0 * 1024.0));
    std::string s = buf;
    for (auto& c : s) if (c == '.') c = ',';
    return s;
}

// Data do pendrive. Antes de 2001 é a data falsa de quem não tem relógio (como o próprio aparelho): fica sem data.
static std::string date_text(time_t t) {
    struct tm tm;
    if (t <= 0 || !localtime_r(&t, &tm) || tm.tm_year + 1900 < 2001) return "";
    char buf[32];
    std::strftime(buf, sizeof buf, "%d/%m/%Y %H:%M", &tm);
    return buf;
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
    // Caminho no topo, como no Windows: cada parte leva àquela pasta.
    s_crumbs.clear();
    for (size_t p = std::string(disk::kRoot).size() + 1; p <= s_dir.size();) {
        size_t q = s_dir.find('/', p);
        if (q == std::string::npos) q = s_dir.size();
        s_crumbs.push_back(s_dir.substr(p, q - p));
        p = q + 1;
    }
    lv_obj_t* path = lv_obj_create(s_root);
    lv_obj_remove_style_all(path);
    lv_obj_set_size(path, lv_pct(100), LV_SIZE_CONTENT);
    lv_obj_set_flex_flow(path, LV_FLEX_FLOW_ROW_WRAP);
    lv_obj_set_style_pad_column(path, 4, 0);
    lv_obj_set_style_pad_row(path, 4, 0);
    for (size_t k = 0; k <= s_crumbs.size(); k++) {
        if (k > 0) label(path, "›", &font_pt_22, kGray), lv_obj_set_width(lv_obj_get_child(path, -1), LV_SIZE_CONTENT);
        lv_obj_t* c = lv_button_create(path);
        lv_obj_set_height(c, 44);
        lv_obj_set_style_bg_color(c, k == s_crumbs.size() ? kBlue : lv_color_hex(0xE8EEF7), 0);
        lv_obj_set_style_shadow_width(c, 0, 0);
        lv_obj_t* l = lv_label_create(c);
        lv_label_set_text(l, k == 0 ? "pendrive" : s_crumbs[k - 1].c_str());
        lv_obj_set_style_text_font(l, &font_pt_22, 0);
        lv_obj_set_style_text_color(l, k == s_crumbs.size() ? lv_color_white() : kBlue, 0);
        lv_obj_center(l);
        lv_obj_add_event_cb(c, crumb_clicked, LV_EVENT_CLICKED, reinterpret_cast<void*>(uintptr_t(k)));
    }
    if (!s_note.empty()) label(s_root, s_note, &font_pt_22, kGreen);
    bool folders_only = s_mode == BrowseMode::ReceiveFolder || s_mode == BrowseMode::MoveTarget;
    if (!s_search.empty()) {
        s_entries = disk::search(s_dir, s_search);
        lv_obj_t* r0 = row(s_root);
        label(r0, "Pesquisa: \"" + s_search + "\"", &font_pt_22, kBlue);
        lv_obj_set_width(lv_obj_get_child(r0, -1), lv_pct(62));
        button(r0, "Limpar", clear_search, nullptr, kGray, 34);
        lv_obj_set_height(lv_obj_get_child(r0, -1), 52);
    } else {
        s_entries = disk::list(s_dir);
    }
    s_list = lv_list_create(s_root);
    lv_obj_t* list = s_list;
    lv_obj_set_width(list, lv_pct(100));
    lv_obj_set_flex_grow(list, 1);
    // Barra de rolar sempre visível e larga (boa para o dedo).
    lv_obj_set_scroll_dir(list, LV_DIR_VER);
    lv_obj_set_scrollbar_mode(list, LV_SCROLLBAR_MODE_ON);
    lv_obj_set_style_width(list, 14, LV_PART_SCROLLBAR);
    lv_obj_set_style_bg_color(list, kBlue, LV_PART_SCROLLBAR);
    lv_obj_set_style_bg_opa(list, LV_OPA_70, LV_PART_SCROLLBAR);
    lv_obj_set_style_pad_right(list, 22, 0);
    int shown = 0;
    for (size_t i = 0; i < s_entries.size(); i++) {
        const auto& en = s_entries[i];
        if (folders_only && !en.folder) continue;
        lv_obj_t* b = lv_list_add_button(list, nullptr, nullptr);
        lv_obj_set_flex_flow(b, LV_FLEX_FLOW_COLUMN);
        lv_obj_set_style_pad_ver(b, 8, 0);
        lv_obj_set_style_pad_row(b, 2, 0);
        lv_obj_t* name = label(b, en.folder ? "[pasta]  " + en.name : en.name, &font_pt_22, en.folder ? kBlue : lv_color_black());
        lv_label_set_long_mode(name, LV_LABEL_LONG_MODE_DOTS);
        std::string details = en.folder ? "" : size_text(en.size);
        std::string date = date_text(en.mtime);
        if (!date.empty()) details += (details.empty() ? "" : "  ·  ") + date;
        if (!en.dir.empty()) details += (details.empty() ? "" : "  ·  ") + std::string("em ") + relative(en.dir);
        if (!details.empty()) label(b, details, &font_pt_18, kGray);
        lv_obj_add_event_cb(b, entry_clicked, LV_EVENT_CLICKED, reinterpret_cast<void*>(uintptr_t(i)));
        shown++;
    }
    if (shown == 0) {
        const char* empty = !s_search.empty() ? "Nada encontrado." : s_mode == BrowseMode::Send ? "Nenhum programa nesta pasta." : s_mode == BrowseMode::Manage ? "Pasta vazia." : "Nenhuma pasta aqui.";
        lv_obj_set_style_text_font(lv_list_add_text(list, empty), &font_pt_22, 0);
    }
    lv_obj_t* pg = row(s_root);
    lv_obj_t* up = button(pg, LV_SYMBOL_UP, page_up, nullptr, lv_color_hex(0xE8EEF7), 48);
    lv_obj_t* dn = button(pg, LV_SYMBOL_DOWN, page_down, nullptr, lv_color_hex(0xE8EEF7), 48);
    for (lv_obj_t* o : {up, dn}) {
        lv_obj_set_height(o, 56);
        lv_obj_t* l = lv_obj_get_child(o, 0);
        lv_obj_set_style_text_font(l, &lv_font_montserrat_28, 0);
        lv_obj_set_style_text_color(l, kBlue, 0);
    }
    lv_obj_t* r = row(s_root);
    button(r, s_dir == disk::kRoot && s_mode != BrowseMode::MoveTarget && s_search.empty() ? "Início" : "Voltar", folder_up, nullptr, kGray, 31);
    button(r, "Pesquisar", open_search, nullptr, kGray, 32);
    button(r, "Nova pasta", new_folder, nullptr, kGray, 31);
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
    dnc::Profile p = jobs::profile();
    label(s_root, "Máquina: " + p.name + "\nGotejamento: " + field_text(p, FDrip), &font_pt_22, kGray);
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
    bool writable = s_profiles.warning.empty();
    if (!writable) label(s_root, s_profiles.warning + " Corrija no Casillas Code ou troque o arquivo.", &font_pt_22, kRed);
    else if (s_profiles.list.profiles.empty()) label(s_root, "Nenhum perfil no pendrive ainda. Toque em Novo perfil (ou use Exportar perfil no Casillas Code).", &font_pt_22, kGray);
    else label(s_root, "Toque no perfil para usar nesta máquina, editar, copiar ou apagar.", &font_pt_22, kGray);
    if (!s_note.empty()) label(s_root, s_note, &font_pt_22, kGreen);
    lv_obj_t* list = lv_list_create(s_root);
    lv_obj_set_width(list, lv_pct(100));
    lv_obj_set_flex_grow(list, 1);
    lv_obj_set_scroll_dir(list, LV_DIR_VER);
    lv_obj_set_scrollbar_mode(list, LV_SCROLLBAR_MODE_ON);
    lv_obj_set_style_width(list, 14, LV_PART_SCROLLBAR);
    lv_obj_set_style_bg_color(list, kBlue, LV_PART_SCROLLBAR);
    lv_obj_set_style_bg_opa(list, LV_OPA_70, LV_PART_SCROLLBAR);
    lv_obj_set_style_pad_right(list, 22, 0);
    for (size_t i = 0; i < s_profiles.list.profiles.size(); i++) {
        const auto& p = s_profiles.list.profiles[i];
        auto missing = p.missing_for_send();
        lv_obj_t* b = lv_list_add_button(list, nullptr, nullptr);
        lv_obj_set_flex_flow(b, LV_FLEX_FLOW_COLUMN);
        lv_obj_set_style_pad_ver(b, 10, 0);
        label(b, p.name.empty() ? "(sem nome)" : p.name, &font_pt_22, lv_color_black());
        std::string detail = in_use(p) ? "em uso nesta máquina" : missing.empty() ? "completo" : "falta: " + missing[0] + (missing.size() > 1 ? " e mais " + std::to_string(missing.size() - 1) : "");
        label(b, detail, &font_pt_18, in_use(p) ? kGreen : missing.empty() ? kGray : kRed);
        if (writable) lv_obj_add_event_cb(b, profile_clicked, LV_EVENT_CLICKED, reinterpret_cast<void*>(uintptr_t(i)));
    }
    lv_obj_t* r = row(s_root);
    button(r, "Início", go_home, nullptr, kGray, 48);
    lv_obj_t* nb = button(r, "Novo perfil", new_profile, nullptr, kBlue, 48);
    if (!writable) lv_obj_add_state(nb, LV_STATE_DISABLED);
}

static std::string missing_text(const dnc::Profile& p) {
    auto send = p.missing_for_send();
    auto recv = p.missing_for_receive();
    if (send.empty() && recv.empty()) return "Completo para enviar e receber.";
    std::string t;
    if (!send.empty()) t += "Para enviar falta: " + send[0] + (send.size() > 1 ? " e mais " + std::to_string(send.size() - 1) : "") + ".";
    if (!recv.empty()) t += std::string(t.empty() ? "" : "\n") + "Para receber falta: " + recv[0] + (recv.size() > 1 ? " e mais " + std::to_string(recv.size() - 1) : "") + ".";
    return t;
}

static void build_profile_menu() {
    const dnc::Profile& p = s_profiles.list.profiles[s_pick];
    title(p.name.empty() ? "(sem nome)" : p.name);
    label(s_root, missing_text(p), &font_pt_22, p.missing_for_send().empty() ? kGreen : kRed);
    std::string summary = "Porta: " + field_text(p, FBaud) + ", " + field_text(p, FData) + " bits, paridade " + field_text(p, FParity) +
                          ", " + field_text(p, FStop) + " stop, fluxo " + field_text(p, FFlow) + "\nGotejamento: " + field_text(p, FDrip);
    label(s_root, summary, &font_pt_18, kGray);
    lv_obj_t* use = button(s_root, in_use(p) ? "Já em uso nesta máquina" : "Usar nesta máquina", use_profile, nullptr, kGreen);
    if (!p.missing_for_send().empty() || in_use(p)) lv_obj_add_state(use, LV_STATE_DISABLED);
    button(s_root, "Editar", edit_profile, nullptr, kBlue);
    button(s_root, "Copiar", copy_profile, nullptr, kBlue);
    button(s_root, "Apagar", ask_delete_profile, nullptr, kRed);
    button(s_root, "Voltar", back_to_profiles, nullptr, kGray);
}

static void build_profile_delete() {
    const dnc::Profile& p = s_profiles.list.profiles[s_pick];
    title("Apagar perfil?");
    label(s_root, p.name, &font_pt_32);
    label(s_root, std::string("Ele sai do arquivo casillas-dnc.json do pendrive. Não tem como desfazer.") +
                      (in_use(p) ? " A caixa continua com a cópia que está em uso." : ""), &font_pt_22, kRed);
    lv_obj_t* r = row(s_root);
    button(r, "Cancelar", back_to_profiles, nullptr, kGray, 48);
    button(r, "Apagar", delete_profile, nullptr, kRed, 48);
}

static lv_obj_t* field_row(lv_obj_t* list, const char* name, const std::string& value, bool empty, intptr_t id) {
    lv_obj_t* b = lv_list_add_button(list, nullptr, nullptr);
    lv_obj_set_flex_flow(b, LV_FLEX_FLOW_COLUMN);
    lv_obj_set_style_pad_ver(b, 8, 0);
    lv_obj_set_style_pad_row(b, 2, 0);
    label(b, name, &font_pt_18, kGray);
    label(b, value, &font_pt_22, empty ? kRed : lv_color_black());
    lv_obj_add_event_cb(b, field_clicked, LV_EVENT_CLICKED, reinterpret_cast<void*>(id));
    return b;
}

static void build_profile_edit() {
    title(s_edit_index < 0 ? "Novo perfil" : "Editar perfil");
    lv_obj_t* tabs = row(s_root);
    const char* names[] = {"Porta", "Texto", "Receber"};
    for (int t = 0; t < 3; t++) {
        lv_obj_t* b = button(tabs, names[t], tab_clicked, reinterpret_cast<void*>(uintptr_t(t)), t == s_tab ? kBlue : lv_color_hex(0xE8EEF7), 31);
        lv_obj_set_height(b, 56);
        if (t != s_tab) lv_obj_set_style_text_color(lv_obj_get_child(b, 0), kBlue, 0);
    }
    lv_obj_t* list = lv_list_create(s_root);
    lv_obj_set_width(list, lv_pct(100));
    lv_obj_set_flex_grow(list, 1);
    lv_obj_set_scroll_dir(list, LV_DIR_VER);
    lv_obj_set_scrollbar_mode(list, LV_SCROLLBAR_MODE_ON);
    lv_obj_set_style_width(list, 14, LV_PART_SCROLLBAR);
    lv_obj_set_style_bg_color(list, kBlue, LV_PART_SCROLLBAR);
    lv_obj_set_style_bg_opa(list, LV_OPA_70, LV_PART_SCROLLBAR);
    lv_obj_set_style_pad_right(list, 22, 0);
    if (s_tab == 0) field_row(list, "Nome", s_edit.name.empty() ? "a definir" : s_edit.name, s_edit.name.empty(), -1);
    for (int f = 0; f < FCount; f++)
        if (kFields[f].tab == s_tab) field_row(list, kFields[f].label, field_text(s_edit, f), !field_get(s_edit, f), f);
    if (!s_edit_note.empty()) label(s_root, s_edit_note, &font_pt_22, kRed);
    else label(s_root, missing_text(s_edit), &font_pt_18, s_edit.missing_for_send().empty() ? kGreen : kGray);
    lv_obj_t* r = row(s_root);
    button(r, "Cancelar", back_to_profiles, nullptr, kGray, 48);
    button(r, "Salvar", save_profile, nullptr, kGreen, 48);
}

static void build_profile_choice() {
    const FieldInfo& fi = kFields[s_field];
    title(fi.label);
    label(s_root, fi.hint, &font_pt_22, kGray);
    std::optional<int> cur = field_get(s_edit, s_field);
    lv_obj_t* list = lv_list_create(s_root);
    lv_obj_set_width(list, lv_pct(100));
    lv_obj_set_flex_grow(list, 1);
    lv_obj_set_scroll_dir(list, LV_DIR_VER);
    lv_obj_set_scrollbar_mode(list, LV_SCROLLBAR_MODE_ON);
    lv_obj_set_style_width(list, 14, LV_PART_SCROLLBAR);
    lv_obj_set_style_bg_color(list, kBlue, LV_PART_SCROLLBAR);
    lv_obj_set_style_pad_right(list, 22, 0);
    auto add = [&](const std::string& text, intptr_t v, bool selected) {
        lv_obj_t* b = lv_list_add_button(list, nullptr, nullptr);
        lv_obj_set_style_pad_ver(b, 16, 0);
        if (selected) lv_obj_set_style_bg_color(b, lv_color_hex(0xDCE8F7), 0), lv_obj_set_style_bg_opa(b, LV_OPA_COVER, 0);
        label(b, (selected ? "● " : "○ ") + text, &font_pt_22, selected ? kBlue : lv_color_black());
        lv_obj_add_event_cb(b, choice_clicked, LV_EVENT_CLICKED, reinterpret_cast<void*>(v));
    };
    for (auto& [k, text] : field_choices(s_field)) add(text + (s_field == FBaud ? " baud" : ""), k, cur && *cur == k);
    add("a definir (deixar vazio)", -1, !cur);
    button(s_root, "Voltar", back_to_editor, nullptr, kGray);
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
    bool search = s_screen == Screen::Search;
    if (s_screen == Screen::ProfileText) {
        bool name = s_field < 0;
        title(name ? "Nome do perfil" : kFields[s_field].label);
        label(s_root, name ? "Ex.: Torno MCS. Aparece na tela da caixa e no Code." : std::string(kFields[s_field].hint) + " Vazio = a definir.", &font_pt_22, kGray);
        s_textarea = lv_textarea_create(s_root);
        lv_textarea_set_one_line(s_textarea, true);
        lv_textarea_set_max_length(s_textarea, name ? 40 : 6);
        if (!name) lv_textarea_set_accepted_chars(s_textarea, "0123456789");
        std::optional<int> v = name ? std::nullopt : field_get(s_edit, s_field);
        lv_textarea_set_text(s_textarea, name ? s_edit.name.c_str() : v ? std::to_string(*v).c_str() : "");
        lv_obj_set_width(s_textarea, lv_pct(100));
        lv_obj_set_style_text_font(s_textarea, &font_pt_22, 0);
        lv_obj_t* kb = lv_keyboard_create(lv_screen_active());
        if (!name) lv_keyboard_set_mode(kb, LV_KEYBOARD_MODE_NUMBER);
        lv_keyboard_set_textarea(kb, s_textarea);
        lv_obj_add_event_cb(kb, keyboard_event, LV_EVENT_ALL, nullptr);
        return;
    }
    title(search ? "Pesquisar" : rename ? "Renomear" : "Nova pasta");
    label(s_root, search ? "Parte do nome. Procura em " + relative(s_dir) + " e nas subpastas." : rename ? "Nome atual: " + s_item.name : "Em: " + relative(s_dir), &font_pt_22, kGray);
    s_textarea = lv_textarea_create(s_root);
    lv_textarea_set_one_line(s_textarea, true);
    lv_textarea_set_max_length(s_textarea, 60);
    lv_textarea_set_placeholder_text(s_textarea, search ? "Ex.: EIXO" : rename ? "Nome novo" : "Nome da pasta");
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
    s_dynamic = s_bar = s_textarea = s_action_row = s_list = nullptr;
    s_root = lv_obj_create(scr);
    lv_obj_set_size(s_root, lv_pct(100), s == Screen::NewFolder || s == Screen::Rename || s == Screen::Search || s == Screen::ProfileText ? lv_pct(50) : lv_pct(100));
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
        case Screen::NewFolder: case Screen::Rename: case Screen::Search: case Screen::ProfileText: build_new_folder(); break;
        case Screen::ProfileMenu: build_profile_menu(); break;
        case Screen::ProfileEdit: build_profile_edit(); break;
        case Screen::ProfileChoice: build_profile_choice(); break;
        case Screen::ProfileDelete: build_profile_delete(); break;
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
    // mode 4 = pasta funda; mode 5 = resultado da pesquisa (só para as fotos)
    const int raw = mode;
    s_search = mode == 5 ? "eixo" : "";
    bool deep = mode == 4;
    if (mode >= 4) mode = 0;
    s_mode = BrowseMode(mode);
    if (screen >= int(Screen::ProfileMenu) || Screen(screen) == Screen::Profile) {
        s_profiles = jobs::read_profiles_from_disk();
        s_pick = 0;
        s_edit = s_profiles.list.profiles[1];
        s_edit_index = 1;
        s_tab = raw < 3 ? raw : 0;
        s_field = raw;
        s_edit_note.clear();
    }
    s_dir = std::string(disk::kRoot) + "/TORNO MCS";
    if (Screen(screen) == Screen::Browse && mode == 3) s_dir = disk::kRoot;
    if (Screen(screen) == Screen::Browse && deep) s_dir += "/ANTIGOS";
    s_item = disk::Entry{};
    s_item.name = "EIXO-12.NC";
    s_item_dir = std::string(disk::kRoot) + "/TORNO MCS";
    s_file = std::string(disk::kRoot) + "/TORNO MCS/EIXO-12.NC";
    s_shown_finish = false;
    show(Screen(screen));
    tick(nullptr);
}
}  // namespace ui
#endif
