# Graph Report - rpgm-nwjs-renpy-converter-tool  (2026-12-05)

## Corpus Check
- 149 files · ~165,656 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 12 file(s) not represented in the graph (top: (none) 4, .bat 3, .exe 2)

## Summary
- 3103 nodes · 8454 edges · 121 communities (76 shown, 45 thin omitted)
- Extraction: 95% EXTRACTED · 5% INFERRED · 0% AMBIGUOUS · INFERRED: 433 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `50da285e`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- system
- ReleaseInspector
- ZipPasswordRecoveryTests
- OperationResult
- PortableRuntime
- extract_unity.py
- ExtractionOrchestrator
- convert_gpu_textures.py
- GalleryIndexerTests
- ApkDiagnosticBuilder
- List
- unity_text_lab.py
- ExtractionProfile
- RpgmvpConverterForm
- Parser
- extract_iostore.py
- NativeVirtualGalleryDemoForm
- IEnumerable
- GameMakerExtractor
- JavaSvgPreviewRenderer
- GameEngine
- IFileDialog
- test_gpu_textures.py
- test_tlg6.py
- TestMethod
- test_engine_scripts.py
- EngineDetector
- extract_gamemaker.py
- struct
- GodotExtractor
- Changelog
- CryptoServiceTests
- SignatureAssetExtractor
- Game Asset Tool
- GalleryFile
- extract_godot.py
- DirectoryWalkerTests
- Dictionary
- extract_xp3.py
- ExtractionPathUtils.GetSafeOutputPath
- FlashSwfExtractor
- ConversionRun
- DirectorySnapshot
- KirikiriXp3Extractor
- extract_spite.py
- os
- PreflightInfo
- AssetCollectors
- ExtractionReportBuilder
- GalleryManifestFile
- SpriteSheetPreviewForm
- UnityDecensorInstaller
- Bitmap
- UnityDecensorDialog
- steps
- test_gamemaker_layouts.py
- AssetCollectors.InputDirectory
- steps
- ArcExtractor
- sys
- LegacyRpgMakerExtractor
- pyuepak_oodle_local.py
- ExtractionRunContext
- HspDpmExtractor
- UnityDecensorEnvironment
- RpgmvpConverterForm.FormatBytes
- BepInExLaunchResult
- AndroidApkExtractorService
- ReadableButton
- Func
- BepInExPackage
- extract_unreal.py
- IAssetExtractor
- Stream
- itch.io Upload Checklist - v2.5.8
- itch.io Upload Checklist - v2.5.9
- NativeVirtualGalleryDemoForm.TryCreateShellThumbnail
- FileKind
- UnityExtractionConfig
- HealthCheckRunner
- SkippedDiagnosticsBuilder
- DirectorySnapshotFile
- GodotExtractionResult
- CancellationToken
- Game Asset Tool
- ApkExtractionResult
- HiddenMediaExtensions.NormalizeRelativePath
- PngEncoder
- Program
- Game Asset Tool v2.4.6 UI Preview
- itch.io Upload Checklist - v2.5.4
- DryScanCache
- ArchiveSafetyPolicy.ValidateZipArchive
- UnityDoorstopDiagnostic
- ExtractionReportBuilder.BuildFileExtensionSummary
- ExtractionReportSnapshot
- itch.io Upload Checklist - v2.4.3
- UnityDecensorManifest
- itch.io Upload Checklist - v2.5.3
- REAL_GAME_SMOKE_RESULTS.md
- RELEASE_CHECKLIST.md
- FindEndHandler
- THIRD_PARTY_NOTICES.md
- tools/README.md
- game-asset-tool-oozextract

## God Nodes (most connected - your core abstractions)
1. `RpgmvpConverterForm` - 335 edges
2. `NativeVirtualGalleryDemoForm` - 118 edges
3. `RpgmvpConverterWinForms` - 83 edges
4. `GalleryFile` - 65 edges
5. `GameEngine` - 61 edges
6. `SignatureAssetExtractor` - 48 edges
7. `EngineDetector` - 47 edges
8. `GodotExtractor` - 47 edges
9. `ExtractionReportBuilder` - 47 edges
10. `GalleryIndexerTests` - 47 edges

## Surprising Connections (you probably didn't know these)
- `2.3.1 - 2026-06-04` --references--> `ExtractionReportBuilder`  [INFERRED]
  CHANGELOG.md → source/Reporting/ExtractionReportBuilder.cs
