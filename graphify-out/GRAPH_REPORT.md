# Graph Report - rpgm-nwjs-renpy-converter-tool  (2026-12-10)

## Corpus Check
- 190 files · ~168,618 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 13 file(s) not represented in the graph (top: (none) 5, .bat 3, .exe 2)

## Summary
- 3345 nodes · 9131 edges · 138 communities (78 shown, 60 thin omitted)
- Extraction: 95% EXTRACTED · 5% INFERRED · 0% AMBIGUOUS · INFERRED: 478 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `1ffac114`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- system
- ReleaseInspector
- AndroidApkExtractorService.ExtractZipArchive
- PortableRuntime
- extract_unity.py
- Action
- convert_gpu_textures.py
- GalleryIndexerTests
- ApkDiagnosticBuilder
- ScanSummaryBuilder.BuildScanSummaryCore
- unity_text_lab.py
- ExtractionProfile
- Parser
- extract_iostore.py
- NativeVirtualGalleryForm
- MediaTypeRegistry
- GameMakerExtractor
- RpgmvpConverterForm
- JavaSvgPreviewRenderer
- GameEngine
- IFileDialog
- test_gpu_textures.py
- test_tlg6.py
- TestMethod
- pyuepak_aes_windows.py
- EngineDetector
- Assert.IsTrue
- extract_gamemaker.py
- struct
- GodotExtractor
- Changelog
- CryptoServiceTests
- SignatureAssetExtractor
- Game Asset Tool
- GameProbes
- extract_godot.py
- DirectoryWalkerTests
- Dictionary
- extract_xp3.py
- AliceSactExtractor
- FlashSwfExtractor
- ConversionRun
- DirectorySnapshot
- Stream
- extract_spite.py
- os
- PreflightInfo
- AssetCollectors
- HeadlessRunResult
- ExtractionRequest
- SpriteSheetPreviewForm
- UnityDecensorInstaller
- Bitmap
- UnityDecensorDialog
- steps
- test_gamemaker_layouts.py
- HspDpmExtractor.WriteManifests
- steps
- ArcExtractor
- ScanSummary
- steps
- pyuepak_oodle_local.py
- ExtractionRunContext
- steps
- RpgmvpConverterForm.StartRpgmExtractionAsync
- BepInExLaunchResult
- ResultsGalleryForm
- ReadableButton
- ZipPasswordRecoveryTests
- BepInExPackage
- BepInExPackage
- PathAndFormatUtils.FormatBytes
- RpgmvpConverterForm
- RpgmCrypt
- itch.io Upload Checklist - v2.5.9
- GalleryManifestFile
- FileKind
- UnityExtractionConfig
- HspDpmExtractor
- ExtractionReportBuilder
- SkippedDiagnosticsBuilder
- FileStream
- GodotExtractionResult
- sys
- CancellationToken
- Game Asset Tool
- PathAndFormatUtils.FormatBytes
- IEnumerable
- Program
- Game Asset Tool v2.4.6 UI Preview
- HiddenMediaExtensions.NormalizeRelativePath
- DryScanCache
- extract_unreal.py
- UnityDoorstopDiagnostic
- ExtractionReportBuilder.BuildFileExtensionSummary
- Func
- PathAndFormatUtils
- ApkExtractionResult
- HealthCheckRunner
- REAL_GAME_SMOKE_RESULTS.md
- RELEASE_CHECKLIST.md
- SpakDatExtractor
- THIRD_PARTY_NOTICES.md
- tools/README.md
- game-asset-tool-oozextract
- sys
- NwjsCopyStats
- ScriptProtocolReader
- ZipAesTests
- HeadlessExtraction.Run
- AssetExtractorBase
- CliRunner.Run
- MediaAssetKind
- mk_alice.py
- UnityDecensorManifest
- Form
- manifest.json
- IEnumerable
- real_games/README.md

## God Nodes (most connected - your core abstractions)
1. `RpgmvpConverterForm` - 174 edges
2. `RpgmvpConverterWinForms` - 113 edges
3. `NativeVirtualGalleryForm` - 61 edges
4. `ExtractionRequest` - 51 edges
5. `EngineDetector` - 47 edges
6. `SignatureAssetExtractor` - 47 edges
7. `GalleryIndexerTests` - 47 edges
8. `GodotExtractor` - 46 edges
9. `ReleaseInspector` - 45 edges
10. `ExtractionOrchestratorTests` - 42 edges

