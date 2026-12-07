using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RpgmvpConverterWinForms
{
    // Localized texts, mode names and tooltips.
    public sealed partial class RpgmvpConverterForm
    {
        private string T(string english, string russian)
        {
            return russianUi ? russian : english;
        }

        private void UpdateModeButtonTexts()
        {
            if (startButton != null)
            {
                string verb = selectedEngine == GameEngine.Unknown || IsRecoveryProfile()
                    ? T("Recover", "Поиск")
                    : T("Extract", "Извлечь");
                if (IsDiagnosticsOnlyProfile()) verb = T("Diagnostics", "Диагностика");
                startButton.Text = verb + ": " + ExtractionProfileShortName(selectedExtractionProfileIndex);
            }

            if (collectLooseButton != null)
            {
                collectLooseButton.Text = T("Collect: ", "Собрать: ") + LooseModeShortName(selectedLooseModeIndex);
            }
        }

        private string ExtractionProfileDisplayName(int index)
        {
            switch (index)
            {
                case 1: return T("Images only", "Только изображения");
                case 2: return T("Images + Video", "Изображения + видео");
                case 3: return T("Images + Video + Audio", "Изображения + видео + аудио");
                case 4: return T("Text only", "Только текст");
                case 5: return T("Images + Text", "Изображения + текст");
                case 6: return T("Everything", "Все файлы");
                case 7: return T("Diagnostics only", "Только диагностика");
                case 8: return T("Recovery mode", "Восстановление");
                default: return T("Auto: Images + Video", "Авто: изображения + видео");
            }
        }

        private string ExtractionProfileShortName(int index)
        {
            switch (index)
            {
                case 1: return T("Images", "Изобр.");
                case 2: return T("Media", "Медиа");
                case 3: return T("Media+Audio", "Медиа+аудио");
                case 4: return T("Text", "Текст");
                case 5: return T("Images+Text", "Изобр.+текст");
                case 6: return T("Everything", "Все");
                case 7: return T("Diagnostics", "Диагн.");
                case 8: return T("Recovery", "Восст.");
                default: return T("Auto media", "Авто медиа");
            }
        }

        private string LooseModeDisplayName(int index)
        {
            switch (index)
            {
                case 1: return T("Images only", "Только изображения");
                case 2: return T("All loose files", "Все открытые файлы");
                default: return T("Images + Video", "Изображения + видео");
            }
        }

        private string LooseModeShortName(int index)
        {
            switch (index)
            {
                case 1: return T("Images", "Изобр.");
                case 2: return T("All files", "Все файлы");
                default: return T("Media", "Медиа");
            }
        }

        private void LocalizeUi()
        {
            if (subtitleLabel == null) return;

            subtitleLabel.Text = T("Drop a game folder or file here, scan it, then extract or unlock", "Перетащите папку или файл игры, проверьте и извлеките ресурсы");
            folderSectionLabel.Text = T("Game Folder or File", "Папка или файл игры");
            extractSectionLabel.Text = T("Extract Assets", "Извлечение ресурсов");
            unlockerSectionLabel.Text = T("Gallery Unlocker for Ren'Py", "Анлокер галереи для Ren'Py");
            logSectionLabel.Text = T("Log", "Лог");
            browseButton.Text = T("Browse...", "Обзор...");
            dryRunButton.Text = T("Dry Run / Scan", "Проверить");
            extractModeButton.Text = "▼";
            looseModeButton.Text = "▼";
            unityDecensorButton.Text = T("Unity Decensor...", "Unity Decensor...");
            unlockerButton.Text = T("Install Unlocker", "Установить анлокер");
            removeUnlockerButton.Text = T("Remove Unlocker", "Удалить анлокер");
            pauseButton.Text = T("Pause", "Пауза");
            cancelButton.Text = T("Cancel", "Отмена");
            openOutputButton.Text = T("Open Output Folder", "Открыть папку");
            lastResultButton.Text = T("Last Result", "Последний отчёт");
            healthCheckButton.Text = T("Health", "Проверка");
            toggleLogButton.Text = logExpanded ? T("Hide Log", "Скрыть лог") : T("Show Log", "Показать лог");
            clearLogButton.Text = T("Clear", "Очистить");
            if (skipGalleryIndexCheckBox != null) skipGalleryIndexCheckBox.Text = T("Skip gallery index", "Без индекса галереи");
            BuildEngineOverrideItems();

            BuildModeMenus();
            UpdateModeButtonTexts();
            int javaMode = javaExtractModeBox.SelectedIndex;
            javaExtractModeBox.Items.Clear();
            javaExtractModeBox.Items.Add(T("Images only", "Только изображения"));
            javaExtractModeBox.Items.Add(T("Images + SVG previews", "Изображения + PNG-превью SVG"));
            javaExtractModeBox.Items.Add(T("All resources", "Все ресурсы"));
            javaExtractModeBox.SelectedIndex = javaMode >= 0 ? javaMode : 1;

            int unlockerMode = unlockerModeBox.SelectedIndex;
            unlockerModeBox.Items.Clear();
            unlockerModeBox.Items.Add(T("Soft", "Мягкий"));
            unlockerModeBox.Items.Add(T("Hard", "Жёсткий"));
            unlockerModeBox.SelectedIndex = unlockerMode >= 0 ? unlockerMode : 0;

            string path = pathBox.Text.Trim();
            if (GameFileLocator.IsExistingInput(path))
            {
                detectedEngineLabel.Text = BuildEngineLabel(EffectiveEngine(DetectEngineFast(path)));
                scanSummaryLabel.Text = T(
                    "Ready to scan. Click Dry Run / Scan to inspect files before extraction.",
                    "Готово к проверке. Нажмите «Проверить», чтобы просмотреть файлы перед извлечением.");
            }
            else
            {
                detectedEngineLabel.Text = T("Engine: not detected", "Движок: не определён");
                scanSummaryLabel.Text = T("Select a folder or file, or drop it into this window.", "Выберите папку или файл либо перетащите в это окно.");
            }

            if (currentRun == null && !externalRunning)
            {
                statusLabel.Text = T("Waiting to start", "Ожидание запуска");
                statsLabel.Text = T("Processed: 0 / 0 | Size: -- | ETA: --:--", "Обработано: 0 / 0 | Размер: -- | Осталось: --:--");
            }

            UpdateEngineContext(EffectiveEngine(selectedEngine));
            ConfigureActionTooltips();
        }

        private void ConfigureActionTooltips()
        {
            SetActionTooltip(pathBox, T("Drop a game folder or a supported file here, or choose a folder with Browse.", "Перетащите папку или поддерживаемый файл игры либо выберите папку через «Обзор»."));
            SetActionTooltip(browseButton, T("Select the root folder of a game.", "Выберите корневую папку игры."));
            SetActionTooltip(dryRunButton, T("Inspect supported archives, show preflight details and estimate the input size without extracting files.", "Проверить архивы, показать preflight-сводку и входной размер без извлечения файлов."));
            SetActionTooltip(toggleLogButton, T("Show or hide technical extraction messages.", "Показать или скрыть технические сообщения."));
            SetActionTooltip(healthCheckButton, T("Check embedded runtime, tools, temp folders and common Windows blocking symptoms.", "Проверить встроенный runtime, инструменты, temp-папки и возможные блокировки Windows."));
            SetActionTooltip(engineOverrideBox, T("Override auto-detection when the game is detected as the wrong engine. If Dry Run shows low confidence or a collection-folder warning, choose the exact engine here.", "Выбрать движок вручную, если автоопределение ошиблось. Если проверка показывает low confidence или папку-коллекцию, выберите точный движок здесь."));
            SetActionTooltip(skipGalleryIndexCheckBox, T("Skip preparing the gallery index after extraction. Useful for very large outputs or low-memory runs; the gallery can still scan later when opened.", "Не подготавливать индекс галереи после извлечения. Полезно для больших результатов; галерея всё равно сможет просканировать папку при открытии."));
            SetActionTooltip(languageBox, T("Switch interface language.", "Переключить язык интерфейса."));
            SetActionTooltip(extractModeButton, T("Choose the Extract profile. Auto media is recommended; Images + Video + Audio keeps media-only extraction without pulling texts, meshes and animations.", "Выбрать профиль Extract. Обычно лучше Auto media; «Изображения + видео + аудио» извлекает только медиа без текстов, мешей и анимаций."));
            SetActionTooltip(looseModeButton, T("Choose what Collect copies from already unpacked files: media, images only, or every loose file. It does not unpack archives.", "Выбрать, что «Собрать» копирует из уже открытых файлов: медиа, только изображения или все файлы. Архивы этот режим не распаковывает."));
            SetActionTooltip(javaExtractModeBox, T(
                "Images only is fastest. SVG previews are cached after the first conversion. All resources keeps non-image JAR and res files.",
                "«Только изображения» работает быстрее всего. PNG-превью SVG кэшируются после первой конвертации. «Все ресурсы» сохраняет и файлы других типов из JAR и res."));
            UpdateActionTooltips();
        }

        private void UpdateActionTooltips()
        {
            if (actionToolTip == null) return;
            bool busy = currentRun != null || externalRunning;
            SetActionTooltip(startButton, busy
                ? T("Wait for the current operation to finish.", "Дождитесь завершения текущей операции.")
                : CanExtractAssets(selectedEngine)
                    ? T("Extract supported assets for the detected engine using the selected profile.", "Извлечь поддерживаемые ресурсы определённого движка с выбранным профилем.")
                    : T("Recover embedded media by signatures and write diagnostics for this unknown format.", "Извлечь встроенные медиа по сигнатурам и записать диагностику неизвестного формата."));
            SetActionTooltip(collectLooseButton, T("Collect already unpacked files using the selected Collect profile. Use this for NWJS/www folders or games that store media loose on disk.", "Собрать уже открытые файлы по выбранному профилю Collect. Полезно для NWJS/www и игр, где медиа лежит обычными файлами на диске."));
            SetActionTooltip(unityDecensorButton, T("Detect Mono BE5, Mono BE6 or IL2CPP, install the latest compatible BepInEx online and install the built-in SW_Decensor.", "Определить Mono BE5, Mono BE6 или IL2CPP, установить актуальный совместимый BepInEx из сети и встроенный SW_Decensor."));
            SetActionTooltip(unlockerButton, selectedEngine == GameEngine.Renpy
                ? T("Install the Ren'Py gallery unlocker. Try Soft mode first.", "Установить анлокер галереи Ren'Py. Сначала попробуйте мягкий режим.")
                : T("The gallery unlocker is available only for detected Ren'Py folders.", "Анлокер галереи доступен только для определённых папок Ren'Py."));
            SetActionTooltip(removeUnlockerButton, removeUnlockerButton.Enabled
                ? T("Remove previously installed Ren'Py gallery unlocker files.", "Удалить ранее установленные файлы анлокера Ren'Py.")
                : T("No installed Ren'Py gallery unlocker was found.", "Установленный анлокер Ren'Py не найден."));
            SetActionTooltip(pauseButton, T("Pause or resume RPG Maker asset conversion.", "Приостановить или продолжить конвертацию RPG Maker."));
            SetActionTooltip(cancelButton, busy ? T("Stop the current operation.", "Остановить текущую операцию.") : T("No operation is currently running.", "Сейчас нет выполняемой операции."));
            SetActionTooltip(lastResultButton, lastOperationResult != null && File.Exists(lastReportPath)
                ? T("Open the last extraction summary, diagnostics and gallery again.", "Повторно открыть последний отчёт, диагностику и галерею.")
                : T("Run an extraction first to create a saved result.", "Сначала выполните извлечение, чтобы появился сохранённый результат."));
            SetActionTooltip(openOutputButton, Directory.Exists(lastOutputDir)
                ? T("Open the most recent extraction output folder.", "Открыть папку последнего результата.")
                : T("Run an extraction first to create an output folder.", "Сначала выполните извлечение, чтобы создать папку результата."));
            SetActionTooltip(keyBox, selectedEngine == GameEngine.RpgMaker
                ? T("The RPG Maker HEX key is filled automatically when possible. You can paste it manually if detection fails.", "HEX-ключ RPG Maker заполняется автоматически, когда это возможно. Если определение не сработало, вставьте ключ вручную.")
                : selectedEngine == GameEngine.Godot
                    ? T("Optional Godot PCK key. Leave it empty to search keys.txt and textual key candidates inside game executables.", "Необязательный ключ Godot PCK. Оставьте поле пустым для поиска в keys.txt и текстовых кандидатах внутри EXE игры.")
                    : T("Optional Unreal AES key. Leave it empty to search keys.txt and textual key candidates inside game executables.", "Необязательный AES-ключ Unreal. Оставьте поле пустым для поиска в keys.txt и текстовых кандидатах внутри EXE игры."));
        }

        private void SetActionTooltip(Control control, string text)
        {
            if (control == null || actionToolTip == null) return;
            actionToolTip.SetToolTip(control, text);
            control.AccessibleDescription = text;
        }
    }
}
