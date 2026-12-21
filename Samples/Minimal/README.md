# Minimal host

This sample contains MinimalPet.cs and the original Puff file. It is copied into a fresh Unity project by `bash Tools/check-minimal.sh`, which installs only core, storage, application, flat and unityhost packages and creates the scene. Run that command from the repository root with the matching Unity editor installed.

To embed manually, copy the listed packages into Packages, place MinimalPet.cs in Assets and Puff.moe2d in Assets/StreamingAssets, create a scene with a camera, then run. No desktop shell, VRM or commercial SDK is required. See the main Docs/Architecture.md and Docs/Adapters.md for contracts.