- `2.0.0 - 2026-06-01` --references--> `IAssetExtractor`  [INFERRED]
  CHANGELOG.md → source/Extractors/IAssetExtractor.cs
- `2.4.0 - 2026-06-18` --references--> `MediaTypeRegistry`  [INFERRED]
  CHANGELOG.md → source/Extractors/MediaTypeRegistry.cs
- `2.4.0 - 2026-06-18` --references--> `ReleaseInspector`  [INFERRED]
  CHANGELOG.md → tests/ReleaseInspector.cs
- `2.4.4 - 2026-07-02` --references--> `ExtractionProfileResolver`  [INFERRED]
  CHANGELOG.md → source/Application/Controllers/ExtractionProfileResolver.cs

## Import Cycles
- None detected.

## Communities (121 total, 45 thin omitted)

### Community 0 - "system"
Cohesion: 0.07
Nodes (6): RpgmvpConverterWinForms.Tests, Microsoft.VisualStudio.TestTools.UnitTesting, BsaExtractor, GameAssetTool.ApplicationUi, RpgmvpConverterWinForms, TestRunner

### Community 1 - "ReleaseInspector"
Cohesion: 0.07
Nodes (10): RealGameSmoke, SmokeResult, Bytes, Errors, Extracted, OutputDir, Renamed, Skipped (+2 more)

### Community 2 - "ZipPasswordRecoveryTests"
Cohesion: 0.07
Nodes (12): ZipPasswordRecovery, RawZipEntry, Assert, AssertFailedException, ExpectedExceptionAttribute, ExceptionType, TestClassAttribute, TestCleanupAttribute (+4 more)

### Community 3 - "OperationResult"
Cohesion: 0.07
Nodes (15): NwjsCopyStats, Bytes, Extracted, Renamed, Skipped, OperationResult, Bytes, Duration (+7 more)

### Community 4 - "PortableRuntime"
Cohesion: 0.06
Nodes (16): GpuTextureConversionResult, HasWork, GpuTextureConverter, IUnrealPakExtractor, Name, UnrealPakExtractionResult, Bytes, Errors (+8 more)

### Community 5 - "extract_unity.py"
Cohesion: 0.07
Nodes (61): address_label_score(), annotate_atlas_preview(), archive_output_dir(), build_atlas_manifest(), build_unity_diagnostics_payload(), cache_dir(), collect_files(), collect_sprite_map() (+53 more)

### Community 7 - "convert_gpu_textures.py"
Cohesion: 0.06
Nodes (47): _bgra_to_rgba(), _block_bytes(), _blocks_needed(), _build_image(), convert_file(), _dds_dxgi_codec(), _dds_fourcc_codec(), _dds_raw_codec() (+39 more)

### Community 9 - "ApkDiagnosticBuilder"
Cohesion: 0.07
Nodes (19): DiagnosticsDialog, ResultsDialog, ApkDiagnosticBuilder, ApkEntryInfo, Length, Name, ApkDiagnosticSummary, ActionText (+11 more)

### Community 10 - "List"
Cohesion: 0.08
Nodes (13): ScanSummary, ArchiveCount, CollectionWarning, DetectionConfidence, DetectionNotes, Engine, FileCount, LargestFiles (+5 more)

### Community 11 - "unity_text_lab.py"
Cohesion: 0.10
Nodes (52): add_raw_candidate(), add_translation_candidate(), aligned4(), archive_output_dir(), build_container_paths(), cjk_count(), collect_files(), copy_direct_file() (+44 more)

### Community 12 - "ExtractionProfile"
Cohesion: 0.06
Nodes (29): 2.4.4 - 2026-07-02, ExtractionProfile, DisplayName, IsDiagnosticsOnly, IsEverything, IsImagesOnly, IsImagesText, IsImagesVideo (+21 more)

### Community 14 - "Parser"
Cohesion: 0.09
Nodes (9): PickleReader, Parser, RpaExtractionResult, Bytes, Extracted, RpaExtractor, RpaEntry, RpaIndex (+1 more)

### Community 15 - "extract_iostore.py"
Cohesion: 0.07
Nodes (26): align16(), decompress_block(), extract_container(), find_containers(), has_oodle(), IoStoreContainer, _join_index_path(), log() (+18 more)

### Community 17 - "IEnumerable"
Cohesion: 0.09
Nodes (9): ResultsGalleryForm, MediaAssetKind, Audio, Image, Other, Text, Vector, Video (+1 more)

