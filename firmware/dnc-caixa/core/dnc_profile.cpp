#include "dnc_profile.h"

#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <map>
#include <memory>

namespace dnc {

const int kBaudRates[11] = {110, 300, 600, 1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200};

static bool is_blank(const std::string& s) {
    for (char c : s)
        if (c != ' ' && c != '\t' && c != '\r' && c != '\n' && c != '\v' && c != '\f') return false;
    return true;
}

void Profile::check_port(std::vector<std::string>& missing) const {
    if (is_blank(name)) missing.push_back("Nome");
    bool baud_ok = false;
    if (baud_rate)
        for (int b : kBaudRates) baud_ok |= b == *baud_rate;
    if (!baud_ok) missing.push_back("Velocidade (baud)");
    if (!data_bits || (*data_bits != 7 && *data_bits != 8)) missing.push_back("Bits de dados (7 ou 8)");
    if (!parity) missing.push_back("Paridade");
    if (!stop_bits || (*stop_bits != 1 && *stop_bits != 2)) missing.push_back("Stop bits (1 ou 2)");
    if (!flow) missing.push_back("Controle de fluxo");
}

std::vector<std::string> Profile::missing_for_send() const {
    std::vector<std::string> missing;
    check_port(missing);
    if (!line_end) missing.push_back("Fim de linha");
    if (!leader_nulls || *leader_nulls < 0 || *leader_nulls > 1000) missing.push_back("Nulos antes (0 a 1000)");
    if (!trailer_nulls || *trailer_nulls < 0 || *trailer_nulls > 1000) missing.push_back("Nulos depois (0 a 1000)");
    if (!marker) missing.push_back("Início e fim (%)");
    if (!siemens_header) missing.push_back("Cabeçalho Siemens");
    if (!block_size || *block_size < 1 || *block_size > 4096) missing.push_back("Tamanho do bloco (1 a 4096 bytes)");
    if (!pause_warning_seconds || *pause_warning_seconds < 1) missing.push_back("Aviso de pausa (segundos)");
    return missing;
}

std::vector<std::string> Profile::missing_for_receive() const {
    std::vector<std::string> missing;
    check_port(missing);
    if (!receive_end)
        missing.push_back("Fim da recepção");
    else if (*receive_end == ReceiveEnd::Marker && marker != Marker::Percent)
        missing.push_back("Fim da recepção pelo % precisa de Início e fim = %");
    if (receive_end == ReceiveEnd::Silence && (!silence_seconds || *silence_seconds < 1))
        missing.push_back("Segundos de silêncio");
    return missing;
}

// ---- JSON mínimo (só o que o arquivo de perfis usa) ----
namespace {

struct Value {
    enum Kind { Null, Bool, Number, String, Array, Object } kind = Null;
    bool b = false;
    double num = 0;
    bool integer = false;
    std::string str;
    std::vector<Value> items;
    std::vector<std::pair<std::string, Value>> fields;
};

struct Reader {
    const std::string& s;
    size_t i = 0;
    int depth = 0;
    bool ok = true;

