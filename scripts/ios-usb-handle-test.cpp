// GPL-3.0-only. Compile with the pinned transport source, replacing libusb's
// device I/O with a deterministic UsbDk redirect. No host USB device is opened.
#include <libusb.h>
#include <cstring>
#include <cstdio>

namespace fixture {
    unsigned opens{}, closes{}, requests{}, exits{}, claims{}, releases{}, restores{};
    bool gone{}, quicktime{}, fail_claim{}, wrong_serial{};
    libusb_device* phone = reinterpret_cast<libusb_device*>(1);
    libusb_device_handle* file = reinterpret_cast<libusb_device_handle*>(2);
    void reset(bool video = false) {
        opens = closes = requests = exits = claims = releases = restores = 0;
        gone = fail_claim = wrong_serial = false;
        quicktime = video;
    }
    int init(libusb_context** ctx) { *ctx = reinterpret_cast<libusb_context*>(3); return 0; }
    void finish(libusb_context*) { ++exits; }
    int list(libusb_context*, libusb_device*** items) { *items = &phone; return gone ? 0 : 1; }
    int ports(libusb_device*, unsigned char* buf, int) { buf[0] = 7; return 1; }
    void unlist(libusb_device**, int) {}
    libusb_device* retain(libusb_device* d) { return d; }
    void release(libusb_device*) {}
    int descriptor(libusb_device*, libusb_device_descriptor* d) {
        d->idVendor = 0x05ac; d->idProduct = quicktime ? 0x12a9 : 0x12a8;
        d->iSerialNumber = 1; d->bNumConfigurations = quicktime ? 1 : 0; return 0;
    }
    int config(libusb_device*, int, libusb_config_descriptor** out) {
        static libusb_endpoint_descriptor ep[2]{};
        for(int i=0; i<2; ++i) {
            ep[i].bEndpointAddress = i ? 0x02 : 0x81;
            ep[i].bmAttributes = LIBUSB_TRANSFER_TYPE_BULK;
            ep[i].wMaxPacketSize = 512;
        }
        static libusb_interface_descriptor alt{};
        alt.bInterfaceNumber = 2; alt.bInterfaceClass = 0xff; alt.bInterfaceSubClass = 0x2a;
        alt.bNumEndpoints = 2; alt.endpoint = ep;
        static libusb_interface group{};
        group.num_altsetting = 1; group.altsetting = &alt;
        static libusb_config_descriptor result{};
        result.bConfigurationValue = 5; result.bNumInterfaces = 1; result.interface = &group;
        *out = &result; return 0;
    }
    int open(libusb_device*, libusb_device_handle** h) {
        ++opens;
        if (gone || opens > 1) return LIBUSB_ERROR_NO_DEVICE;
        *h = file; return 0;
    }
    void close(libusb_device_handle*) { ++closes; gone = true; }
    int serial(libusb_device_handle*, int, unsigned char* text, int) {
        std::memcpy(text, wrong_serial ? "OTHER123" : "ABC12345", 8); return 8;
    }
    int active(libusb_device_handle*, int* config) { *config = quicktime ? 5 : 3; return 0; }
    int claim(libusb_device_handle* h, int index) {
        if (gone || h != file || index != 2 || !quicktime) return LIBUSB_ERROR_NO_DEVICE;
        ++claims; return fail_claim ? LIBUSB_ERROR_BUSY : 0;
    }
    int unclaim(libusb_device_handle* h, int index) {
        if (gone || h != file || index != 2) return LIBUSB_ERROR_NO_DEVICE;
        ++releases; return 0;
    }
    int bulk(libusb_device_handle* h, unsigned char ep, unsigned char* p, int length, int* size, unsigned) {
        if (gone || h != file || claims != 1 || releases || ep != 0x81 || length < 1) return LIBUSB_ERROR_IO;
        p[0] = 42; *size = 1; return 0;
    }
    int control(libusb_device_handle* handle, int, int request, int, int index,
        unsigned char*, int, unsigned int) {
        if (gone || handle != file || request != 0x52) return -1;
        if (index == 0 && quicktime && claims == releases) { ++restores; return 0; }
        if (index != 2 || quicktime) return -1;
        ++requests; return 0;
    }
}

