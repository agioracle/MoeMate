# Contributing

Use Unity 6000.3.29f1 and keep platform-independent packages free of Unity and platform SDK dependencies. Public package IDs and engine contracts are compatibility boundaries. Submit focused changes with the problem, resulting behavior, and actual validation coverage.

Keep C# filenames aligned with their primary types. Put desktop code under the matching Characters, Conversation, Content, Platform or Services directory. Put reusable engine functionality in an existing package or a separately versioned module. Preserve Unity metadata GUIDs when moving assets. Temporary diagnostics and local capture output belong outside committed content; maintained regression tests belong in test or Diagnostics directories.

Only contribute work you own or may redistribute under its actual license. Include source attribution and license files for independently sourced dependencies. Do not contribute private SDKs, extracted application assets, third-party models, personal preferences, service credentials or machine-specific paths. Imports and numerical configuration compatibility do not confer rights to external content.

Run the portable and distribution checks. For Unity changes, run affected EditMode/PlayMode tests and the matching standalone build. Changes to platform windows, input or audio need actual platform checks. State unavailable environments clearly. Do not claim simulated services, cross-builds or temporary virtual endpoints as real-service or physical-device acceptance.

See [Development](Docs/Development.md), [Build and test](Docs/BuildAndTest.md), and [Release](Docs/Release.md). Reports and pull requests should distinguish completed checks, known failures and deferred external acceptance.
