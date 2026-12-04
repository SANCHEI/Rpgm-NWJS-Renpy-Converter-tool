using System.Drawing;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Central registry of supported game engines and their metadata.
    ///
    /// Each <see cref="EngineInfo"/> row describes one engine: display name,
    /// output folder, colors, key label, whether it needs the portable Python
    /// runtime, and detection markers. This was previously a nested private
    /// class inside <see cref="RpgmvpConverterForm"/>; it is now a standalone
    /// registry so detection logic and UI can reference it without coupling
    /// to the form.
    /// </summary>
    public sealed class EngineInfoRegistry
    {
        public readonly GameEngine Engine;
        public readonly string Name;
        public readonly string OverrideLabel;
        public readonly string OutputFolder;
        public readonly string HintEn;
        public readonly string HintRu;
        public readonly string KeyLabelEn;
        public readonly string KeyLabelRu;
        public readonly int Argb;
        public readonly bool UsesRuntime;
        public readonly string[] RuntimePacks;
        public readonly string Markers;

        private EngineInfoRegistry(
            GameEngine engine,
            string name,
            string overrideLabel,
            string outputFolder,
            string hintEn,
            string hintRu,
            string keyLabelEn,
            string keyLabelRu,
            int argb,
            bool usesRuntime,
            string[] runtimePacks,
            string markers)
        {
            Engine = engine;
            Name = name;
            OverrideLabel = overrideLabel;
            OutputFolder = outputFolder;
            HintEn = hintEn;
            HintRu = hintRu;
            KeyLabelEn = keyLabelEn;
            KeyLabelRu = keyLabelRu;
            Argb = argb;
            UsesRuntime = usesRuntime;
            RuntimePacks = runtimePacks;
            Markers = markers;
        }

        private static EngineInfoRegistry Row(
            GameEngine engine, string name, string overrideLabel, string outputFolder,
            string hintEn, string hintRu, string keyLabelEn, string keyLabelRu,
            int a, int r, int g, int b, bool usesRuntime, string[] runtimePacks, string markers)
        {
            return new EngineInfoRegistry(engine, name, overrideLabel, outputFolder, hintEn, hintRu,
                keyLabelEn, keyLabelRu, (a << 24) | (r << 16) | (g << 8) | b,
                usesRuntime, runtimePacks, markers);
        }

        private static readonly string[] NoPacks = [];

        /// <summary>
        /// All supported engines, in the same order as the UI displays them.
        /// </summary>
        public static readonly EngineInfoRegistry[] All = [
            Row(GameEngine.Unknown, "not detected", null, "signature-recovery",
                "Unknown format. Recover embedded media by signatures or collect loose resources.",
                "Неизвестный формат. Извлеките встроенные медиа по сигнатурам или соберите открытые ресурсы.",
                null, null, 255, 155, 167, 181, false, NoPacks,
                "no strong engine markers found"),
            Row(GameEngine.RpgMaker, "RPG Maker MV/MZ", "RPG Maker MV/MZ", "rpgm",
                "Encrypted image assets. The key is detected automatically when possible.",
                "Зашифрованные изображения. Ключ определяется автоматически, когда это возможно.",
                "RPGM HEX key", "HEX-ключ RPGM", 255, 68, 197, 255, false, NoPacks,
                "RPG Maker markers: www/data and encrypted RPGM assets"),
            Row(GameEngine.Renpy, "Ren'Py", "Ren'Py", "renpy",
                "RPA archives will be extracted into separate folders.",
                "Архивы RPA будут извлечены в отдельные папки.",
                null, null, 255, 255, 105, 180, true, NoPacks,
                "Ren'Py markers: game folder and .rpa/.rpy resources"),
            Row(GameEngine.Unity, "Unity", "Unity", "unity",
                "Unity extraction follows the selected Extract profile, including Text only for TextAsset/localization files.",
                "Unity извлекается по выбранному профилю Extract, включая «Только текст» для TextAsset/локализаций.",
                null, null, 255, 160, 125, 255, true, [PortableRuntime.PackUnity],
                "Unity markers: *_Data folder, .assets/.bundle/.unity3d or Unity player files"),
            Row(GameEngine.Godot, "Godot", "Godot", "godot",
                "PCK extraction. For encrypted archives, enter the key or keep the field empty for automatic discovery.",
                "Извлечение PCK. Для зашифрованных архивов укажите ключ или оставьте поле пустым для автопоиска.",
                "Godot PCK key", "Ключ Godot PCK", 255, 71, 140, 191, true, NoPacks,
                "Godot markers: .pck, project.godot or embedded PCK executable"),
            Row(GameEngine.Kirikiri, "KiriKiri XP3", "KiriKiri XP3", "kirikiri",
                "Standard XP3 extraction. Supported TLG5 images also receive PNG previews.",
                "Извлечение стандартных XP3. Для поддерживаемых изображений TLG5 также создаются PNG-превью.",
                null, null, 255, 255, 155, 95, true, NoPacks,
                "engine-specific markers found"),
            Row(GameEngine.WolfRpg, "WOLF RPG", "WOLF RPG", "wolf",
                "WOLF archives use the embedded UberWolf CLI. Loose Data files are copied too.",
                "Архивы WOLF используют встроенный UberWolf CLI. Открытые файлы Data копируются также.",
                null, null, 255, 180, 100, 100, true, NoPacks,
                "WOLF RPG markers: Game.exe, Data folder, encrypted archives"),
            Row(GameEngine.TyranoScript, "TyranoScript", "TyranoScript", "tyrano",
                "Project data extraction from the data folder.",
                "Извлечение данных проекта из папки data.",
                null, null, 255, 220, 120, 80, false, NoPacks,
                "TyranoScript markers: data folder, *.tjs, *.kps"),
            Row(GameEngine.JavaJar, "Java game / JAR", "Java", "java",
                "Jar archive extraction and loose res folder copying.",
                "Извлечение jar-архивов и копирование папки res.",
                null, null, 255, 120, 200, 120, false, NoPacks,
                "Java markers: .jar files, res folder"),
            Row(GameEngine.Flash, "Flash SWF experimental", "Flash", "flash",
                "Original SWF copying plus embedded JPEG/PNG/GIF and FLV extraction.",
                "Копирование SWF и извлечение встроенных JPEG/PNG/GIF и FLV.",
                null, null, 255, 255, 200, 80, false, NoPacks,
                "Flash markers: .swf files"),
            Row(GameEngine.AndroidApk, "Android APK recovery", "Android APK", "android-apk",
                "ZIP-compatible APK unpacking and embedded data signature recovery.",
                "Распаковка APK и восстановление встроенных данных по сигнатурам.",
                null, null, 255, 100, 180, 220, false, NoPacks,
                "APK markers: .apk files, assets folder"),
            Row(GameEngine.SrpgStudio, "SRPG Studio recovery", "SRPG Studio", "srpg-studio",
                "Loose file and signature recovery for SRPG Studio projects.",
                "Восстановление открытых файлов и медиа по сигнатурам для SRPG Studio.",
                null, null, 255, 150, 100, 200, false, NoPacks,
                "SRPG Studio markers: .rts, .dts, .srk, .srpgs"),
            Row(GameEngine.PixelGameMaker, "Pixel Game Maker MV recovery", "Pixel Game Maker MV", "pixel-game-maker",
                "Project and export folder detection for PGMMV.",
                "Обнаружение проектов и папок экспорта PGMMV.",
                null, null, 255, 100, 180, 100, false, NoPacks,
                "Pixel Game Maker MV markers: project files, player folder"),
            Row(GameEngine.SpakDat, "SPAK DAT / SPITE experimental", "SPAK DAT", "spak-dat",
                "SPAK .dat container streaming and SPITE ChaCha20 media decoding.",
                "Потоковое чтение контейнеров SPAK .dat и расшифровка медиа SPITE ChaCha20.",
                null, null, 255, 200, 100, 150, false, NoPacks,
                "SPAK markers: .dat containers, Tauri frontend bundles"),
            Row(GameEngine.Electron, "Electron ASAR", "Electron", "electron",
                "app.asar archive unpacking with loose file copying.",
                "Распаковка app.asar и копирование открытых файлов.",
                null, null, 255, 120, 160, 220, false, NoPacks,
                "Electron markers: app.asar, package.nw, www folder"),
            Row(GameEngine.Nwjs, "NWJS", "NWJS", "nwjs",
                "NWJS files will be copied. ZIP-compatible package.nw archives will be unpacked.",
                "Файлы NWJS будут скопированы. ZIP-совместимые архивы package.nw будут распакованы.",
                null, null, 255, 183, 77, 77, false, NoPacks,
                "NWJS markers: package.json/www or browser game files"),
            Row(GameEngine.Html, "HTML game", "HTML", "html",
                "Static HTML collection with preserved folder structure.",
                "Сборка статических HTML с сохранением структуры папок.",
                null, null, 255, 100, 200, 200, false, NoPacks,
                "HTML markers: .html files, scripts, styles"),
            Row(GameEngine.Qsp, "QSP", "QSP", "qsp",
                "QSP database and loose-media collection without the bundled player.",
                "Сборка базы QSP и открытых медиа без встроенного плеера.",
                null, null, 255, 140, 140, 140, false, NoPacks,
                "QSP markers: .qsp database files"),
            Row(GameEngine.Rags, "RAGS experimental", "RAGS", "rags",
                "Original .rag database preservation and embedded media carving.",
                "Сохранение базы .rag и вырезка встроенных медиа.",
                null, null, 255, 120, 100, 180, false, NoPacks,
                "RAGS markers: .rag files"),
            Row(GameEngine.LegacyRpgMaker, "RPG Maker XP/VX/VX Ace", "RPG Maker XP/VX/VX Ace", "rgss",
                "Legacy RGSSAD/RGSS2A/RGSS3A archive extraction.",
                "Извлечение архивов RGSSAD/RGSS2A/RGSS3A.",
                null, null, 255, 68, 197, 255, false, NoPacks,
                "Legacy RPG Maker markers: .rgssad, .rgss2a, .rgss3a"),
            Row(GameEngine.GameMaker, "GameMaker experimental", "GameMaker", "gamemaker",
                "data.win preservation and embedded PNG texture page extraction.",
                "Сохранение data.win и извлечение встроенных текстур PNG.",
                null, null, 255, 100, 150, 200, false, NoPacks,
                "GameMaker markers: data.win"),
            Row(GameEngine.Unreal, "Unreal experimental", "Unreal PAK", "unreal",
                "Experimental PAK extraction with AES key discovery and Zlib, Gzip, LZ4, Zstd or Oodle decoding. Oodle has a built-in open-source fallback; a local official DLL is preferred when available. IoStore is reported.",
                "Экспериментальное извлечение PAK с поиском AES-ключа и распаковкой Zlib, Gzip, LZ4, Zstd или Oodle. Для Oodle встроен open-source fallback; локальная официальная DLL используется при наличии. IoStore отмечается в отчёте.",
                "Unreal AES key", "AES-ключ Unreal", 255, 178, 178, 178, true, NoPacks,
                "Unreal markers: .pak, .utoc, .ucas files"),
            Row(GameEngine.Hsp, "HSP DPM", "HSP DPM", "hsp",
                "Hot Soup Processor DPM2 archive detection and manifest listing.",
                "Обнаружение и создание манифеста архивов HSP DPM2.",
                null, null, 255, 120, 180, 100, false, NoPacks,
                "HSP markers: .dpm files"),
            Row(GameEngine.DataArc, "Data ARC", "Data ARC", "arc",
                "Raylib-style .arc container extraction with folder structure preserved.",
                "Извлечение контейнеров .arc в стиле Raylib с сохранением структуры папок.",
                null, null, 255, 150, 120, 80, false, NoPacks,
                "Data ARC markers: .arc files"),
            Row(GameEngine.AliceSact, "AliceSoft SACT", "AliceSoft SACT", "alice-sact",
                "ALD container listing with media payload extraction.",
                "Список контейнеров ALD с извлечением медиапayload.",
                null, null, 255, 180, 100, 120, false, NoPacks,
                "AliceSoft SACT markers: .ald files"),
            Row(GameEngine.PygamePyInstaller, "Pygame / PyInstaller", "Pygame / PyInstaller", "pygame",
                "XOR 0x6A image .dat recovery and loose file collection.",
                "Восстановление изображений .dat с XOR 0x6A и сбор открытых файлов.",
                null, null, 255, 200, 120, 100, false, NoPacks,
                "Pygame/PyInstaller markers: .exe with _internal, .dat files"),
        ];

        /// <summary>
        /// Looks up engine info by <see cref="GameEngine"/> enum value.
        /// </summary>
        public static EngineInfoRegistry For(GameEngine engine)
        {
            foreach (EngineInfoRegistry info in All)
                if (info.Engine == engine) return info;
            return All[0]; // Unknown
        }
    }
}
