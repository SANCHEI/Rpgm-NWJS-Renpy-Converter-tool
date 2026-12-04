# itch.io Upload Checklist - v2.5.8

## GitHub release build (done, 2026-12-04)

- Tag `v2.5.8` built by the `Build Windows Release` workflow (run 47375091713, success).
- Release: https://github.com/SANCHEI/Rpgm-NWJS-Renpy-Converter-tool/releases/tag/v2.5.8
- Assets: `GameAssetTool-v2.5.8.exe`, `SHA256.txt`, `GameAssetTool-tools-experimental-v2.5.0.zip`.
- SHA-256 (GitHub release build): `0707F158DD08FA4363E2EA85F0D5484BD7045B382708A8A0E75D2B693974EBD0`

## Local build for the itch upload (done, 2026-12-04)

- `powershell -ExecutionPolicy Bypass -File build_release.ps1` — release checks passed.
- Output: `release/GameAssetTool-v2.5.8.exe` (17.7 MB).
- SHA-256 (this local build): `95DC395070A525EEB26AEC6FE4FC0B5DCC2D0A129A0DBF3DDEF80F19ADA21990`
- Builds are not bit-reproducible: re-check the local hash immediately before uploading.

## Upload (manual: needs your itch.io login, cannot be automated without an API key)

Automation option: with `BUTLER_API_KEY` set, `butler push release/GameAssetTool-v2.5.8.exe <itch-user>/<project>:win-x64 --userversion 2.5.8` replaces the manual upload step (install butler once: https://itch.io/docs/butler/).

- File: `release/GameAssetTool-v2.5.8.exe` (ready)
- Display name: `Game Asset Tool v2.5.8 - Windows x64`
- Platform: Windows
- Architecture: x64
- SHA-256 (this local build): `95DC395070A525EEB26AEC6FE4FC0B5DCC2D0A129A0DBF3DDEF80F19ADA21990`
- SHA-256 (GitHub release build): `0707F158DD08FA4363E2EA85F0D5484BD7045B382708A8A0E75D2B693974EBD0`

## Patch Log (suggested devlog text)

### New: GPU texture decoder
- Recovered `.dds`, `.ktx`, `.ktx2`, `.pvr`, `.pkm` and `.astc` containers now convert to viewable PNG files right after recovery (DDS uncompressed/DXT/BC1-BC7, KTX1/KTX2, PVRTC1, ETC1/ETC2, raw ASTC).
- CRN/CRND, BC6H float and PVRTC-II stay as original files with a warning instead of failing the run.

### New: Unity sprite atlases and TextAssets
- TextAssets without a usable extension are classified by content: JSON, CSV/TSV, HTML, XML, TXT or `.bytes`.
- Sprite atlases export a `<texture>.atlas.json` manifest with every sprite rect plus an annotated `<texture>.atlas.preview.png`; atlases whose sprites live in another bundle are matched too.

### New: KiriKiri TLG6 previews
- TLG6 images inside XP3 archives now get real adjacent `.png` previews (grayscale, BGR and BGRA streams) instead of a note.

### GameMaker external texture pages
- Loose numbered/extensionless pages that are actually QOI/BZ2QOI containers are sniffed and converted to PNG; valid PNGs hidden behind wrong extensions are recovered.

### Development infrastructure
- GitHub CI now runs the Python engine-script tests and the C# unit-test suite (141 tests) on every pull request.

## Page Update

- Use `itch/itch_description.md` or `itch/itch_description.html` for the release description (features and SHA-256 section updated for v2.5.8).
- Keep the existing logo, background, banner and demo video unless updating screenshots.
- Upload `release/GameAssetTool-v2.5.8.exe` as the current Windows build.
- Keep the changelog link pointing at the GitHub CHANGELOG (2.5.8 entry dated 2026-12-04).