### Community 18 - "GameMakerExtractor"
Cohesion: 0.09
Nodes (9): GameMakerExtractor, GameMakerResult, Bytes, Errors, Extracted, Renamed, Skipped, RpgmCrypt (+1 more)

### Community 20 - "JavaSvgPreviewRenderer"
Cohesion: 0.08
Nodes (14): JavaSvgPreviewRenderer, SvgPreviewCacheEntry, PreviewPath, SourceSha256, SvgPreviewResult, Bytes, Converted, Errors (+6 more)

### Community 21 - "GameEngine"
Cohesion: 0.06
Nodes (29): EngineInfo, GameEngine, AliceSact, AndroidApk, DataArc, Electron, Flash, GameMaker (+21 more)

### Community 22 - "IFileDialog"
Cohesion: 0.07
Nodes (9): FileOpenDialog, FOS, FOS_FORCEFILESYSTEM, FOS_PATHMUSTEXIST, FOS_PICKFOLDERS, IFileDialog, IShellItem, SIGDN (+1 more)

### Community 23 - "test_gpu_textures.py"
Cohesion: 0.14
Nodes (30): astc_void_extent_block(), bc1_solid_block(), bc1_two_rows(), bc6h_mode3_solid_block(), build_astc(), build_dds_dx10_bc6h(), build_dds_dxt1(), build_ktx1_dxt1() (+22 more)

### Community 24 - "test_tlg6.py"
Cohesion: 0.12
Nodes (28): assert_round_trip(), BitWriter, decode_pixels(), encode_tlg6(), expect_call_value_error(), expect_value_error(), lzss_compress(), main() (+20 more)

### Community 26 - "test_engine_scripts.py"
Cohesion: 0.11
Nodes (27): aes_cfb_decrypt(), aes_cfb_encrypt(), aes_ecb_decrypt(), _aes_transform(), _buffer(), _check(), _get_dword_property(), assert_extracted() (+19 more)

### Community 30 - "extract_gamemaker.py"
Cohesion: 0.13
Nodes (28): classify_texture_magic(), convert_referenced_page(), copy_external_images(), copy_original(), decode_bz2qoi(), decode_fioq(), external_texture_candidates(), external_texture_path() (+20 more)

### Community 31 - "struct"
Cohesion: 0.12
Nodes (22): chunk(), fioq(), png_2x2(), build_v1(), build_v2(), build_v3_dir_encrypted(), build_v3_file_encrypted(), _cfb_encrypt() (+14 more)

### Community 33 - "Changelog"
Cohesion: 0.06
Nodes (35): 1.3.4, 1.4.0 - 2026-05-30, 1.5.0 - 2026-05-30, 1.5.1 - 2026-05-30, 1.5.2 - 2026-05-30, 1.6.0 - 2026-05-30, 1.6.1 - 2026-05-30, 1.7.0 - 2026-05-30 (+27 more)

### Community 36 - "Game Asset Tool"
Cohesion: 0.06
Nodes (32): Engine Support, Included, Known Limits, Next Priorities, Archive Safety, Author, Build, Electron (+24 more)

### Community 37 - "GalleryFile"
Cohesion: 0.11
Nodes (10): GalleryFile, Extension, Height, Kind, Modified, Name, Path, Size (+2 more)

### Community 38 - "extract_godot.py"
Cohesion: 0.15
Nodes (29): add_key(), append_key(), choose_offset(), decrypt_block(), decrypt_with_candidates(), discover_keys(), extract_archive(), extract_embedded_image() (+21 more)

### Community 39 - "DirectoryWalkerTests"
Cohesion: 0.09
Nodes (7): DirectoryWalker, ScannedFileInfo, ExtensionLower, FullPath, LastWriteTicks, Length, DirectoryWalkerTests

### Community 40 - "Dictionary"
Cohesion: 0.10
Nodes (12): ElectronAsarExtractor, AsarEntry, Offset, Path, Size, Unpacked, AsarHeader, DataOffset (+4 more)

### Community 41 - "extract_xp3.py"
Cohesion: 0.15
Nodes (29): decode_tlg5(), decode_tlg6(), extract_archive(), find_archives(), lzss_decompress(), main(), normalize_name(), parse_entries() (+21 more)

