"""Enclave adaptation of the iUsbBridge runtime (noncommercial, RayrenSX).
Only the explicitly selected, authenticated wireless session can supply frames.
No listener, image files, image logging or secondary device discovery.
"""
import asyncio
import contextlib
import os
import re
import struct

from pymobiledevice3.services.dvt.instruments.dvt_provider import DvtProvider
from pymobiledevice3.services.dvt.instruments.screenshot import Screenshot
from pymobiledevice3.remote.core_device.screen_capture_service import ScreenCaptureService
from pymobiledevice3.remote.core_device.device_info import DeviceInfoService

MAX_FRAME = 24 * 1024 * 1024
PIPE_PATTERN = re.compile(r'EnclavePreview-[a-f0-9]{32}')
# Reserved in the size prefix. A normal frame, including one from an older
# bridge, never grants permission to drive the system UI.
UNLOCKED_FRAME = 1 << 30
LOCKED_FRAME = 1 << 29
LOCK_WAIT = 60


async def discover_verified(browse, verify, timeout, udid, discovery_error):
    """Give early answers to the original pair verifier, keeping a cold-LAN budget."""
    remaining = float(timeout)
    last_error = None
    seen = set()
    for window in (.45, 1.25, 3.3, remaining):
        if remaining <= 0:
            break
        window = min(window, remaining)
        remaining -= window
        answers = await browse(timeout=window)
        fresh = []
        for answer in answers:
            key = (answer.instance, answer.port, tuple(sorted(a.full_ip for a in answer.addresses)))
            if key not in seen and (answer.addresses or remaining <= 0):
                seen.add(key)
                fresh.append(answer)
        if fresh:
            try:
                # Preserve the upstream trust check, address-family handling
                # and cancellation cleanup. No USB fallback or automatic pairing.
                verified = await verify(fresh, udid)
                if verified:
                    return verified
            except discovery_error as exc:
                if exc.code not in ('wireless_address_resolution_failed', 'wireless_remote_pairing_failed'):
                    raise
                last_error = exc
    if last_error is not None:
        raise last_error
    return []


def _eligible(session, rsd):
    expected = (session.udid or '').replace('-', '').lower()
    return (session.transport_mode == 'wireless' and rsd is not None and
            session.rsd is rsd and session.gate_open and session._session_ready.is_set() and
            len(expected) in (24, 40) and expected == (rsd.udid or '').replace('-', '').lower())


def _unlocked(info):
    if not isinstance(info, dict):
        return False
    if any(info.get(field) is not False for field in ('passcodeRequired', 'isLocked', 'locked') if field in info):
        return False
    return (info.get('unlockedSinceBoot', True) is True and
            (info.get('passcodeRequired') is False or info.get('isLocked') is False))


def _locked(info):
    # Never infer a lock from missing data, a dark image or an unavailable
    # service. First unlock after reboot must remain on the phone.
    if not isinstance(info, dict) or info.get('unlockedSinceBoot') is not True:
        return False
    flags = [info[field] for field in ('passcodeRequired', 'isLocked', 'locked') if field in info]
    return bool(flags) and all(value is True for value in flags)


async def _check_lock(session, rsd, notify=None):
    loop = asyncio.get_running_loop()
    try:
        async with asyncio.timeout(3) as deadline, DeviceInfoService(rsd) as device:
            waiting = active = False
            while _eligible(session, rsd):
                async with asyncio.timeout(1.2):
                    info = await device.get_lockstate()
                if not _eligible(session, rsd):
                    return
                now = loop.time()
                if _unlocked(info):
                    if not active:
                        active = True
                        session._enclave_unlock_at = now
                        session._enclave_locked_until = 0
                        deadline.reschedule(now + 10)
                    session._enclave_unlocked_until = now + 1.4
                elif not active and _locked(info):
                    if not waiting:
                        waiting = True
                        deadline.reschedule(now + LOCK_WAIT)
                    session._enclave_locked_until = now + 1.4
                    if notify is not None:
                        await notify()
                else:
                    return
                if (ready := getattr(session, '_enclave_checked', None)) is not None:
                    ready.set()
                await asyncio.sleep(0.75)
    except Exception:
        pass
    finally:
        session._enclave_unlocked_until = session._enclave_locked_until = 0
        if (ready := getattr(session, '_enclave_checked', None)) is not None:
            ready.set()


def _write_frame(pipe, png, unlocked=False, locked=False):
    header = len(png) | (UNLOCKED_FRAME if unlocked else LOCKED_FRAME if locked else 0)
    for part in (struct.pack('<I', header), png):
        view = memoryview(part)
        while view:
            written = pipe.write(view)
            if not written:
                raise BrokenPipeError()
            view = view[written:]


