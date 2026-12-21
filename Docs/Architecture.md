# Architecture

## Layers

```mermaid
flowchart TD
    Shell[Unity desktop application] --> Host[Application and platform contracts]
    Shell --> Render[Unity adapter registry]
    Host --> Core[Portable core]
    Host --> Storage[Portable storage]
    Render --> Core
    Render --> VRM[Optional VRM renderer]
    Render --> Flat[Optional 2D renderer]
    Render --> Model3[Optional Model3 backend bridge]
    Shell --> Native[macOS native window and panels]
```

The core has no Unity dependency. It owns data contracts, character state, timing, reminders, capability descriptions and behavior decisions. Rendering adapters own their resources and report unsupported capabilities explicitly. Application services isolate platform-specific work from portable consumers. The desktop shell composes these parts and owns settings, UI navigation and user interactions.

## Source layout

| Directory | Contents |
|---|---|
| Assets/MoeMate/Desktop/Characters | Character sessions, ensembles, portraits, wardrobe, props and model review |
| Assets/MoeMate/Desktop/Conversation | Requests, deadlines, delivery, transport and speech queue |
| Assets/MoeMate/Desktop/Content | Pack validation, catalog transactions, bindings and installation |
| Assets/MoeMate/Desktop/Platform | Native bridge and Windows platform implementation |
| Assets/MoeMate/Desktop/Services | Configuration, audio, reminders, presentation and shared shell services |
| Assets/MoeMate/Desktop/Diagnostics | Explicitly invoked standalone regression scenarios |
| Assets/MoeMate/Editor | Build configuration and platform editor support |
| Assets/MoeMate/Tests, PlayTests | Maintained EditMode and PlayMode tests |
| Native/macOS | Cocoa desktop bridge, audio capture, panels and native regression fixtures |
| Packages/com.moemate.* | Eight independently exportable modules |

The desktop entry is an explicit Companion component on the scene camera; startup does not depend on a scene filename. Unity asset moves preserve metadata GUIDs. Public package names, namespaces, serialized preference keys, and native ABI names are compatibility boundaries and are not renamed for cosmetic consistency.

## Ownership and failure handling

An avatar slot loads a candidate while the current session remains active. Validation and synchronous commit occur before ownership transfer. A rejected candidate is disposed; the old session remains available. A committed replacement releases the old session. Temporary imports, textures, clips, cancellation sources and native jobs must have explicit owners.

Conversation requests are scoped to the current character and request generation. Stopping, clearing or switching invalidates late results. Speech playback owns temporary clips and queue state. Service credentials are scoped to their service and retained in memory rather than copied into content packs.

Content installation validates bounded data and manifests, stages transactions, then updates catalog state atomically. Pack permissions describe data capabilities; content packages do not execute arbitrary imported scripts. User model paths remain outside the distributed engine.

## Optional modules

A backend registers through the Unity provider registry or is supplied explicitly to the portable host. Removing optional formats must not introduce references from core to their SDK. Module exports validate the dependency graph and license files. Model3 describes resource loading and backend registration; an unavailable licensed SDK results in explicit unavailability rather than a fabricated rendering success.

See [adapter contracts](Adapters.md), [development](Development.md), and [platform support](Platforms.md).