### Community 42 - "ExtractionPathUtils.GetSafeOutputPath"
Cohesion: 0.12
Nodes (11): AliceSactExtractor, AldEntry, Kind, AliceSactResult, Archives, Bytes, Errors, Files (+3 more)

### Community 43 - "FlashSwfExtractor"
Cohesion: 0.12
Nodes (10): FlashSwfExtractor, DisplayName, Id, VideoFrame, Data, Number, VideoStream, Codec (+2 more)

### Community 44 - "ConversionRun"
Cohesion: 0.09
Nodes (14): ConversionRun, Completion, ErrorCount, IsPaused, OutputDir, ProcessedCount, RenamedCount, RootPath (+6 more)

### Community 45 - "DirectorySnapshot"
Cohesion: 0.11
Nodes (7): DirectorySnapshot, Count, Files, Fingerprint, NewestTicks, RootPath, TotalBytes

### Community 46 - "KirikiriXp3Extractor"
Cohesion: 0.16
Nodes (9): CompressionHelper, KirikiriXp3Extractor, Xp3Entry, Xp3Segment, Xp3ExtractionResult, Bytes, Errors, Extracted (+1 more)

### Community 47 - "extract_spite.py"
Cohesion: 0.15
Nodes (23): append_manifest(), choose_destination(), decrypt_header(), derive_cipher(), detect_extension(), extract_archive(), extract_external(), extract_resource_routes() (+15 more)

### Community 48 - "os"
Cohesion: 0.22
Nodes (21): _aes_ecb_encrypt(), build_container(), _build_directory_index(), case_a_zlib(), case_b_zstd(), case_c_store(), case_d_aes(), case_e_aes_no_key() (+13 more)

### Community 49 - "PreflightInfo"
Cohesion: 0.07
Nodes (27): PreflightBuilder, PreflightInfo, ArchiveCount, CollectionWarning, DetectionConfidence, DetectionNotes, DiagnosticsOnly, EngineName (+19 more)

### Community 50 - "AssetCollectors"
Cohesion: 0.16
Nodes (6): AssetCollectors, CollectorResult, Bytes, Extracted, Renamed, Skipped

### Community 52 - "GalleryManifestFile"
Cohesion: 0.11
Nodes (16): GalleryScanResult, GalleryManifest, Files, ModelFiles, Root, SkippedCount, SkippedExtensions, GalleryManifestFile (+8 more)

### Community 57 - "steps"
Cohesion: 0.09
Nodes (21): runs-on, steps, GH_TOKEN, jobs, build, name, on, push (+13 more)

### Community 58 - "test_gamemaker_layouts.py"
Cohesion: 0.22
Nodes (17): assert_embedded_png_pixels(), assert_pixels(), build_external_layout_game(), build_tpag_game(), bz2_compress(), bz2qoi(), fioq(), main() (+9 more)

### Community 59 - "AssetCollectors.InputDirectory"
Cohesion: 0.17
Nodes (8): SpakDatExtractor, DisplayName, Entry, Flags, Name, Offset, Size, Id

### Community 60 - "steps"
Cohesion: 0.11
Nodes (20): runs-on, steps, jobs, build, python-tests, name, on, pull_request (+12 more)

### Community 61 - "ArcExtractor"
Cohesion: 0.20
Nodes (8): ArcExtractionResult, Bytes, Errors, Extracted, Renamed, Skipped, ArcExtractor, ArcRecord

### Community 62 - "sys"
Cohesion: 0.14
Nodes (9): main(), replace_once(), function_sources(), main(), build(), entry(), le24(), pad256() (+1 more)

### Community 63 - "LegacyRpgMakerExtractor"
Cohesion: 0.21
Nodes (6): LegacyRpgMakerExtractor, ArchiveEntry, Key, Name, Offset, Size

### Community 64 - "pyuepak_oodle_local.py"
Cohesion: 0.17
Nodes (6): _candidates(), _load(), LocalOodle, OfflineOodle, OodleUnavailable, OpenSourceOodle

### Community 65 - "ExtractionRunContext"
Cohesion: 0.13
Nodes (5): ExtractionRunContext, IsCancellationRequested, OperationName, StartedUtc, Token

### Community 66 - "HspDpmExtractor"
Cohesion: 0.18
Nodes (7): DpmManifestResult, Archives, Bytes, Errors, Files, HspDpmExtractor, DpmEntry

### Community 67 - "UnityDecensorEnvironment"
Cohesion: 0.12
Nodes (12): UnityDecensorEnvironment, Architecture, DisplayName, ExistingBepInEx, GameExecutable, GameRoot, Runtime, SwDecensorVariant (+4 more)

