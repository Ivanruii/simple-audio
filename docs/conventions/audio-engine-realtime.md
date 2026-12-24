---
description: Real-time safety, threading model, COM management, and hardware resilience rules for the Windows audio engine (WASAPI / CoreAudio / ASIO).
---

# Real-Time Audio Engine Conventions (`SimpleAudio.Audio.Windows`)

Audio stability (zero dropouts, clicks, or UI stalls) depends on strictly respecting the Windows real-time audio threading model.

---

## 1. Golden Rule: Real-Time Safety Inside Audio Callbacks

Any code executing on the high-priority audio thread (WASAPI / ASIO callback or DSP mix loop) **MUST** be deterministic and lock-free:

- **FORBIDDEN to allocate managed heap memory:** no `new`, no LINQ, no string interpolation, no boxing, no dynamic collection resizing (`List.Add`), and no capturing closures/delegates.
- **FORBIDDEN to block the thread:** no `lock`, `Monitor`, `SemaphoreSlim.Wait`, `Mutex`, `Task.Wait`, disk I/O, or network calls.
- **FORBIDDEN to touch WinUI / `DispatcherQueue`** directly from the audio callback.
- **REQUIRED:**
  - Pre-allocate reusable sample buffers (`float[]` / `Memory<float>`) outside the hot path and process audio using **`Span<float>`** / **`ReadOnlySpan<float>`**.
  - Read gains, mute flags, and direct routing tables from immutable snapshots swapped atomically (`Volatile.Read` / `Interlocked.Exchange`) or atomic scalars (`Volatile.Read` on `float`/`int`).
  - Apply **smooth gain ramping** (e.g., 5–15 ms) on volume changes, mute toggles, and `A1`/`A2`/`B1` route switches to prevent audible clicks/pops.

---

## 2. Strict Thread Separation Model

1. **Audio Thread (High Priority / MMCSS Pro Audio):**
   - Captures, mixes, and renders sample buffers and computes O(1) peak values per channel.
   - Publishes peak values into atomic slots or a bounded `Channel<MeterFrame>` (`BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest }`).
2. **Control / Device Thread (Background / ThreadPool):**
   - Handles WASAPI/ASIO device enumeration, `IMMNotificationClient` events (USB hot-plug, default endpoint changes), per-app Windows session tracking (`IAudioSessionManager2`), and engine restarts.
   - Serializes engine lifecycle transitions (`Start`, `Stop`, `Restart`, `SwitchMasterClock`) using an async coordinator (`SemaphoreSlim` on the control thread — **never** inside audio callbacks).
3. **UI Thread (WinUI `DispatcherQueue`):**
   - Samples peak snapshots at a capped rate (30–60 FPS) and dispatches non-blocking user commands to the control layer.

---

## 3. Hardware Resilience, COM Cleanup & Master Clock

- **Deterministic COM / NAudio ownership:** wrap `MMDevice`, `AudioClient`, `AudioSessionControl`, and `WasapiCapture`/`WasapiOut` in dedicated `IDisposable` adapters; catch `COMException` (e.g., `AUDCLNT_E_DEVICE_INVALIDATED`, `AUDCLNT_E_DEVICE_IN_USE`) and map them to typed domain results/events.
- **USB hot-plug recovery:** when an external microphone or audio interface is unplugged, transition only that slot to `Disconnected` without interrupting other active channels or freezing the UI, and restore it automatically on reconnect when enabled.
- **Master clock & telemetry:**
  - Enforce the domain invariant: exactly one active output device holds the `Master Clock` designation (falling back automatically to the next valid active device if the master is disconnected).
  - Track `xruns` / dropouts atomically via `Interlocked.Increment` and report live sample rate, buffer size, and effective latency.
- **Centralized volume math:** all perceptual fader curve conversions (`0–100%` ↔ `dB` ↔ linear gain) live in a single pure, unit-tested component in `SimpleAudio.Core`.
