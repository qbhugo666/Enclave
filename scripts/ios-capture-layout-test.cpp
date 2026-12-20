// GPL-3.0-only. Compile next to CoreApi.cpp using its quoted include and
// link the actual compiled capture objects. No session is started.
#include "Capture/CaptureSession.h"
#include <algorithm>
#include <cstdio>
#include <new>

int main() {
    using iPhoneMirror::capture::CaptureSession;
    alignas(CaptureSession) unsigned char storage[sizeof(CaptureSession) + 64];
    for (int n = 0; n < 1000; ++n) {
        std::fill_n(storage, sizeof(storage), 0xa5);
        auto* session = ::new (storage) CaptureSession("FIXTURE", false);
        session->~CaptureSession();
        if (!std::all_of(storage + sizeof(CaptureSession), storage + sizeof(storage),
            [](unsigned char byte) { return byte == 0xa5; })) {
            std::puts("FAIL: CaptureSession overran its allocation.");
            return 1;
        }
    }
    std::printf("PASS: 1000 CaptureSession create/destroy cycles with boundary checks, size=%zu.\n",
        sizeof(CaptureSession));
}
