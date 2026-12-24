---
description: Official .NET 10 / C# coding standards, practical SOLID guidelines, and Clean Code rules for Simple Audio.
---

# .NET 10, SOLID & Clean Code Conventions

---

## 1. C# / .NET 10 Standards

### Naming Conventions (Microsoft .NET Guidelines)
- **Namespaces, types, methods, properties, events, and constants:** `PascalCase` (`AudioRoutingEngine`, `OutputBusId`, `DefaultSampleRateHz`).
- **Interfaces:** `I` prefix + capability-oriented noun (`IAudioRouter`, `IDeviceEnumerator`, `IProfileStore`).
- **Private instance fields:** `_camelCase` (`_audioRouter`, `_logger`).
- **Private `static readonly` fields:** `s_camelCase` (`s_jsonOptions`).
- **Parameters and local variables:** `camelCase` (`volumePercent`, `cancellationToken`).
- **Asynchronous methods:** mandatory `Async` suffix (`ApplyProfileAsync`, `RestartEngineAsync`), except XAML UI event handlers.
- **Language:** clear, consistent **English** for all source code, identifiers, comments, commits, tests, and documentation; user-facing UI text lives in `.resw` localization resources.

### Modern C# / .NET 10 Practices
- Use **file-scoped namespaces** (`namespace SimpleAudio.Core.Routing;`).
- Mark all concrete classes **`sealed`** unless explicitly designed for inheritance.
- Prefer **`record` / `readonly record struct`** for value objects, domain events, snapshots, and immutable models (`VolumeLevel`, `AudioSlotId`, `MeterReading`).
- Use **primary constructors** when they improve clarity in DI services, validating dependencies with `ArgumentNullException.ThrowIfNull(...)` or assigning to `private readonly` fields (avoid accidental double-capture of primary constructor parameters).
- Expose **read-only or immutable collections** in public APIs (`IReadOnlyList<T>`, `IReadOnlySet<T>`, `IReadOnlyDictionary<TKey, TValue>`, `FrozenDictionary<TKey, TValue>`).
- Honor **Nullable Reference Types (`<Nullable>enable</Nullable>`)**: never silence warnings with `!` (null-forgiving operator) unless required by XAML/DI lifecycle and clearly justified.
- Inject `TimeProvider` instead of calling `DateTime.UtcNow` or `Task.Delay` directly when time affects testable logic.

---

## 2. SOLID Principles Applied to Simple Audio

### S — Single Responsibility Principle
- Every class must have a single reason to change.
- **Good:** separate `AudioRoutingState` (rules mapping sources to outputs), `ProfileSerializer` (JSON persistence), and `WasapiSessionMonitor` (Windows audio session discovery).
- **Bad:** a monolithic 1,500-line `AudioManager` mixing COM/WASAPI calls, JSON file I/O, profile logic, and UI property notifications.

### O — Open/Closed Principle
- Extend capabilities by adding new interface implementations rather than growing giant `switch` statements over driver types.
- **Example:** `IAudioBackend` implemented separately by `WasapiSharedBackend`, `WasapiExclusiveBackend`, `AsioBackend`, and `VirtualBusBackend` registered via DI.

### L — Liskov Substitution Principle
- Every implementation must honor the preconditions, postconditions, and documented behavior of its contract.
- If a backend does not support a feature (e.g., custom buffer sizing in WASAPI Shared mode), expose explicit capabilities (`AudioBackendCapabilities`) instead of throwing `NotImplementedException` at runtime.

### I — Interface Segregation Principle
- Keep interfaces small, cohesive, and consumer-focused:
  - `IDeviceDiscoveryService` (enumerate and monitor devices)
  - `IVolumeController` (volume, mute, solo)
  - `IRoutingController` (toggle `A1`/`A2`/`B1` routes per source)
  - `IAudioMeterFeed` (reactive peak level stream)
  - `IMasterClockService` (master clock assignment and sync health)
- **Avoid** god interfaces (`IAudioSystem` with 35 methods) that force ViewModels and tests to depend on unrelated members.