## Surprising Connections (you probably didn't know these)
- `Unreleased` --references--> `HeadlessExtraction`  [INFERRED]
  CHANGELOG.md → source/Application/Services/HeadlessExtraction.cs
- `Unreleased` --references--> `BackgroundErrors`  [INFERRED]
  CHANGELOG.md → source/Application/Services/BackgroundErrors.cs
- `Unreleased` --references--> `AssetExtractorRegistry`  [INFERRED]
  CHANGELOG.md → source/Extractors/IAssetExtractor.cs
- `Unreleased` --references--> `IAssetExtractor`  [INFERRED]
  CHANGELOG.md → source/Extractors/IAssetExtractor.cs
- `2.4.0 - 2026-06-18` --references--> `MediaTypeRegistry`  [INFERRED]
  CHANGELOG.md → source/Extractors/MediaTypeRegistry.cs

## Import Cycles
- None detected.

## Communities (138 total, 60 thin omitted)

### Community 0 - "system"
Cohesion: 0.06
Nodes (14): RpgmvpConverterWinForms.Tests, Microsoft.VisualStudio.TestTools.UnitTesting, BsaExtractor, GameAssetTool.ApplicationUi, RpgmvpConverterWinForms, DirectoryWalker, IUnrealPakExtractor, Name (+6 more)

### Community 1 - "ReleaseInspector"
Cohesion: 0.06
Nodes (16): RealGameSmoke, SmokeResult, Bytes, Errors, Extracted, OutputDir, Renamed, Skipped (+8 more)

### Community 2 - "AndroidApkExtractorService.ExtractZipArchive"
Cohesion: 0.13
Nodes (10): AndroidApkExtractorService, CopyStats, Bytes, Extracted, Renamed, Skipped, ArchiveSafetyPolicy, AndroidApkExtractorAdapter (+2 more)

### Community 4 - "PortableRuntime"
Cohesion: 0.06
Nodes (8): Program, ApplicationErrorLog, LogPath, PortableRuntime, HasEmbeddedRuntime, IsReady, ToolRuntime, Program

### Community 5 - "extract_unity.py"
Cohesion: 0.07
Nodes (61): address_label_score(), annotate_atlas_preview(), archive_output_dir(), build_atlas_manifest(), build_unity_diagnostics_payload(), cache_dir(), collect_files(), collect_sprite_map() (+53 more)

### Community 6 - "Action"
Cohesion: 0.08
Nodes (12): BackgroundErrors, ExtractionPathUtils, GpuTextureConversionResult, HasWork, GpuTextureConverter, RenpyExtractorAdapter, DisplayName, Id (+4 more)

### Community 7 - "convert_gpu_textures.py"
Cohesion: 0.06
Nodes (47): _bgra_to_rgba(), _block_bytes(), _blocks_needed(), _build_image(), convert_file(), _dds_dxgi_codec(), _dds_fourcc_codec(), _dds_raw_codec() (+39 more)

### Community 8 - "GalleryIndexerTests"
Cohesion: 0.08
Nodes (12): GalleryFile, Extension, Height, Kind, Modified, Name, Path, Size (+4 more)

### Community 9 - "ApkDiagnosticBuilder"
Cohesion: 0.10
Nodes (16): ApkDiagnosticBuilder, ApkEntryInfo, Length, Name, ApkDiagnosticSummary, ActionText, ArchivePath, Detected (+8 more)

### Community 11 - "unity_text_lab.py"
Cohesion: 0.09
Nodes (52): add_raw_candidate(), add_translation_candidate(), aligned4(), archive_output_dir(), build_container_paths(), cjk_count(), collect_files(), copy_direct_file() (+44 more)

### Community 12 - "ExtractionProfile"
Cohesion: 0.06
Nodes (29): 2.4.4 - 2026-07-02, ExtractionProfile, DisplayName, IsDiagnosticsOnly, IsEverything, IsImagesOnly, IsImagesText, IsImagesVideo (+21 more)

### Community 15 - "extract_iostore.py"
Cohesion: 0.07
Nodes (24): align16(), decompress_block(), extract_container(), find_containers(), has_oodle(), IoStoreContainer, _join_index_path(), log() (+16 more)