    void ws() {
        while (i < s.size() && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
    }
    bool fail() { return ok = false; }

    bool literal(const char* word) {
        size_t n = 0;
        while (word[n]) n++;
        if (s.compare(i, n, word) != 0) return fail();
        i += n;
        return true;
    }

    static void put_utf8(std::string& out, uint32_t cp) {
        if (cp < 0x80) out += char(cp);
        else if (cp < 0x800) { out += char(0xC0 | (cp >> 6)); out += char(0x80 | (cp & 0x3F)); }
        else if (cp < 0x10000) { out += char(0xE0 | (cp >> 12)); out += char(0x80 | ((cp >> 6) & 0x3F)); out += char(0x80 | (cp & 0x3F)); }
        else { out += char(0xF0 | (cp >> 18)); out += char(0x80 | ((cp >> 12) & 0x3F)); out += char(0x80 | ((cp >> 6) & 0x3F)); out += char(0x80 | (cp & 0x3F)); }
    }

    bool hex4(uint32_t& v) {
        if (i + 4 > s.size()) return fail();
        v = 0;
        for (int k = 0; k < 4; k++) {
            char c = s[i++];
            v <<= 4;
            if (c >= '0' && c <= '9') v |= c - '0';
            else if (c >= 'a' && c <= 'f') v |= c - 'a' + 10;
            else if (c >= 'A' && c <= 'F') v |= c - 'A' + 10;
            else return fail();
        }
        return true;
    }

    bool string(std::string& out) {
        if (i >= s.size() || s[i] != '"') return fail();
        i++;
        while (i < s.size()) {
            char c = s[i++];
            if (c == '"') return true;
            if ((unsigned char)c < 0x20) return fail();
            if (c != '\\') { out += c; continue; }
            if (i >= s.size()) return fail();
            char e = s[i++];
            switch (e) {
                case '"': out += '"'; break;
                case '\\': out += '\\'; break;
                case '/': out += '/'; break;
                case 'b': out += '\b'; break;
                case 'f': out += '\f'; break;
                case 'n': out += '\n'; break;
                case 'r': out += '\r'; break;
                case 't': out += '\t'; break;
                case 'u': {
                    uint32_t cp;
                    if (!hex4(cp)) return false;
                    if (cp >= 0xD800 && cp < 0xDC00) {
                        uint32_t lo;
                        if (i + 2 > s.size() || s[i] != '\\' || s[i + 1] != 'u') return fail();
                        i += 2;
                        if (!hex4(lo) || lo < 0xDC00 || lo > 0xDFFF) return fail();
                        cp = 0x10000 + ((cp - 0xD800) << 10) + (lo - 0xDC00);
                    }
                    put_utf8(out, cp);
                    break;
                }
                default: return fail();
            }
        }
        return fail();
    }

    bool number(Value& v) {
        size_t start = i;
        if (i < s.size() && s[i] == '-') i++;
        bool digits = false, frac = false;
        while (i < s.size() && s[i] >= '0' && s[i] <= '9') { i++; digits = true; }
        if (i < s.size() && s[i] == '.') { frac = true; i++; while (i < s.size() && s[i] >= '0' && s[i] <= '9') i++; }
        if (i < s.size() && (s[i] == 'e' || s[i] == 'E')) {
            frac = true; i++;
            if (i < s.size() && (s[i] == '+' || s[i] == '-')) i++;
            while (i < s.size() && s[i] >= '0' && s[i] <= '9') i++;
        }
        if (!digits) return fail();
        v.kind = Value::Number;
        v.num = std::strtod(s.substr(start, i - start).c_str(), nullptr);
        v.integer = !frac;
        return true;
    }

    bool value(Value& v) {
        if (++depth > 32) return fail();
        ws();
        if (i >= s.size()) return fail();
        char c = s[i];
        bool r;
        if (c == '{') {
            v.kind = Value::Object; i++; ws();
            r = true;
            if (i < s.size() && s[i] == '}') { i++; }
            else for (;;) {
                ws();
                std::string key;
                if (!string(key)) { r = false; break; }
                ws();
                if (i >= s.size() || s[i] != ':') { r = fail(); break; }
                i++;
                Value child;
                if (!value(child)) { r = false; break; }
                v.fields.emplace_back(std::move(key), std::move(child));
                ws();
                if (i < s.size() && s[i] == ',') { i++; continue; }
                if (i < s.size() && s[i] == '}') { i++; break; }
                r = fail(); break;
            }
        } else if (c == '[') {
            v.kind = Value::Array; i++; ws();
            r = true;
            if (i < s.size() && s[i] == ']') { i++; }
            else for (;;) {
                Value child;
                if (!value(child)) { r = false; break; }
                v.items.push_back(std::move(child));
                ws();
                if (i < s.size() && s[i] == ',') { i++; continue; }
                if (i < s.size() && s[i] == ']') { i++; break; }
                r = fail(); break;
            }
        } else if (c == '"') { v.kind = Value::String; r = string(v.str); }
        else if (c == 't') { v.kind = Value::Bool; v.b = true; r = literal("true"); }
        else if (c == 'f') { v.kind = Value::Bool; v.b = false; r = literal("false"); }
        else if (c == 'n') { v.kind = Value::Null; r = literal("null"); }
        else r = number(v);
        depth--;
        return r && ok;
    }
};

// Leitura de campo com o tipo certo; tipo errado = arquivo corrompido (como o System.Text.Json).
struct Mapper {
    bool ok = true;