### D — Dependency Inversion Principle
- `SimpleAudio.Core` defines ports (interfaces); `SimpleAudio.Audio.Windows` and `SimpleAudio.App` provide adapters.
- Always inject dependencies through **constructors** wired at the Composition Root (`Microsoft.Extensions.DependencyInjection`). Never use the Service Locator antipattern (`App.Services.GetRequiredService<T>()` scattered across ViewModels or services).

---

## 3. Clean Code Rules

- **Intention-revealing names:** use domain vocabulary (`RouteSourceToOutput`, `PromoteMasterClock`, `EffectiveGainLinear`, `IsMutedBySolo`) instead of vague names (`UpdateData`, `Process`, `Flag1`, `Helper`).
- **Small, single-purpose methods:** aim for concise methods (< 30 lines) with early returns (*guard clauses*) and shallow nesting (max 2–3 levels).
- **No magic strings or raw literals (including zero and empty values):** never place inline string literals, numeric literals, or empty/zero boundary values directly inside conditions, comparisons, clamps, or domain logic. Always declare descriptive named constants (`const` / `static readonly`) or variables with explicit units and intent — including for zero (`0`, `0.0f`), unity (`1.0f`), and empty values (`""` / empty defaults).
  - **Bad:**
    ```csharp
    if (current <= 0.0f) { samples.Clear(); return; }
    if (MathF.Abs(target - current) <= 1e-5f) { ... }
    if (name == "" || mode == "Strict") { ... }
    ```
  - **Good:**
    ```csharp
    public const int MinPercent = 0;
    public const int MaxPercent = 100;
    private const float SilentGain = 0.0f;
    private const float UnityGain = 1.0f;
    private const float GainConvergenceEpsilon = 1e-5f;
    private const string EmptyText = "";
    private const string StrictClockModeName = "Strict";

    if (current <= SilentGain) { samples.Clear(); return; }
    if (MathF.Abs(target - current) <= GainConvergenceEpsilon) { ... }
    if (name == EmptyText || mode == StrictClockModeName) { ... }
    ```
- **Immutability by default:** minimize shared mutable state; encapsulate state transitions in domain methods that enforce invariants (e.g., exactly **one** active device can hold the `Master Clock` role at any time).
- **Comments explain *why*, not *what*:** never narrate obvious code; document only non-obvious constraints (WASAPI/COM quirks, latency trade-offs, Windows App SDK workarounds).
- **Zero dead code:** never leave commented-out code blocks, `#region` wrappers hiding oversized classes, or unused helpers.

---

## 4. Async, Error Handling & Structured Logging

### `async` / `await`
- Always accept and forward `CancellationToken cancellationToken = default` across async call chains.
- In library projects (`SimpleAudio.Core`, `SimpleAudio.Audio.Windows`), use `.ConfigureAwait(false)` consistently.
- Never use `async void` (only exception: unavoidable WinUI event handlers wrapped in `try/catch` with logging) and never block with `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()`.

### Domain Results vs Exceptions
- **Expected hardware/environment failures** (unplugged USB device, exclusive device busy, corrupt profile JSON): return an explicit `OperationResult` / `OperationResult<T>` containing a typed error code and localizable message key instead of using exceptions for control flow.
- **Contract/programming bugs** (`null` arguments, out-of-range parameters): throw standard exceptions (`ArgumentNullException`, `ArgumentOutOfRangeException`, `InvalidOperationException`).
- Never swallow exceptions with empty `catch { }` blocks.

### Structured Logging
- Use `ILogger<T>` with **compile-time source-generated logging** (`[LoggerMessage]`) to avoid string allocations and boxing on hot paths.
- Never use `Console.WriteLine` or `Debug.WriteLine` in production code.

### Resource Management
- Every type owning native handles, audio streams, event subscriptions, or `CancellationTokenSource` must implement `IDisposable` or `IAsyncDisposable`, detach event handlers on cleanup, and tolerate repeated `Dispose()` calls safely.