### Community 18 - "GameMakerExtractor"
Cohesion: 0.12
Nodes (10): GameMakerExtractor, GameMakerResult, Bytes, Errors, Extracted, Renamed, Skipped, GameMakerExtractorAdapter (+2 more)

### Community 20 - "JavaSvgPreviewRenderer"
Cohesion: 0.16
Nodes (10): JavaSvgPreviewRenderer, SvgPreviewCacheEntry, PreviewPath, SourceSha256, SvgPreviewResult, Bytes, Converted, Errors (+2 more)

### Community 21 - "GameEngine"
Cohesion: 0.07
Nodes (28): GameEngine, AliceSact, AndroidApk, DataArc, Electron, Flash, GameMaker, Godot (+20 more)

### Community 22 - "IFileDialog"
Cohesion: 0.06
Nodes (16): ModernFolderPicker, WindowsShellInterop, FileOpenDialog, FOS, FOS_FORCEFILESYSTEM, FOS_PATHMUSTEXIST, FOS_PICKFOLDERS, IFileDialog (+8 more)

### Community 23 - "test_gpu_textures.py"
Cohesion: 0.14
Nodes (30): astc_void_extent_block(), bc1_solid_block(), bc1_two_rows(), bc6h_mode3_solid_block(), build_astc(), build_dds_dx10_bc6h(), build_dds_dxt1(), build_ktx1_dxt1() (+22 more)

### Community 24 - "test_tlg6.py"
Cohesion: 0.12
Nodes (28): assert_round_trip(), BitWriter, decode_pixels(), encode_tlg6(), expect_call_value_error(), expect_value_error(), lzss_compress(), main() (+20 more)

### Community 26 - "pyuepak_aes_windows.py"
Cohesion: 0.47
Nodes (7): aes_cfb_decrypt(), aes_cfb_encrypt(), aes_ecb_decrypt(), _aes_transform(), _buffer(), _check(), _get_dword_property()

### Community 30 - "extract_gamemaker.py"
Cohesion: 0.12
Nodes (27): classify_texture_magic(), convert_referenced_page(), copy_external_images(), copy_original(), decode_bz2qoi(), decode_fioq(), external_texture_candidates(), external_texture_path() (+19 more)

### Community 31 - "struct"
Cohesion: 0.07
Nodes (42): chunk(), fioq(), png_2x2(), build_v1(), build_v2(), build_v3_dir_encrypted(), build_v3_file_encrypted(), _cfb_encrypt() (+34 more)

### Community 33 - "Changelog"
Cohesion: 0.06
Nodes (34): 1.3.4, 1.4.0 - 2026-05-30, 1.5.0 - 2026-05-30, 1.5.1 - 2026-05-30, 1.5.2 - 2026-05-30, 1.6.0 - 2026-05-30, 1.6.1 - 2026-05-30, 1.7.0 - 2026-05-30 (+26 more)

### Community 36 - "Game Asset Tool"
Cohesion: 0.05
Nodes (42): 2.0.0 - 2026-06-01, Engine Support, Included, Known Limits, Next Priorities, Adding An Engine, Archive Safety, Author (+34 more)

### Community 38 - "extract_godot.py"
Cohesion: 0.16
Nodes (28): add_key(), append_key(), choose_offset(), decrypt_block(), decrypt_with_candidates(), discover_keys(), extract_archive(), extract_embedded_image() (+20 more)

### Community 39 - "DirectoryWalkerTests"
Cohesion: 0.09
Nodes (6): ScannedFileInfo, ExtensionLower, FullPath, LastWriteTicks, Length, DirectoryWalkerTests

### Community 40 - "Dictionary"
Cohesion: 0.06
Nodes (23): ResultsDialog, ElectronAsarExtractor, AsarEntry, Offset, Path, Size, Unpacked, AsarHeader (+15 more)

### Community 41 - "extract_xp3.py"
Cohesion: 0.16
Nodes (26): decode_tlg5(), decode_tlg6(), extract_archive(), find_archives(), lzss_decompress(), main(), parse_entries(), read_exact() (+18 more)

### Community 42 - "AliceSactExtractor"
Cohesion: 0.17
Nodes (10): AliceSactExtractor, AldEntry, Kind, AliceSactResult, Archives, Bytes, Errors, Files (+2 more)

### Community 43 - "FlashSwfExtractor"
Cohesion: 0.15
Nodes (10): FlashSwfExtractor, DisplayName, Id, VideoFrame, Data, Number, VideoStream, Codec (+2 more)

