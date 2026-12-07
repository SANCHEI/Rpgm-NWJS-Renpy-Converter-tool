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
    // Extraction-profile and loose-mode menus.
    public sealed partial class RpgmvpConverterForm
    {
        private void BuildModeMenus()
        {
            if (extractModeMenu != null)
            {
                extractModeMenu.Items.Clear();
                AddModeItem(extractModeMenu, ExtractionProfileDisplayName(0), selectedExtractionProfileIndex == 0, delegate { SelectExtractionProfile(0); });
                AddModeItem(extractModeMenu, ExtractionProfileDisplayName(1), selectedExtractionProfileIndex == 1, delegate { SelectExtractionProfile(1); });
                AddModeItem(extractModeMenu, ExtractionProfileDisplayName(2), selectedExtractionProfileIndex == 2, delegate { SelectExtractionProfile(2); });
                AddModeItem(extractModeMenu, ExtractionProfileDisplayName(3), selectedExtractionProfileIndex == 3, delegate { SelectExtractionProfile(3); });
                AddModeItem(extractModeMenu, ExtractionProfileDisplayName(4), selectedExtractionProfileIndex == 4, delegate { SelectExtractionProfile(4); });
                AddModeItem(extractModeMenu, ExtractionProfileDisplayName(5), selectedExtractionProfileIndex == 5, delegate { SelectExtractionProfile(5); });
                AddModeItem(extractModeMenu, ExtractionProfileDisplayName(6), selectedExtractionProfileIndex == 6, delegate { SelectExtractionProfile(6); });
                AddModeItem(extractModeMenu, ExtractionProfileDisplayName(7), selectedExtractionProfileIndex == 7, delegate { SelectExtractionProfile(7); });
                AddModeItem(extractModeMenu, ExtractionProfileDisplayName(8), selectedExtractionProfileIndex == 8, delegate { SelectExtractionProfile(8); });
            }

            if (looseModeMenu != null)
            {
                looseModeMenu.Items.Clear();
                AddModeItem(looseModeMenu, LooseModeDisplayName(0), selectedLooseModeIndex == 0, delegate { SelectLooseMode(0); });
                AddModeItem(looseModeMenu, LooseModeDisplayName(1), selectedLooseModeIndex == 1, delegate { SelectLooseMode(1); });
                AddModeItem(looseModeMenu, LooseModeDisplayName(2), selectedLooseModeIndex == 2, delegate { SelectLooseMode(2); });
            }
        }

        private void AddModeItem(ContextMenuStrip menu, string text, bool selected, EventHandler clickHandler)
        {
            ToolStripMenuItem item = new ToolStripMenuItem((selected ? "✓ " : "   ") + text);
            item.Checked = false;
            item.ForeColor = selected ? accentColor : textColor;
            item.BackColor = panelBack;
            item.Font = new Font("Segoe UI", 9f, selected ? FontStyle.Bold : FontStyle.Regular);
            item.Click += clickHandler;
            menu.Items.Add(item);
        }

        private void ShowModeMenu(ContextMenuStrip menu, Control anchor)
        {
            if (menu == null || anchor == null || !anchor.Enabled) return;
            menu.Show(anchor, new Point(0, anchor.Height));
        }

        private void SetOptionControlsEnabled(bool enabled)
        {
            if (engineOverrideBox != null) engineOverrideBox.Enabled = enabled;
            if (skipGalleryIndexCheckBox != null) skipGalleryIndexCheckBox.Enabled = enabled;
        }

        private void SelectExtractionProfile(int index)
        {
            selectedExtractionProfileIndex = Math.Max(0, Math.Min(8, index));
            BuildModeMenus();
            UpdateModeButtonTexts();
            OnProfileChanged();
        }

        private void SelectLooseMode(int index)
        {
            selectedLooseModeIndex = Math.Max(0, Math.Min(2, index));
            BuildModeMenus();
            UpdateModeButtonTexts();
        }
    }
}
