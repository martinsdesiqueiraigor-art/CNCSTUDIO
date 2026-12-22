#include "dnc_sender.h"

#include <algorithm>

namespace dnc {

double byte_seconds(const Profile& profile) {
    int bits = 1 + *profile.data_bits + (*profile.parity == Parity::None ? 0 : 1) + *profile.stop_bits;
    return double(bits) / *profile.baud_rate;
}

Sender::Sender(const Profile& profile, const Emitter& emitter, int line_count, ReadFn read)
    : emitter_(emitter),
      read_(std::move(read)),
      line_count_(line_count),
      block_(size_t(*profile.block_size)),
      byte_seconds_(byte_seconds(profile)),
      flow_(*profile.flow),
      pause_warning_(*profile.pause_warning_seconds) {}

bool Sender::holding() const {
    switch (flow_) {
        case Flow::XonXoff: return xoff_;
        case Flow::RtsCts: return !clear_to_send_;
        default: return false;
    }
}

void Sender::received(const uint8_t* data, size_t size) {
    if (flow_ != Flow::XonXoff) return;
    for (size_t i = 0; i < size; i++) {
        if (data[i] == kXoff) xoff_ = true;
        else if (data[i] == kXon) xoff_ = false;
    }
}

void Sender::fill() {
    if (consumed_ > 0) {
        buffer_.erase(0, consumed_);
        consumed_ = 0;
    }
    if (!started_) {
        started_ = true;
        std::string s = emitter_.start();
        buffer_ += s;
        produced_ += s.size();
    }
    auto on_line = [this](std::string_view l) {
        std::string s = emitter_.line(l);
        buffer_ += s;
        produced_ += s.size();
        line_ends_.push_back(produced_);
    };
    char chunk[512];
    while (!eof_ && buffer_.size() < block_) {
        long n = read_(chunk, sizeof chunk);
        if (n < 0) { failed_ = true; return; }
        if (n == 0) {
            eof_ = true;
            split_.finish(on_line);
            std::string s = emitter_.end();
            buffer_ += s;
            produced_ += s.size();
            break;
        }
        split_.feed(chunk, size_t(n), on_line);
    }
}

Step Sender::next(double now) {
    if (stop_) return {Action::Stopped};
    fill();
    if (failed_) return {Action::Failed};
    if (eof_ && buffer_.size() == consumed_) {
        Step s{Action::Done};
        s.wait_seconds = std::max(0.0, line_busy_until_ - now);
        return s;
    }
    if (holding()) {
        if (paused_since_ < 0) paused_since_ = now;
        Step s{Action::Paused};
        s.paused_seconds = now - paused_since_;
        s.long_pause = s.paused_seconds > pause_warning_;
        return s;
    }
    paused_since_ = -1;
    if (line_busy_until_ > now) {
        Step s{Action::Wait};
        s.wait_seconds = line_busy_until_ - now;
        return s;
    }
    size_t count = std::min(block_, buffer_.size() - consumed_);
    Step s{Action::Write};
    s.data = std::string_view(buffer_).substr(consumed_, count);
    consumed_ += count;
    line_busy_until_ = std::max(now, line_busy_until_) + double(count) * byte_seconds_;
    sent_ += count;
    while (!line_ends_.empty() && line_ends_.front() <= sent_) {
        line_ends_.pop_front();
        lines_sent_++;
    }
    return s;
}

}  // namespace dnc