async def _frames(session, rsd, pipe, capture):
    loop = asyncio.get_running_loop()
    wake = session._enclave_wake = asyncio.Event()
    previous = None
    unchanged = 0
    while _eligible(session, rsd):
        wake.clear()
        started = loop.time()
        async with asyncio.timeout(4):
            png = await capture()
        if not _eligible(session, rsd):
            return
        if not (isinstance(png, (bytes, bytearray)) and 32 <= len(png) <= MAX_FRAME
                and png.startswith(b'\x89PNG\r\n\x1a\n')):
            raise ValueError('Invalid preview frame')
        # Back pressure: one outstanding image. Never queue old screen content
        # ahead of an input event on the bridge event loop.
        # Never authorize a screenshot captured before the unlock transition.
        if previous is None and (ready := getattr(session, '_enclave_checked', None)) is not None:
            with contextlib.suppress(TimeoutError):
                await asyncio.wait_for(ready.wait(), 1.3)
        if not _eligible(session, rsd):
            return
        async with session._enclave_write:
            if not _eligible(session, rsd):
                return
            now = loop.time()
            unlocked = (started >= getattr(session, '_enclave_unlock_at', 0) and
                        now < getattr(session, '_enclave_unlocked_until', 0))
            locked = now < getattr(session, '_enclave_locked_until', 0)
            await asyncio.to_thread(_write_frame, pipe, png, unlocked, locked)
        unchanged = unchanged + 1 if png == previous else 0
        previous = png
        # Back off on still content. A mouse/key event wakes the next capture,
        # even if the previous one was a stationary frame.
        interval = 0.33 if unchanged >= 6 and not unlocked else 1 / 24
        if locked:
            interval = 0.25
        delay = interval - (loop.time() - started)
        if delay > 0:
            with contextlib.suppress(TimeoutError):
                await asyncio.wait_for(wake.wait(), delay)
        else:
            await asyncio.sleep(0)


async def _capture(session, rsd, pipe):
    try:
        async with contextlib.AsyncExitStack() as stack:
            async with asyncio.timeout(4):
                hub = await stack.enter_async_context(DvtProvider(rsd))
                screen = await stack.enter_async_context(Screenshot(hub))
            await _frames(session, rsd, pipe, screen.get_screenshot)
        return
    except (BrokenPipeError, asyncio.CancelledError):
        raise
    except Exception:
        if not _eligible(session, rsd):
            return
    # Some developer images expose only the CoreDevice endpoint.
    async with ScreenCaptureService(rsd) as screen:
        async def capture():
            return (await screen.capture_screenshot())['image']
        await _frames(session, rsd, pipe, capture)


async def _run(session, name):
    rsd = session.rsd
    if not _eligible(session, rsd) or not PIPE_PATTERN.fullmatch(name):
        return
    monitor = None
    try:
        with open(r'\\.\pipe' + '\\' + name, 'wb', buffering=0) as pipe:
            session._enclave_write = asyncio.Lock()
            session._enclave_checked = None
            session._enclave_locked_until = session._enclave_unlocked_until = 0
            if os.environ.pop('ENCLAVE_ONE_TAP', '') == '1':
                session._enclave_checked = asyncio.Event()
                async def notify():
                    # A status-only header never enables the input surface.
                    async with session._enclave_write:
                        if _eligible(session, rsd):
                            await asyncio.to_thread(_write_frame, pipe, b'', False, True)
                monitor = asyncio.create_task(_check_lock(session, rsd, notify))
            while _eligible(session, rsd):
                try:
                    await _capture(session, rsd, pipe)
                    return
                except (BrokenPipeError, asyncio.CancelledError):
                    raise
                except Exception:
                    if monitor is None:
                        return
                    await asyncio.wait_for(session._enclave_checked.wait(), 1.5)
                    if asyncio.get_running_loop().time() >= session._enclave_locked_until:
                        return
                    # Some devices withhold screenshots until the user unlocks.
                    await asyncio.sleep(1)
    except Exception:
        # EOF informs the owner. Never forward phone content or paths to logs.
        return
    finally:
        session._enclave_wake = None
        if monitor is not None:
            monitor.cancel()
            await asyncio.gather(monitor, return_exceptions=True)


def start_preview(session):
    name = os.environ.pop('ENCLAVE_DISPLAY_PIPE', '')
    if PIPE_PATTERN.fullmatch(name) and _eligible(session, session.rsd):
        session._enclave_preview = asyncio.create_task(_run(session, name))


async def stop_preview(session):
    task = getattr(session, '_enclave_preview', None)
    if task:
        session._enclave_preview = None
        task.cancel()
        with contextlib.suppress(TimeoutError):
            async with asyncio.timeout(2):
                await asyncio.gather(task, return_exceptions=True)