### Community 68 - "RpgmvpConverterForm.FormatBytes"
Cohesion: 0.16
Nodes (6): ExtractionProgressEvent, Bytes, CreatedUtc, Operation, Processed, Total

### Community 69 - "BepInExLaunchResult"
Cohesion: 0.12
Nodes (12): BepInExLaunchOutcome, Cancelled, LogCreated, ProcessExitedWithoutLog, TimedOut, BepInExLaunchResult, Details, LogExists (+4 more)

### Community 70 - "AndroidApkExtractorService"
Cohesion: 0.22
Nodes (6): AndroidApkExtractorService, CopyStats, Bytes, Extracted, Renamed, Skipped

### Community 71 - "ReadableButton"
Cohesion: 0.14
Nodes (6): ReadableButton, ActiveBackColor, ActiveForeColor, BorderColor, DisabledBackColor, DisabledForeColor

### Community 73 - "BepInExPackage"
Cohesion: 0.18
Nodes (8): BepInExPackage, Architecture, ArtifactId, Channel, DisplayName, Runtime, Url, Version

### Community 74 - "extract_unreal.py"
Cohesion: 0.31
Nodes (10): append_key(), discover_keys(), extract_archive(), find_files(), main(), normalize_key(), normalize_name(), open_archive() (+2 more)

### Community 75 - "IAssetExtractor"
Cohesion: 0.18
Nodes (9): 2.0.0 - 2026-06-01, AssetExtractorRegistry, All, IAssetExtractor, DisplayName, Id, LegacyRpgMakerExtractorAdapter, DisplayName (+1 more)

### Community 77 - "itch.io Upload Checklist - v2.5.8"
Cohesion: 0.17
Nodes (11): Development infrastructure, GameMaker external texture pages, GitHub release build (done, 2026-12-04), itch.io Upload Checklist - v2.5.8, Local build for the itch upload (done, 2026-12-04), New: GPU texture decoder, New: KiriKiri TLG6 previews, New: Unity sprite atlases and TextAssets (+3 more)

### Community 78 - "itch.io Upload Checklist - v2.5.9"
Cohesion: 0.17
Nodes (11): GameMaker external textures by reference, GitHub release build (done, 2026-12-04), itch.io Upload Checklist - v2.5.9, Local build for the itch upload (done, 2026-12-04), More, New: BC6H HDR texture previews, New: protected ZIP password recovery, New: Unreal IoStore (.utoc/.ucas) recovery (+3 more)

### Community 79 - "NativeVirtualGalleryDemoForm.TryCreateShellThumbnail"
Cohesion: 0.24
Nodes (5): IShellItemImageFactory, SIIGBF, SIIGBF_BIGGERSIZEOK, SIIGBF_RESIZETOFIT, SIZE

### Community 80 - "FileKind"
Cohesion: 0.18
Nodes (6): FileKind, Audio, Image, Other, Vector, Video

### Community 81 - "UnityExtractionConfig"
Cohesion: 0.24
Nodes (7): UnityExtractionConfig, ArchiveWorkers, IncludeBundles, MaxWarnings, Mode, PngCompressionLevel, SaveWorkers

### Community 85 - "DirectorySnapshotFile"
Cohesion: 0.25
Nodes (6): DirectorySnapshotFile, ExtensionLower, FullPath, IsTopLevel, LastWriteTicks, Length

### Community 86 - "GodotExtractionResult"
Cohesion: 0.22
Nodes (8): GodotExtractionResult, Bytes, DiagnosticLine, Errors, Extracted, PreviewCount, Renamed, Skipped

### Community 89 - "Game Asset Tool"
Cohesion: 0.25
Nodes (7): Game Asset Tool, Main Features, Notes And Limits, Support Development, Supported Engines And Formats, Transparency, Unity Decensor Assistant

### Community 90 - "ApkExtractionResult"
Cohesion: 0.25
Nodes (7): ApkExtractionResult, Bytes, Duration, Errors, Extracted, Renamed, Skipped

### Community 93 - "Program"
Cohesion: 0.36
Nodes (5): Program, BsaFileEntry, Hash, Offset, Size

### Community 94 - "Game Asset Tool v2.4.6 UI Preview"
Cohesion: 0.29
Nodes (6): Contextual Settings, Expanded Log, Game Asset Tool v2.4.6 UI Preview, Main Window, Results Dialog, Warning Panel Example

