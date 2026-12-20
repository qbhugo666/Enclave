# This setup command is distributed under the bundled iUsbBridge license.
import asyncio
import contextlib
import json
import re

from pymobiledevice3.exceptions import PairingError


def add_prepare_option(parser):
    parser.add_argument('--prepare-usb', action='store_true',
                        help='使用指定 USB 设备完成信任，可选开启局域网连接')


def same_device(actual, expected):
    return isinstance(actual, str) and actual.replace('-', '').lower() == expected.replace('-', '').lower()


async def prepare_from_args(args, parser, open_device, wifi_enabled, error_code):
    if args.transport != 'usb' or not args.udid or not re.fullmatch(
            r'(?:[0-9a-f]{8}-?[0-9a-f]{16}|[0-9a-f]{40})', args.udid, re.I):
        parser.error('--prepare-usb requires a USB device identity')
    return await prepare_usb(args.udid, args.enable_wifi_sync, open_device, wifi_enabled, error_code)


async def prepare_usb(udid, enable_wifi, open_device, wifi_enabled, error_code):
    def emit(event, **values):
        print(json.dumps({'event': event, **values}), flush=True)

    lockdown = None
    try:
        async with asyncio.timeout(50):
            lockdown = await open_device(serial=udid, connection_type='USB', autopair=False)
            # Before trusting, iOS may withhold UniqueDeviceID. The connected
            # USB mux serial is still available as the client's identifier.
            if not same_device(lockdown.identifier, udid) or (
                    lockdown.udid is not None and not same_device(lockdown.udid, udid)):
                emit('error', code='device_identity_mismatch')
                return 1
            if not lockdown.paired:
                emit('status', code='waiting_for_trust')
                await lockdown.pair(timeout=35)
                if not await lockdown.validate_pairing():
                    emit('error', code='apple_device_not_trusted')
                    return 1
            if not same_device(lockdown.udid, udid):
                emit('error', code='device_identity_mismatch')
                return 1

            wifi_ready = False
            if enable_wifi:
                try:
                    if not await wifi_enabled(lockdown):
                        await lockdown.set_enable_wifi_connections(True)
                    wifi_ready = await wifi_enabled(lockdown)
                except Exception:
                    # RemotePairing can still prepare wireless when this service is unavailable.
                    emit('status', code='wifi_setup_unavailable')
            emit('usb_prepared', udid=udid, wifi=wifi_ready)
            return 0
    except (PairingError, TimeoutError):
        emit('error', code='apple_device_not_trusted')
        return 1
    except Exception as error:
        emit('error', code=error_code(error))
        return 1
    finally:
        if lockdown is not None:
            with contextlib.suppress(Exception):
                async with asyncio.timeout(3):
                    await lockdown.close()
