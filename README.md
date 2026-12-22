# MoeMate

An open-source desktop companion engine for user-owned VRM and 2D characters. Built with Unity 6, with a platform-independent C# core and optional rendering adapters.

[简体中文](README.zh-CN.md) · [User guide](Docs/UserGuide.md) · [Development](Docs/Development.md) · [Architecture](Docs/Architecture.md)

<img src="Docs/Images/Characters.png" width="210" alt="Original VRM and 2D characters running together in MoeMate">

## Download for Mac — v0.1.0 preview

[Download macOS Universal DMG](https://github.com/agioracle/MoeMate/releases/download/v0.1.0/MoeMate-v0.1.0-macOS-universal.dmg) · [Release notes](https://github.com/agioracle/MoeMate/releases/tag/v0.1.0) · [SHA-256 checksums](https://github.com/agioracle/MoeMate/releases/download/v0.1.0/SHA256SUMS)

Requires **macOS 12 or later**, on Apple Silicon or Intel. System-audio capture requires macOS 14.2 or later. The packaged app includes its Node.js, Letta and Git runtimes; Unity and developer tools are not required to run it.

**Unnotarized preview:** v0.1.0 uses an ad-hoc signature. It is not signed with an Apple Developer ID and has not been notarized by Apple. The tested package did not pass Gatekeeper distribution checks, so macOS may block it from opening. See the release notes for the signing status and validation limits.

1. Download and open the DMG.
2. Drag **MoeMate.app** to the **Applications** shortcut in the disk image.
3. Eject the disk image, then open MoeMate from Applications. The preview limitations above still apply.

## Features

- VRM 0.x / 1.0 import, visual character library, generated portraits, safe character switching, and independent sessions.
- Pointer tracking, dragging, transparent desktop windows, click-through, window seating and full-body prone animation, edge hiding, and recall on macOS.
- Procedural behavior, VRMA motion pools, expressions, hand interactions, food, toys, accessories, clothing, and material adjustments.
- Local or cloud chat through compatible services, queued speech, interruption, and lip synchronization. Connections are opt-in.
- System-audio dance triggering, local dance media, multi-character ensembles, and coordination between desktop windows.
- Multiple alarms and timers, character messages, voice rules, themes, and a unified radial interface.
- Redistributable original samples and an offline content-pack authoring workflow.

## Run from source

Requirements: Unity **6000.3.29f1**, Python **3.10+**, and macOS with Xcode Command Line Tools for the native desktop bridge. Install the matching Mac Build Support module. System-audio capture requires macOS 14.2+; other platforms expose a smaller capability set.

```sh
git clone https://github.com/agioracle/MoeMate.git
cd MoeMate
bash Tools/native.sh
unity projects open "$PWD"
```

Open `Assets/Scenes/MoeMateDesktop.unity`. The original **Orbit** VRM and **Puff** 2D sample are included. To build a standalone application, close the Editor for this project and run `bash Tools/rebuild.sh`. The output is `Builds/MoeMate.app`. Without Unity CLI, open the project through Unity Hub and use the same scene and Build Settings.

Right-click the character to open the radial menu. Choose **Character** to import a model. Hover near the bottom of the character window for chat, food, play, dance, and timer shortcuts. See the [first-use guide](Docs/GettingStarted.md).

On macOS, humanoid characters can use **Settings → Window & seat → Window pose → Lie prone on window**. Drag the character onto a window edge and release, or switch poses while attached. The dedicated animation lays the body prone across the window top in a three-quarter view, with the chest supported, head upright, knees bent and a breathing loop. It shares the seating snap and follow behavior; dragging releases the pose. The choice is saved with window settings.

## Modules

| Package | Responsibility |
|---|---|
| `com.moemate.core` | Engine contracts, character state, behavior, reminders and timing; no Unity dependency |
| `com.moemate.application` | Host lifecycle and platform-service contracts |
| `com.moemate.storage` | Portable storage and content interfaces |
| `com.moemate.motion` | VRMA parsing and motion data |
| `com.moemate.unityhost` | Unity provider registration and raster rendering |
| `com.moemate.vrm` | UniVRM-backed humanoid rendering and interaction |
| `com.moemate.flat` | Original lightweight 2D renderer and Puff sample |
| `com.moemate.model3` | Optional Model3/Cubism backend boundary |

Export packages with `python3 Tools/upm.py`. The [minimal host](Samples/Minimal/README.md) demonstrates integration without the desktop shell. Cubism Core and proprietary SDKs/models are **not included**; a licensed backend is required for Cubism rendering.

## Repository

`Assets/MoeMate` contains the Unity shell, editor tools, and regression tests. `Packages` contains reusable engine modules. `Native/macOS` contains the native bridge. `Samples` contains original content and a minimal host. `Tools` contains build, authoring, and verification commands. `Docs` contains maintained product and development documentation. Generated builds, local evidence, logs, caches, credentials, and personal character libraries are excluded from source control.

## Verify

```sh
bash Tools/check-portable.sh
python3 Tools/check-distribution.py
bash Tools/check-native.sh
```

Unity and desktop validation are described in [Build and test](Docs/BuildAndTest.md). Long-duration and performance tests are not part of the default validation. Builds are local previews until the external checks in [Release](Docs/Release.md) are complete; Windows hardware, real AI services, physical audio-device loss, authorized Cubism runtimes, and Apple signing are not implied by local build success.

## License and contributions

MoeMate-owned code and original samples are [MIT licensed](LICENSE). Independently sourced dependencies retain their own notices and licenses; see [Third-party inventory](Docs/ThirdParty.md). Imported user content retains its owner's rights and is never automatically redistributed. See [Contributing](CONTRIBUTING.md) and [Security](SECURITY.md).

Human VRM companions include ten procedural idle poses. Optional per-character hover head pats and hand reaching are available in Settings; Character → Manage library → Model adaptation explains the loaded model’s capabilities. Heart, star and music-note feedback uses the existing effects setting. See [interaction contracts](Docs/Adapters.md) and the [user guide](Docs/UserGuide.md).

macOS builds bundle Letta, Node.js and Git. First use requires no installation or download of these dependencies, npm or Xcode Command Line Tools. Users provide their model service. Bidirectional persona sync, agent setup, recovery and verification boundaries are documented in [Letta integration](Docs/Letta.md) (Chinese).
