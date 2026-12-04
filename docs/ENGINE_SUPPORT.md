# Engine Support

## Included

| Engine | Status | Scope |
| --- | --- | --- |
| RPG Maker MV/MZ | Supported | RPGMVP and PNG_ conversion with key detection |
| RPG Maker XP/VX/VX Ace | Supported | Built-in extraction for RGSSAD, RGSS2A and RGSS3A archives |
| Ren'Py | Supported | RPA 2.0, 3.0, 3.2 and 4.0 through `unrpa==2.3.0`; loose resources without RPA archives |
| NWJS | Supported | Copies loose `www`, `package.nw` and `app.nw` files; safely unpacks ZIP-compatible `.nw` archives; renames WebM-backed `.nlch` videos to `.webm` |
| Electron | Supported | Safely unpacks standard `resources/app.asar` archives |
| Unity | Supported | Textures, videos, audio, OBJ meshes and direct media; TextAssets saved as JSON/CSV/TSV/HTML/XML/TXT/BYTES by content sniffing; sprite atlases get a `.atlas.json` manifest and an annotated `.atlas.preview.png`, including atlases whose sprites live in another bundle; optional Mono BE5, Mono BE6 and IL2CPP decensor assistant |
| Godot 3/4 | Supported | PCK versions 1, 2, 3 and compatible 4 archives, including encrypted directory/file blocks and embedded PCK |
| KiriKiri | Supported | Standard XP3 archives plus adjacent PNG previews for supported TLG5 and TLG6 images |
| WOLF RPG | Supported | Loose `Data` files and encrypted archives through embedded `UberWolfCli v0.6.3` |
| TyranoScript | Supported | Copies project files from the `data` folder |
| Java games / JAR | Supported | Images-only, cached SVG-preview and all-resource modes for ZIP-compatible `.jar` archives and loose `res` folders |
| Android APK | Recovery | Safely unpacks ZIP-compatible APK assets, reports likely inner engines, suggests and can launch the next extractor route, keeps common inner engine containers and scans embedded data for media/GPU texture containers |
| HTML games | Supported | Copies open scripts, styles and media while preserving folder structure |
| QSP | Supported | Copies `.qsp` databases and loose media without duplicating the bundled player |
| Flash SWF | Experimental | Copies original SWF files and extracts embedded JPEG, PNG, GIF and FLV video from `FWS` / `CWS` |
| Unreal | Experimental | Offline `.pak` extraction plus UE5 IoStore `.utoc`/`.ucas` raw package recovery with manifest; Zlib, Gzip, LZ4, Zstd, Brotli, AES-key lists, built-in open-source Oodle fallback and optional local official Oodle DLL workflows |
| RAGS | Experimental | Preserves `.rag` databases and carves confidently detected JPEG, PNG, GIF and OGG media |
| GameMaker | Experimental | Preserves `data.win`, collects open images and converts embedded PNG, QOI and BZ2QOI texture pages plus external texture pages stored as QOI/BZ2QOI/PNG containers with wrong or missing extensions |
| Pixel Game Maker MV | Recovery | Detects PGMMV markers, collects open resources and scans packed/encrypted data by signatures |
| SRPG Studio | Recovery | Detects `.rts`, `.dts`, `.srk` and `.srpgs`, collects open resources and scans containers by signatures |
| SPAK DAT / SPITE | Experimental | Splits SPAK `.dat`, recovers Tauri frontend media paths, decodes matching SPITE ChaCha20 payloads and preserves unresolved blocks |
| Unknown formats | Recovery | Chunk-scans files, carves embedded PNG, JPEG, GIF, OGG, WAV, WebP, WebM, MP3, TLG and GPU texture containers (decoded to PNG where supported), writes a signatures TSV manifest and skips duplicate payloads by SHA-256 |

## Known Limits

- Godot encrypted PCK extraction still requires a discoverable or manually supplied key.
- GPU texture containers decode to PNG through the built-in backend for DDS (uncompressed, DXT1/3/5, BC1-BC5, BC7 and BC6H), KTX1/KTX2, PVR3 (PVRTC1), PKM (ETC1/ETC2) and raw ASTC. BC6H previews are tone-mapped to 8-bit with the raw block data kept as a `.bc6h.bin` companion. CRN/CRND crunch payloads and PVRTC-II stay as original files, and KTX2 BasisLZ supercompression is skipped.
- ZIP-compatible archives write diagnostics for skipped, unreadable or protected entries. Traditional ZipCrypto-encrypted entries are recovered when a matching password is found in the game folder; AES-encrypted ZIP entries still require an external tool.
- APK route hints point to the best next extractor/folder after unpacking and the results dialog can launch that route. They do not guarantee that every inner engine archive is fully supported.
- Non-ZIP NWJS `.nw` package formats are reported and skipped.
- Flash LZMA-compressed `ZWS` files are reported and skipped.
- Unreal Oodle compression uses a built-in MIT-licensed `oozextract` fallback. A local official `oo2core*_win64.dll` inside the selected game or an installed Unreal Engine is preferred when available. The application does not download or redistribute the official decoder.
- Unreal IoStore recovery writes raw package payloads plus a manifest; full asset serialization, TOC v10 (AES-CTR), partitioned containers and non-package chunks (shaders, metadata) stay unextracted.
- RAGS recovery is not a complete database parser. It preserves the original `.rag` and extracts only confidently detected embedded media.
- GameMaker recovery resolves external texture pages through TPAG/TXTR chunk references inside `data.win`; entries that fail strict chunk validation fall back to magic sniffing, and pre-2022.9 filename variants are not parsed.
- SPITE ChaCha20 decoding depends on runtime resource paths recovered from the embedded Tauri frontend. Unreferenced or dynamically generated paths remain `.dat` files under `protected/`.
- The Unity decensor assistant downloads a user-selected `Latest`, `Previous` or `Fallback` BepInEx Bleeding Edge artifact only after confirmation. Installation is transactional and warns before touching games with likely custom launchers. `SW_Decensor v0.7.4.2` is embedded for offline installation, but the install button is enabled only after BepInEx creates `BepInEx/LogOutput.log`. Existing user-managed BepInEx files are not overwritten or removed. Compatibility is not guaranteed for every Unity game, particularly custom launchers with Doorstop proxy conflicts.

## Next Priorities

1. CRN/CRND crunch payload decode for the GPU formats the built-in backend skips.
2. Full Unreal asset serialization on top of the IoStore raw package recovery (TOC v10, partitioned containers).

[`UndertaleModTool`](https://github.com/UnderminersTeam/UndertaleModTool) is not limited to Undertale: its own documentation explicitly covers other GameMaker games. It remains a useful format reference for extending the focused built-in recovery path without directly integrating the GPL-3.0 editor.