### Community 95 - "itch.io Upload Checklist - v2.5.4"
Cohesion: 0.29
Nodes (6): Faster, itch.io Upload Checklist - v2.5.4, New: native Godot engine, Page Update, Patch Log (suggested devlog text), Upload (manual: needs your itch.io login, cannot be automated without an API key)

### Community 98 - "UnityDoorstopDiagnostic"
Cohesion: 0.29
Nodes (7): UnityDoorstopDiagnostic, BepInExLogExists, Details, InstalledPackage, LauncherLoadsWinHttp, LikelyDoorstopConflict, ProxyName

### Community 99 - "ExtractionReportBuilder.BuildFileExtensionSummary"
Cohesion: 0.33
Nodes (4): ExtensionGroup, Bytes, Count, Extension

### Community 101 - "ExtractionReportSnapshot"
Cohesion: 0.40
Nodes (4): 2.4.0 - 2026-06-18, ExtractionReportSnapshot, Files, OutputDir

### Community 102 - "itch.io Upload Checklist - v2.4.3"
Cohesion: 0.33
Nodes (5): itch.io Upload Checklist - v2.4.3, Manual Verification, Page Update, Patch Log, Upload

### Community 103 - "UnityDecensorManifest"
Cohesion: 0.33
Nodes (5): UnityDecensorManifest, BepInExFiles, BepInExPackage, InstalledFiles, SwDecensorVariant

### Community 104 - "itch.io Upload Checklist - v2.5.3"
Cohesion: 0.40
Nodes (4): itch.io Upload Checklist - v2.5.3, Page Update, Patch Log (suggested devlog text), Upload (manual: needs your itch.io login, cannot be automated without an API key)

## Knowledge Gaps
- **343 isolated node(s):** `FullPath`, `ExtensionLower`, `Length`, `LastWriteTicks`, `IsTopLevel` (+338 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 656 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **45 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `RpgmvpConverterForm` connect `RpgmvpConverterForm` to `system`, `OperationResult`, `PortableRuntime`, `ExtractionOrchestrator`, `ApkDiagnosticBuilder`, `List`, `ExtractionProfile`, `NativeVirtualGalleryDemoForm`, `IEnumerable`, `RpgmvpConverterForm.T`, `JavaSvgPreviewRenderer`, `GameEngine`, `RpgmvpConverterForm.DetectEngineFromSnapshot`, `RpgmvpConverterForm.StartDetectedExtractionAsync`, `CryptoServiceTests`, `Dictionary`, `FlashSwfExtractor`, `ConversionRun`, `DirectorySnapshot`, `SpriteSheetPreviewForm`, `UnityDecensorDialog`, `ExtractionRunContext`, `RpgmvpConverterForm.FormatBytes`, `BepInExLaunchResult`, `AndroidApkExtractorService`, `ReadableButton`, `DryScanCache`?**
  _High betweenness centrality (0.185) - this node is a cross-community bridge._
- **What connects `FullPath`, `ExtensionLower`, `Length` to the rest of the system?**
  _343 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `system` be split into smaller, more focused modules?**
  _Cohesion score 0.07382638342512457 - nodes in this community are weakly interconnected._
- **Why does `NativeVirtualGalleryDemoForm` connect `NativeVirtualGalleryDemoForm` to `system`, `ExtractionRunContext`, `ZipPasswordRecoveryTests`, `GalleryFile`, `Dictionary`, `ApkDiagnosticBuilder`, `List`, `NativeVirtualGalleryDemoForm.TryCreateShellThumbnail`, `FileKind`, `IEnumerable`, `GalleryManifestFile`, `SpriteSheetPreviewForm`, `IFileDialog`, `Bitmap`, `UnityDecensorDialog`, `CancellationToken`?**
  _High betweenness centrality (0.083) - this node is a cross-community bridge._
- **Should `ReleaseInspector` be split into smaller, more focused modules?**
  _Cohesion score 0.07151898734177216 - nodes in this community are weakly interconnected._
- **Why does `RpgmvpConverterWinForms` connect `system` to `GameEngine`?**
  _High betweenness centrality (0.026) - this node is a cross-community bridge._
- **Should `ZipPasswordRecoveryTests` be split into smaller, more focused modules?**
  _Cohesion score 0.07171171171171171 - nodes in this community are weakly interconnected._