# itch.io Upload Checklist - v2.5.3

## Upload (manual: needs your itch.io login, cannot be automated without an API key)

- File: `release/GameAssetTool-v2.5.3.exe` (16.8 MB)
- Display name: `Game Asset Tool v2.5.3 - Windows x64`
- Platform: Windows
- Architecture: x64
- SHA-256: `b91c6575eb9a9b770955ed462caae50e02f4b43f515b5b90758d65840395a911`

## Patch Log (suggested devlog text)

- Faster engine detection and dry-run scans: a single-pass directory snapshot replaces dozens of repeated folder walks.
- New Lite build option for slow connections (GitHub releases only): the portable Python runtime downloads once on first use.
- Native offline extractors with Python fallback: KiriKiri XP3 (TLG5 previews), GameMaker data.win (FIOQ textures), Ren'Py RPA (all official versions plus ALT-1.0).
- New Data ARC engine: native offline extraction for Raylib-style .arc containers.
- New HSP engine: Hot Soup Processor DPM2 detection with content manifests and loose-file collection.
- No more startup hangs outside game folders.
- RPG Maker decryption writes correct PNG/JPG extensions, validates keys and optionally saves JPG copies.
- Faster signature recovery and smaller downloads.

## Page Update

- Use `itch/itch_description.md` or `itch/itch_description.html` for the release description.
- Keep the existing logo, background, banner and demo video unless updating screenshots.
- Upload `release/GameAssetTool-v2.5.3.exe` as the current Windows build.