### Community 44 - "ConversionRun"
Cohesion: 0.11
Nodes (11): ConversionRun, Completion, ErrorCount, IsPaused, OutputDir, ProcessedCount, RenamedCount, RootPath (+3 more)

### Community 45 - "DirectorySnapshot"
Cohesion: 0.10
Nodes (13): DirectorySnapshot, Count, Files, Fingerprint, NewestTicks, RootPath, TotalBytes, DirectorySnapshotFile (+5 more)

### Community 46 - "Stream"
Cohesion: 0.05
Nodes (19): CompressionHelper, KirikiriXp3Extractor, Xp3Entry, Xp3Segment, Xp3ExtractionResult, Bytes, Errors, Extracted (+11 more)

### Community 47 - "extract_spite.py"
Cohesion: 0.17
Nodes (20): append_manifest(), choose_destination(), decrypt_header(), derive_cipher(), detect_extension(), extract_archive(), extract_external(), extract_resource_routes() (+12 more)

### Community 48 - "os"
Cohesion: 0.22
Nodes (21): _aes_ecb_encrypt(), build_container(), _build_directory_index(), case_a_zlib(), case_b_zstd(), case_c_store(), case_d_aes(), case_e_aes_no_key() (+13 more)

### Community 49 - "PreflightInfo"
Cohesion: 0.07
Nodes (27): PreflightBuilder, PreflightInfo, ArchiveCount, CollectionWarning, DetectionConfidence, DetectionNotes, DiagnosticsOnly, EngineName (+19 more)

### Community 51 - "HeadlessRunResult"
Cohesion: 0.15
Nodes (12): HeadlessReport, HeadlessRunResult, Cancelled, Duration, Engine, Error, ExtractorId, Input (+4 more)

### Community 52 - "ExtractionRequest"
Cohesion: 0.11
Nodes (15): Unreleased, ExtractionRequest, InputPath, IsCancellationRequested, OutputDir, PhaseChanged, ProcessRunner, GodotExtractorAdapter (+7 more)

### Community 57 - "steps"
Cohesion: 0.07
Nodes (28): runs-on, steps, GH_TOKEN, INPUT_TAG, tag, jobs, build, name (+20 more)

### Community 58 - "test_gamemaker_layouts.py"
Cohesion: 0.24
Nodes (17): assert_embedded_png_pixels(), assert_pixels(), build_external_layout_game(), build_tpag_game(), bz2_compress(), bz2qoi(), fioq(), main() (+9 more)

### Community 59 - "HspDpmExtractor.WriteManifests"
Cohesion: 0.33
Nodes (5): DpmManifestResult, Archives, Bytes, Errors, Files

### Community 60 - "steps"
Cohesion: 0.08
Nodes (26): runs-on, steps, jobs, build, linux-tests, python-tests, runs-on, steps (+18 more)

### Community 61 - "ArcExtractor"
Cohesion: 0.20
Nodes (8): ArcExtractionResult, Bytes, Errors, Extracted, Renamed, Skipped, ArcExtractor, ArcRecord

### Community 62 - "ScanSummary"
Cohesion: 0.09
Nodes (14): ScanSummary, ArchiveCount, CollectionWarning, DetectionConfidence, DetectionNotes, Engine, FileCount, LargestFiles (+6 more)

### Community 63 - "steps"
Cohesion: 0.11
Nodes (17): runs-on, steps, jobs, check, name, on, workflow_dispatch, if (+9 more)

### Community 64 - "pyuepak_oodle_local.py"
Cohesion: 0.17
Nodes (6): _candidates(), _load(), LocalOodle, OfflineOodle, OodleUnavailable, OpenSourceOodle

### Community 65 - "ExtractionRunContext"
Cohesion: 0.11
Nodes (11): ExtractionProgressEvent, Bytes, CreatedUtc, Operation, Processed, Total, ExtractionRunContext, IsCancellationRequested (+3 more)

### Community 67 - "steps"
Cohesion: 0.07
Nodes (28): GH_TOKEN, jobs, release, tag, name, on, push, create (+20 more)

### Community 68 - "RpgmvpConverterForm.StartRpgmExtractionAsync"
Cohesion: 0.15
Nodes (5): RpgmKeyCheck, Invalid, Unverifiable, Valid, RpgmKeyFinder

