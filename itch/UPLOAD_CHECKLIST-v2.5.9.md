# itch.io Upload Checklist - v2.5.9

## GitHub release build (done, 2026-12-04)

- Tag `v2.5.9` built by the `Build Windows Release` workflow (success).
- Release: https://github.com/SANCHEI/Rpgm-NWJS-Renpy-Converter-tool/releases/tag/v2.5.9
- Assets: `GameAssetTool-v2.5.9.exe`, `SHA256.txt`, `GameAssetTool-tools-experimental-v2.5.0.zip`.
- SHA-256 (GitHub release build): `520A76F2A3390476569239E2E40BFC15818E7EE390EED2890326A27769AC6F21`

## Local build for the itch upload (done, 2026-12-04)

- `powershell -ExecutionPolicy Bypass -File build_release.ps1` — release checks passed.
- Output: `release/GameAssetTool-v2.5.9.exe` (17.8 MB).
- SHA-256 (this local build): `C4DCBEA3452C0295B4C37BCB627FDB2732E94E063B61BF97680DF132326A8BC7`
- Builds are not bit-reproducible: re-check the local hash immediately before uploading.

## Upload (manual: needs your itch.io login, cannot be automated without an API key)

Automation option: with `BUTLER_API_KEY` set, `butler push release/GameAssetTool-v2.5.9.exe <itch-user>/<project>:win-x64 --userversion 2.5.9` replaces the manual upload step (install butler once: https://itch.io/docs/butler/).

- File: `release/GameAssetTool-v2.5.9.exe` (ready)
- Display name: `Game Asset Tool v2.5.9 - Windows x64`
- Platform: Windows
- Architecture: x64
- SHA-256 (this local build): `C4DCBEA3452C0295B4C37BCB627FDB2732E94E063B61BF97680DF132326A8BC7`
- SHA-256 (GitHub release build): `520A76F2A3390476569239E2E40BFC15818E7EE390EED2890326A27769AC6F21`

## Patch Log (suggested devlog text)

### New: Unreal IoStore (.utoc/.ucas) recovery
- UE5 IoStore containers now extract per-package payloads with a manifest, honoring directory-index names, all compression methods (Store, Zlib, Gzip, Oodle, Zstd, LZ4, Brotli) and AES keys.
- TOC v10 (AES-CTR), partitioned containers and non-package chunks stay reported-and-skipped.

### New: BC6H HDR texture previews
- Recovered BC6H float textures (DDS/KTX/PVR) decode to tone-mapped PNG previews with the raw block data kept alongside.

### New: protected ZIP password recovery
- Traditional ZipCrypto entries in the native extraction path are recovered when a matching password is found in the game folder's config files.

### GameMaker external textures by reference
- `data.win` TPAG/TXTR chunks are parsed and external texture pages resolve by reference instead of discovery order.

### More
- KiriKiri TLG6 previews now also decode the gamma, modified-LZSS and raw entropy streams.
- Unity cross-bundle sprite matching is refined with the addressables catalog.

## Page Update

- Use `itch/itch_description.md` or `itch/itch_description.html` for the release description (SHA-256 section updated for v2.5.9).
- Upload `release/GameAssetTool-v2.5.9.exe` as the current Windows build.
- Keep the changelog link pointing at the GitHub CHANGELOG (2.5.9 entry dated 2026-12-04).