    void integer(const Value& v, std::optional<int>& out) {
        if (v.kind == Value::Null) { out.reset(); return; }
        if (v.kind != Value::Number || !v.integer || v.num < -2147483648.0 || v.num > 2147483647.0) { ok = false; return; }
        out = int(v.num);
    }
    void boolean(const Value& v, std::optional<bool>& out) {
        if (v.kind == Value::Null) { out.reset(); return; }
        if (v.kind != Value::Bool) { ok = false; return; }
        out = v.b;
    }
    template <typename E>
    void enumeration(const Value& v, std::optional<E>& out, std::initializer_list<std::pair<const char*, E>> names) {
        if (v.kind == Value::Null) { out.reset(); return; }
        if (v.kind == Value::String) {
            for (auto& n : names)
                if (v.str == n.first) { out = n.second; return; }
        } else if (v.kind == Value::Number && v.integer) {
            // O System.Text.Json também aceita o número do enum.
            int k = 0;
            for (auto& n : names) {
                if (k++ == int(v.num)) { out = n.second; return; }
            }
        }
        ok = false;
    }
};

bool map_profile(const Value& v, Profile& p) {
    if (v.kind != Value::Object) return false;
    Mapper m;
    for (auto& [key, f] : v.fields) {
        if (key == "Name") {
            if (f.kind == Value::String) p.name = f.str;
            else if (f.kind != Value::Null) return false;
        }
        else if (key == "BaudRate") m.integer(f, p.baud_rate);
        else if (key == "DataBits") m.integer(f, p.data_bits);
        else if (key == "Parity") m.enumeration(f, p.parity, {{"None", Parity::None}, {"Even", Parity::Even}, {"Odd", Parity::Odd}});
        else if (key == "StopBits") m.integer(f, p.stop_bits);
        else if (key == "Flow") m.enumeration(f, p.flow, {{"None", Flow::None}, {"XonXoff", Flow::XonXoff}, {"RtsCts", Flow::RtsCts}});
        else if (key == "LineEnd") m.enumeration(f, p.line_end, {{"Lf", LineEnd::Lf}, {"CrLf", LineEnd::CrLf}, {"Cr", LineEnd::Cr}});
        else if (key == "LeaderNulls") m.integer(f, p.leader_nulls);
        else if (key == "TrailerNulls") m.integer(f, p.trailer_nulls);
        else if (key == "Marker") m.enumeration(f, p.marker, {{"None", Marker::None}, {"Percent", Marker::Percent}});
        else if (key == "SiemensHeader") m.boolean(f, p.siemens_header);
        else if (key == "BlockSize") m.integer(f, p.block_size);
        else if (key == "PauseWarningSeconds") m.integer(f, p.pause_warning_seconds);
        else if (key == "ReceiveEnd") m.enumeration(f, p.receive_end, {{"Marker", ReceiveEnd::Marker}, {"Silence", ReceiveEnd::Silence}});
        else if (key == "SilenceSeconds") m.integer(f, p.silence_seconds);
        else if (key == "DripFeed") m.boolean(f, p.drip_feed);
        if (!m.ok) return false;
    }
    return true;
}

}  // namespace

ParseResult parse_profiles(const std::string& json) {
    static const char* kCorrupt = "O arquivo casillas-dnc.json está corrompido.";
    ParseResult r;
    if (is_blank(json)) return r;
    Reader rd{json};
    Value root;
    if (!rd.value(root)) { r.warning = kCorrupt; return r; }
    rd.ws();
    if (rd.i != json.size()) { r.warning = kCorrupt; return r; }
    if (root.kind == Value::Null) { r.warning = kCorrupt; return r; }
    if (root.kind != Value::Object) { r.warning = kCorrupt; return r; }
    ProfileList list;
    for (auto& [key, f] : root.fields) {
        if (key == "Version") {
            if (f.kind != Value::Number || !f.integer) { r.warning = kCorrupt; return r; }
            list.version = int(f.num);
        } else if (key == "Profiles") {
            if (f.kind == Value::Null) continue;
            if (f.kind != Value::Array) { r.warning = kCorrupt; return r; }
            for (auto& item : f.items) {
                if (item.kind == Value::Null) continue;  // entradas nulas saem, como no Code
                Profile p;
                if (!map_profile(item, p)) { r.warning = kCorrupt; return r; }
                list.profiles.push_back(std::move(p));
            }
        }
    }
    if (list.version > 1) {
        r.warning = "O arquivo casillas-dnc.json é de uma versão mais nova do Casillas Code: atualize o aparelho.";
        return r;
    }
    r.list = std::move(list);
    return r;
}

namespace {

struct Writer {
    std::string out;
    bool first = true;