### Community 69 - "BepInExLaunchResult"
Cohesion: 0.11
Nodes (13): ExternalProcessRunner, BepInExLaunchOutcome, Cancelled, LogCreated, ProcessExitedWithoutLog, TimedOut, BepInExLaunchResult, Details (+5 more)

### Community 71 - "ReadableButton"
Cohesion: 0.12
Nodes (6): ReadableButton, ActiveBackColor, ActiveForeColor, BorderColor, DisabledBackColor, DisabledForeColor

### Community 72 - "ZipPasswordRecoveryTests"
Cohesion: 0.16
Nodes (4): Assert, AssertFailedException, ZipPasswordRecoveryTests, ZipEntrySpec

### Community 73 - "BepInExPackage"
Cohesion: 0.17
Nodes (12): UnityDecensorEnvironment, Architecture, DisplayName, ExistingBepInEx, GameExecutable, GameRoot, Runtime, SwDecensorVariant (+4 more)

### Community 74 - "BepInExPackage"
Cohesion: 0.15
Nodes (8): BepInExPackage, Architecture, ArtifactId, Channel, DisplayName, Runtime, Url, Version

### Community 78 - "itch.io Upload Checklist - v2.5.9"
Cohesion: 0.17
Nodes (11): GameMaker external textures by reference, GitHub release build (done, 2026-12-04), itch.io Upload Checklist - v2.5.9, Local build for the itch upload (done, 2026-12-04), More, New: BC6H HDR texture previews, New: protected ZIP password recovery, New: Unreal IoStore (.utoc/.ucas) recovery (+3 more)

### Community 79 - "GalleryManifestFile"
Cohesion: 0.13
Nodes (16): GalleryManifestStore, GalleryManifest, Files, ModelFiles, Root, SkippedCount, SkippedExtensions, GalleryManifestFile (+8 more)

### Community 80 - "FileKind"
Cohesion: 0.33
Nodes (6): FileKind, Audio, Image, Other, Vector, Video

### Community 81 - "UnityExtractionConfig"
Cohesion: 0.24
Nodes (7): UnityExtractionConfig, ArchiveWorkers, IncludeBundles, MaxWarnings, Mode, PngCompressionLevel, SaveWorkers

### Community 85 - "FileStream"
Cohesion: 0.20
Nodes (7): RpaExtractionResult, Bytes, Extracted, RpaExtractor, RpaEntry, RpaIndex, RpaPart

### Community 86 - "GodotExtractionResult"
Cohesion: 0.18
Nodes (8): GodotExtractionResult, Bytes, DiagnosticLine, Errors, Extracted, PreviewCount, Renamed, Skipped

### Community 87 - "sys"
Cohesion: 0.17
Nodes (8): main(), promote_changelog(), _read(), release_notes(), update_readme(), _write(), _norm(), ProjectFileTests

### Community 89 - "Game Asset Tool"
Cohesion: 0.25
Nodes (7): Game Asset Tool, Main Features, Notes And Limits, Support Development, Supported Engines And Formats, Transparency, Unity Decensor Assistant

### Community 90 - "PathAndFormatUtils.FormatBytes"
Cohesion: 0.17
Nodes (4): 2.4.0 - 2026-06-18, ExtractionReportSnapshot, Files, OutputDir

### Community 91 - "IEnumerable"
Cohesion: 0.14
Nodes (6): CollectorResult, Bytes, Errors, Extracted, Renamed, Skipped

### Community 93 - "Program"
Cohesion: 0.36
Nodes (5): Program, BsaFileEntry, Hash, Offset, Size

### Community 94 - "Game Asset Tool v2.4.6 UI Preview"
Cohesion: 0.29
Nodes (6): Contextual Settings, Expanded Log, Game Asset Tool v2.4.6 UI Preview, Main Window, Results Dialog, Warning Panel Example

### Community 97 - "extract_unreal.py"
Cohesion: 0.22
Nodes (8): append_key(), discover_keys(), extract_archive(), find_files(), main(), open_archive(), normalize_key(), normalize_name()

### Community 98 - "UnityDoorstopDiagnostic"
Cohesion: 0.29
Nodes (7): UnityDoorstopDiagnostic, BepInExLogExists, Details, InstalledPackage, LauncherLoadsWinHttp, LikelyDoorstopConflict, ProxyName

### Community 99 - "ExtractionReportBuilder.BuildFileExtensionSummary"
Cohesion: 0.40
Nodes (4): ExtensionGroup, Bytes, Count, Extension

