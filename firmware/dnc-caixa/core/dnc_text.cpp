#include "dnc_text.h"

#include <algorithm>
#include <cstdio>

namespace dnc {

static bool is_space(char c) { return c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '\v' || c == '\f'; }

bool is_blank(std::string_view s) {
    return std::all_of(s.begin(), s.end(), is_space);
}

std::string_view trim(std::string_view s) {
    size_t a = 0, z = s.size();
    while (a < z && is_space(s[a])) a++;
    while (z > a && is_space(s[z - 1])) z--;
    return s.substr(a, z - a);
}

static std::string_view trim_start(std::string_view s) {
    size_t a = 0;
    while (a < s.size() && is_space(s[a])) a++;
    return s.substr(a);
}

// ---- LineSplitter ----
void LineSplitter::feed(const char* data, size_t size, const OnLine& on_line) {
    for (size_t i = 0; i < size; i++) {
        char c = data[i];
        if (pending_cr_) {
            pending_cr_ = false;
            if (c == '\n') continue;  // \r\n já fechou a linha no \r
        }
        if (c == '\r' || c == '\n') {
            on_line(current_);
            current_.clear();
            lines_++;
            pending_cr_ = c == '\r';
            continue;
        }
        current_ += c;
    }
}

void LineSplitter::finish(const OnLine& on_line) {
    // "a\n" = ["a"]; "" = [""]; "a" = ["a"]
    if (!current_.empty() || lines_ == 0) {
        on_line(current_);
        lines_++;
    }
    current_.clear();
    pending_cr_ = false;
}

// ---- caracteres que a máquina não lê ----
static std::string hex_byte(unsigned v) {
    char buf[8];
    std::snprintf(buf, sizeof buf, "0x%02X", v & 0xFF);
    return buf;
}

static std::string bad_chars(std::string_view line) {
    std::vector<std::string> bad;
    auto add = [&](std::string s) {
        if (std::find(bad.begin(), bad.end(), s) == bad.end()) bad.push_back(std::move(s));
    };
    for (size_t i = 0; i < line.size();) {
        unsigned char c = line[i];
        if (c >= 0x20 && c <= 0x7E) { i++; continue; }
        if (c == '\t') { add("TAB"); i++; continue; }
        if (c < 0x80) { add(hex_byte(c)); i++; continue; }
        // UTF-8: mostra a letra; byte que não forma UTF-8 (arquivo em Latin-1, por exemplo) sai como 0xNN.
        int n = c >= 0xF0 && c <= 0xF4 ? 4 : c >= 0xE0 ? 3 : c >= 0xC2 && c <= 0xDF ? 2 : 0;
        bool ok = n > 0 && i + n <= line.size();
        uint32_t cp = n == 2 ? c & 0x1F : n == 3 ? c & 0x0F : c & 0x07;
        for (int k = 1; ok && k < n; k++) {
            unsigned char cc = line[i + k];
            if ((cc & 0xC0) != 0x80) ok = false;
            cp = (cp << 6) | (cc & 0x3F);
        }
        if (!ok) { add(hex_byte(c)); i++; continue; }
        if (cp >= 0x80 && cp <= 0x9F) add(hex_byte(cp));  // controle C1
        else add(std::string(line.substr(i, n)));
        i += n;
    }
    std::string out;
    for (auto& b : bad) {
        if (!out.empty()) out += ' ';
        out += b;
    }
    return out;
}

// ---- Scanner ----
void Scanner::line(std::string_view l) {
    std::string bad = bad_chars(l);
    if (!bad.empty()) problems_.push_back({count_ + 1, "Caractere que a máquina não lê: " + bad});
    if (!is_blank(l)) {
        if (first_ < 0) { first_ = count_; first_text_ = std::string(trim(l)); }
        last_ = count_;
        last_text_ = std::string(trim(l));
    }
    count_++;
}

// ---- Siemens ----
std::string siemens_header(const std::string& file_name, std::string* error) {
    std::string base = file_name;
    size_t slash = base.find_last_of("/\\");
    if (slash != std::string::npos) base = base.substr(slash + 1);
    std::string ext;
    size_t dot = base.find_last_of('.');
    if (dot != std::string::npos) { ext = base.substr(dot); base = base.substr(0, dot); }
    std::string name;
    for (char c : base) name += (c >= 'a' && c <= 'z') ? char(c - 32) : c;
    std::string lower_ext;
    for (char c : ext) lower_ext += (c >= 'A' && c <= 'Z') ? char(c + 32) : c;
    std::string kind = lower_ext == ".spf" ? "SPF" : "MPF";
    bool ok = name.size() >= 2 && name.size() <= 24 &&
              std::all_of(name.begin(), name.end(), [](char c) { return (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_'; });
    if (!ok) {
        if (error) *error = "Nome \"" + name + "\" não serve para o Siemens: use de 2 a 24 letras, números ou _ (renomeie o arquivo).";
        return "";
    }
    if (error) error->clear();
    return "%_N_" + name + "_" + kind;
}

// ---- Emitter ----
std::vector<Problem> Emitter::check(const Profile& profile, const std::string& file_name, const Scanner& scan, Emitter* out) {
    std::vector<Problem> problems;
    for (auto& m : profile.missing_for_send()) problems.push_back({0, "Perfil incompleto: " + m});
    if (!problems.empty()) return problems;

    problems = scan.line_problems();
    if (scan.first_content() < 0) problems.push_back({0, "O programa está vazio."});

    Emitter e;
    const std::string& first_line = scan.first_text();
    if (*profile.siemens_header) {
        if (first_line == "%")
            problems.push_back({scan.first_content() + 1,
                "O programa começa com % sozinho (jeito Fanuc); no Siemens o início é o cabeçalho %_N_. Tire o % ou desligue o cabeçalho Siemens."});
        else if (first_line.rfind("%_N_", 0) != 0) {
            std::string error;
            std::string header = siemens_header(file_name, &error);
            if (header.empty()) problems.push_back({0, error});
            else {
                bool spf = header.size() >= 4 && header.compare(header.size() - 4, 4, "_SPF") == 0;
                e.head_.push_back(header);
                e.head_.push_back(std::string(";$PATH=/_N_") + (spf ? "SPF" : "MPF") + "_DIR");
            }
        }
    } else if (*profile.marker == Marker::Percent && first_line != "%") {
        e.head_.push_back("%");
    }
    if (*profile.marker == Marker::Percent) {
        int last = scan.last_content();
        if (last < 0 || scan.last_text() != "%" || last == scan.first_content()) e.tail_.push_back("%");
    }
    e.eol_ = *profile.line_end == LineEnd::CrLf ? "\r\n" : *profile.line_end == LineEnd::Cr ? "\r" : "\n";
    e.leader_ = *profile.leader_nulls;
    e.trailer_ = *profile.trailer_nulls;
    if (out) *out = e;
    return problems;
}

std::string Emitter::start() const {
    std::string s(size_t(leader_), '\0');
    for (auto& h : head_) s += h + eol_;
    return s;
}

std::string Emitter::line(std::string_view l) const {
    std::string s(l);
    s += eol_;
    return s;
}

std::string Emitter::end() const {
    std::string s;
    for (auto& t : tail_) s += t + eol_;
    s.append(size_t(trailer_), '\0');
    return s;
}

Prepared prepare(std::string_view text, const std::string& file_name, const Profile& profile) {
    Prepared r;
    std::vector<std::string> lines;
    LineSplitter split;
    auto keep = [&](std::string_view l) { lines.emplace_back(l); };
    split.feed(text.data(), text.size(), keep);
    split.finish(keep);
    Scanner scan;
    for (auto& l : lines) scan.line(l);
    Emitter e;
    r.problems = Emitter::check(profile, file_name, scan, &e);
    if (!r.problems.empty()) return r;
    r.bytes = e.start();
    for (auto& l : lines) {
        r.bytes += e.line(l);
        r.line_ends.push_back(int(r.bytes.size()));
    }
    r.bytes += e.end();
    return r;
}

// ---- recepção ----
static bool keep_byte(uint8_t raw, bool seven, char& out) {
    uint8_t b = seven ? raw & 0x7F : raw;
    if (b == 0x00 || b == 0x7F || (b >= 0x11 && b <= 0x14)) return false;
    out = b < 0x80 ? char(b) : '?';
    return true;
}

void StartFinder::on_line(std::string_view l) {
    std::string_view t = trim_start(l);
    if (!found_ && !t.empty() && t[0] == '%') found_ = true;
}

void StartFinder::feed(const uint8_t* data, size_t size) {
    if (found_) return;
    filtered_.clear();
    char c;
    for (size_t i = 0; i < size; i++)
        if (keep_byte(data[i], seven_, c)) filtered_ += c;
    split_.feed(filtered_.data(), filtered_.size(), [this](std::string_view l) { on_line(l); });
}

void StartFinder::finish() {
    if (!found_) split_.finish([this](std::string_view l) { on_line(l); });
}

Cleaner::Cleaner(const Profile& profile, bool has_start, OnText out)
    : seven_(profile.data_bits == 7),
      state_(profile.marker == Marker::Percent && has_start ? WaitStart : Body),
      out_(std::move(out)) {
    marker_mode_ = state_ == WaitStart;
}

void Cleaner::on_line(std::string_view line) {
    if (state_ == Done) return;
    if (state_ == WaitStart) {
        std::string_view t = trim_start(line);
        if (t.empty() || t[0] != '%') return;
        state_ = Body;
    }
    if (is_blank(line)) {
        if (started_) blank_++;
    } else {
        for (; blank_ > 0; blank_--) out_("\n");
        std::string s(line);
        s += '\n';
        out_(s);
        started_ = true;
    }
    if (marker_mode_) {
        if (!first_of_marker_ && trim(line) == "%") state_ = Done;
        first_of_marker_ = false;
    }
}

void Cleaner::feed(const uint8_t* data, size_t size) {
    filtered_.clear();
    char c;
    for (size_t i = 0; i < size; i++)
        if (keep_byte(data[i], seven_, c)) filtered_ += c;
    split_.feed(filtered_.data(), filtered_.size(), [this](std::string_view l) { on_line(l); });
}

void Cleaner::finish() {
    split_.finish([this](std::string_view l) { on_line(l); });
}

std::string extract(const uint8_t* data, size_t size, const Profile& profile) {
    StartFinder finder(profile);
    finder.feed(data, size);
    finder.finish();
    std::string out;
    Cleaner cleaner(profile, finder.found(), [&](std::string_view s) { out += s; });
    cleaner.feed(data, size);
    cleaner.finish();
    return out;
}

bool ReceiveWatcher::feed(const uint8_t* data, size_t size) {
    if (!enabled_ || complete_) return complete_;
    for (size_t i = 0; i < size; i++) {
        uint8_t b = data[i] & 0x7F;
        if (b == 0x0A || b == 0x0D) { line_start_ = true; continue; }
        if (b == 0x00 || b == 0x20 || (b >= 0x11 && b <= 0x14)) continue;
        if (line_start_ && b == '%' && ++percent_lines_ >= 2) { complete_ = true; return true; }
        line_start_ = false;
    }
    return false;
}

}  // namespace dnc