    void key(const char* k) {
        if (!first) out += ',';
        first = false;
        out += '"';
        out += k;
        out += "\":";
    }
    void text(const std::string& v) {
        out += '"';
        for (unsigned char c : v) {
            if (c == '"') out += "\\\"";
            else if (c == '\\') out += "\\\\";
            else if (c < 0x20) {
                char buf[8];
                std::snprintf(buf, sizeof buf, "\\u%04X", c);
                out += buf;
            } else out += char(c);
        }
        out += '"';
    }
    void integer(const char* k, const std::optional<int>& v) {
        if (!v) return;
        key(k);
        out += std::to_string(*v);
    }
    void boolean(const char* k, const std::optional<bool>& v) {
        if (!v) return;
        key(k);
        out += *v ? "true" : "false";
    }
    template <typename E>
    void enumeration(const char* k, const std::optional<E>& v, std::initializer_list<const char*> names) {
        if (!v) return;
        size_t idx = size_t(*v);
        if (idx >= names.size()) return;
        key(k);
        out += '"';
        out += names.begin()[idx];
        out += '"';
    }
};

}  // namespace

std::string write_profiles(const ProfileList& list) {
    Writer w;
    w.out = "{\"Version\":" + std::to_string(list.version) + ",\"Profiles\":[";
    for (size_t i = 0; i < list.profiles.size(); i++) {
        const Profile& p = list.profiles[i];
        if (i) w.out += ',';
        w.out += '{';
        w.first = true;
        w.key("Name");
        w.text(p.name);
        w.integer("BaudRate", p.baud_rate);
        w.integer("DataBits", p.data_bits);
        w.enumeration("Parity", p.parity, {"None", "Even", "Odd"});
        w.integer("StopBits", p.stop_bits);
        w.enumeration("Flow", p.flow, {"None", "XonXoff", "RtsCts"});
        w.enumeration("LineEnd", p.line_end, {"Lf", "CrLf", "Cr"});
        w.integer("LeaderNulls", p.leader_nulls);
        w.integer("TrailerNulls", p.trailer_nulls);
        w.enumeration("Marker", p.marker, {"None", "Percent"});
        w.boolean("SiemensHeader", p.siemens_header);
        w.integer("BlockSize", p.block_size);
        w.integer("PauseWarningSeconds", p.pause_warning_seconds);
        w.enumeration("ReceiveEnd", p.receive_end, {"Marker", "Silence"});
        w.integer("SilenceSeconds", p.silence_seconds);
        w.boolean("DripFeed", p.drip_feed);
        w.out += '}';
    }
    w.out += "]}";
    return w.out;
}

static std::string fold(const std::string& s) {
    std::string r;
    size_t a = 0, b = s.size();
    while (a < b && (s[a] == ' ' || s[a] == '\t')) a++;
    while (b > a && (s[b - 1] == ' ' || s[b - 1] == '\t')) b--;
    for (size_t i = a; i < b; i++) r += (s[i] >= 'A' && s[i] <= 'Z') ? char(s[i] - 'A' + 'a') : s[i];
    return r;
}

std::string profile_name_problem(const ProfileList& list, const std::string& name, int except) {
    if (is_blank(name)) return "Dê um nome ao perfil.";
    for (size_t i = 0; i < list.profiles.size(); i++)
        if (int(i) != except && fold(list.profiles[i].name) == fold(name)) return "Já existe um perfil com esse nome.";
    return "";
}

}  // namespace dnc