### Community 102 - "PathAndFormatUtils"
Cohesion: 0.50
Nodes (3): FileStats, Bytes, Count

### Community 103 - "ApkExtractionResult"
Cohesion: 0.25
Nodes (7): ApkExtractionResult, Bytes, Duration, Errors, Extracted, Renamed, Skipped

### Community 110 - "SpakDatExtractor"
Cohesion: 0.13
Nodes (9): PygameDatDecoder, SpakDatExtractor, DisplayName, Entry, Flags, Name, Offset, Size (+1 more)

### Community 119 - "sys"
Cohesion: 0.09
Nodes (10): main(), replace_once(), compare(), main(), game_name(), main(), run_batch(), summarize() (+2 more)

### Community 121 - "NwjsCopyStats"
Cohesion: 0.33
Nodes (5): NwjsCopyStats, Bytes, Extracted, Renamed, Skipped

### Community 122 - "ScriptProtocolReader"
Cohesion: 0.23
Nodes (7): ScriptProtocolReader, Bytes, Errors, Extracted, HasResult, Renamed, Skipped

### Community 127 - "AssetExtractorBase"
Cohesion: 0.05
Nodes (34): AssetExtractorBase, DisplayName, Id, LegacyRpgMakerExtractorAdapter, DisplayName, Id, AliceSactExtractorAdapter, DisplayName (+26 more)

### Community 129 - "MediaAssetKind"
Cohesion: 0.29
Nodes (7): MediaAssetKind, Audio, Image, Other, Text, Vector, Video

### Community 130 - "mk_alice.py"
Cohesion: 0.24
Nodes (5): build(), entry(), le24(), pad256(), png_2x2()

### Community 131 - "UnityDecensorManifest"
Cohesion: 0.33
Nodes (5): UnityDecensorManifest, BepInExFiles, BepInExPackage, InstalledFiles, SwDecensorVariant

## Knowledge Gaps
- **399 isolated node(s):** `Input`, `Output`, `Engine`, `ExtractorId`, `Result` (+394 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 767 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **60 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `RpgmvpConverterForm` connect `RpgmvpConverterForm` to `system`, `RpgmvpConverterForm.T`, `RpgmvpConverterForm.AddModeItem`, `Form`, `Action`, `ScanSummaryBuilder.BuildScanSummaryCore`, `RpgmvpConverterForm.OnFormClosing`, `NativeVirtualGalleryForm`, `RpgmvpConverterForm`, `RpgmvpConverterForm.StartDetectedExtractionAsync`, `Dictionary`, `ExtractionRequest`, `SpriteSheetPreviewForm`, `UnityDecensorDialog`, `ExtractionRunContext`, `GameFileLocator.InputDirectory`, `RpgmvpConverterForm.StartRpgmExtractionAsync`, `ReadableButton`, `PathAndFormatUtils.FormatBytes`?**
  _High betweenness centrality (0.243) - this node is a cross-community bridge._
- **What connects `Input`, `Output`, `Engine` to the rest of the system?**
  _399 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `system` be split into smaller, more focused modules?**
  _Cohesion score 0.05752780153977759 - nodes in this community are weakly interconnected._
- **Why does `RpgmvpConverterWinForms` connect `system` to `GameEngine`?**
  _High betweenness centrality (0.067) - this node is a cross-community bridge._
- **Should `ReleaseInspector` be split into smaller, more focused modules?**
  _Cohesion score 0.061031664964249235 - nodes in this community are weakly interconnected._
- **Why does `NativeVirtualGalleryForm` connect `NativeVirtualGalleryForm` to `system`, `ExtractionRunContext`, `Form`, `Func`, `ResultsGalleryForm`, `Dictionary`, `GalleryIndexerTests`, `ScanSummaryBuilder.BuildScanSummaryCore`, `GalleryManifestFile`, `SpriteSheetPreviewForm`, `Bitmap`, `UnityDecensorDialog`, `CancellationToken`, `NativeVirtualGalleryForm.UpdatePreviewFromSelection`?**
  _High betweenness centrality (0.059) - this node is a cross-community bridge._
- **Should `AndroidApkExtractorService.ExtractZipArchive` be split into smaller, more focused modules?**
  _Cohesion score 0.13230769230769232 - nodes in this community are weakly interconnected._