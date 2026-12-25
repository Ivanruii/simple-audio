# Changelog

All notable changes to SimpleAudio are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.10](https://github.com/Ivanruii/simple-audio/compare/v0.1.9...v0.1.10) (2026-12-25)


### Bug Fixes

* **audio:** track per-target Equalizer APO rules and config write permissions ([ac8c96a](https://github.com/Ivanruii/simple-audio/commit/ac8c96ac35c57176582af24eb0cc92408d904398))

## [0.1.9](https://github.com/Ivanruii/simple-audio/compare/v0.1.8...v0.1.9) (2026-12-24)


### Features

* **app:** add dynamic tooltips for mixer mute and solo buttons ([#19](https://github.com/Ivanruii/simple-audio/issues/19)) ([769a2cc](https://github.com/Ivanruii/simple-audio/commit/769a2ccee95afeca38ed0744143be23db853137b))


### Bug Fixes

* **ci:** pass --repo to gh pr merge in release-please workflow ([#21](https://github.com/Ivanruii/simple-audio/issues/21)) ([325ffed](https://github.com/Ivanruii/simple-audio/commit/325ffed139727768e1b9943a4317634392e4e5b4))

## [0.1.8](https://github.com/Ivanruii/simple-audio/compare/v0.1.7...v0.1.8) (2026-12-24)


### Features

* **audio:** add +12 dB gain boost with soft limiter, APO adapter, and mixer UI ([#16](https://github.com/Ivanruii/simple-audio/issues/16)) ([16c15d2](https://github.com/Ivanruii/simple-audio/commit/16c15d2f4bc977793cf8bb3c49f4477226b778a9))

## [0.1.7](https://github.com/Ivanruii/simple-audio/compare/v0.1.6...v0.1.7) (2026-12-24)


### Features

* **app:** add in-app updates via Velopack and sidebar update alert ([#13](https://github.com/Ivanruii/simple-audio/issues/13)) ([e640081](https://github.com/Ivanruii/simple-audio/commit/e6400819940c2906f771fc71ce75945206741f37))

## [0.1.6](https://github.com/Ivanruii/simple-audio/compare/v0.1.5...v0.1.6) (2026-12-24)


### Features

* **app:** add advanced vertical console mixer mode ([#11](https://github.com/Ivanruii/simple-audio/issues/11)) ([c0d4124](https://github.com/Ivanruii/simple-audio/commit/c0d41240029a7c16b0184073ce403b5d859d6094))

## [0.1.5](https://github.com/Ivanruii/simple-audio/compare/v0.1.4...v0.1.5) (2026-12-24)


### Features

* **app:** split mixer sources into inputs and applications sections ([486f979](https://github.com/Ivanruii/simple-audio/commit/486f9796a31524e35f5f14c7fc1a189a0459b64f))

## [0.1.4](https://github.com/Ivanruii/simple-audio/compare/v0.1.3...v0.1.4) (2026-12-24)


### Bug Fixes

* **app:** enable MSIX tooling so unpackaged publish includes the app PRI ([f785ffb](https://github.com/Ivanruii/simple-audio/commit/f785ffbc8450c9a283f392819904ddf59d8083c1))

## [0.1.3] - 2026-12-24 (patch)

- Log detailed exception message, HResult, and inner exceptions on XAML load failures

## [0.1.2] - 2026-12-24 (patch)

- Fix WinUI 3 Program.cs entry point lambda discard for Release builds

## [0.1.1] - 2026-12-24 (patch)

- Add Changesets-style automatic versioning, push/merge Git hooks, and chained Velopack releases

## [0.1.0] - 2026-12-24 (initial)

- Initial Windows 11 native WinUI 3 audio manager with direct `A1`/`A2`/`B1` routing, real WASAPI/CoreAudio device and session control, Windows 11 per-app routing and process loopback mirroring, customizable profile icons, and Velopack packaging.