#define libusb_init fixture::init
#define libusb_set_option(...) 0
#define libusb_exit fixture::finish
#define libusb_get_device_list fixture::list
#define libusb_free_device_list fixture::unlist
#define libusb_ref_device fixture::retain
#define libusb_unref_device fixture::release
#define libusb_get_device_descriptor fixture::descriptor
#define libusb_get_config_descriptor fixture::config
#define libusb_free_config_descriptor(...) ((void)0)
#define libusb_claim_interface fixture::claim
#define libusb_release_interface fixture::unclaim
#define libusb_bulk_transfer fixture::bulk
#define libusb_get_port_numbers fixture::ports
#define libusb_get_bus_number(...) 1
#define libusb_get_device_address(...) 2
#define libusb_open fixture::open
#define libusb_close fixture::close
#define libusb_get_string_descriptor_ascii fixture::serial
#define libusb_get_configuration fixture::active
#define libusb_control_transfer fixture::control
#include "Transport/QtUsbTransport.cpp"

int main() try {
    using namespace iPhoneMirror::transport;
    for (int scenario = 0; scenario < 3; ++scenario) {
        fixture::reset();
        bool activated{};
        try {
            QtUsbContext ctx(true);
            auto phone = ctx.find_apple_device(AppleUsbIdentity{.serial = "ABC12345"});
            if (!phone) return 2;
            auto target = make_apple_usb_identity(*phone);
            if (scenario == 1) target.serial = "OTHER123";
            if (scenario != 2) activated = QtUsbConnection::enable_quicktime_configuration(ctx, target);
        } catch (const std::exception& e) {
            if (scenario != 1) { std::printf("FAIL: %s\n", e.what()); return 3; }
        }
        if (activated != (scenario == 0) || fixture::opens != 1 || fixture::closes != 1 ||
            fixture::requests != (scenario == 0 ? 1u : 0u) || fixture::exits != 1) return 4;
    }
    const AppleUsbIdentity target{.serial = "ABC12345", .topology_id = "1:7", .original_product_id = 0x12a8};
    for (int cycle = 0; cycle < 100; ++cycle) {
        fixture::reset(true);
        {
            QtUsbContext ctx(true);
            auto phone = ctx.find_apple_device(target, true);
            if (!phone || !phone->active_configuration_known || phone->active_configuration != 5) return 5;
            if (!apple_usb_serial_equal(phone->serial, target.serial)) {
                std::puts("FAIL: USB port selected without matching the device serial.");
                return 14;
            }
            auto video = QtUsbConnection::open_quicktime(ctx, target, false);
            unsigned char b[1]{};
            if (video.read(b, 100) != 1 || b[0] != 42) return 6;
            if (!video.request_normal_configuration()) return 7;
        }
        if (fixture::claims != 1 || fixture::releases != 1 || fixture::restores != 1 ||
            fixture::opens != 1 || fixture::closes != 1 || fixture::exits != 1) return 8;
    }
    fixture::reset(true);
    fixture::fail_claim = true;
    try {
        QtUsbContext ctx(true);
        auto video = QtUsbConnection::open_quicktime(ctx, target, false);
        return 9;
    } catch (const UsbError& e) { if (e.code() != LIBUSB_ERROR_BUSY) return 10; }
    if (fixture::closes != 1 || fixture::exits != 1 || fixture::releases != 0) return 11;
    // Unplug between a successful claim and the first read. Even if release
    // fails, no active identity may survive for the next device on this port.
    fixture::reset(true);
    {
        QtUsbContext ctx(true);
        auto video = QtUsbConnection::open_quicktime(ctx, target, false);
        if (!apple_usb_serial_equal(cached_active_apple_usb_serial(target.topology_id), target.serial)) return 18;
        fixture::gone = true;
        unsigned char b[1]{};
        try {
            (void)video.read(b, 100);
            return 19;
        } catch (const UsbError& error) {
            if (error.code() != LIBUSB_ERROR_IO) return 20;
        }
        video.close();
        video.close();
        if (video.valid() || !cached_active_apple_usb_serial(target.topology_id).empty()) return 21;
    }
    if (fixture::closes != 1 || fixture::exits != 1) return 22;
    fixture::reset(true);
    fixture::wrong_serial = true;
    {
        QtUsbContext ctx(true);
        if (ctx.find_apple_device(target, true)) return 12;
    }
    if (fixture::closes != 1 || fixture::claims || fixture::requests) return 13;
    fixture::reset(true);
    {
        QtUsbContext ctx(true);
        if (!QtUsbConnection::disable_quicktime_configuration(ctx, target)) return 15;
    }
    if (fixture::opens != 1 || fixture::closes != 1 || fixture::restores != 1) return 16;
    std::puts("PASS: activation, cancel, unplug before first read, wrong device, claim failure, fallback restore and 100 reopen/read/restore cycles.");
} catch (const std::exception& error) {
    std::printf("FAIL: %s\n", error.what());
    return 17;
}
