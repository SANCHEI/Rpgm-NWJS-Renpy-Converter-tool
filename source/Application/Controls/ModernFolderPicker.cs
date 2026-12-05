using System;
using System.IO;
using System.Runtime.InteropServices;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Vista-style folder picker. Returns false when the dialog is unavailable so the caller can fall back.
    /// </summary>
    internal static class ModernFolderPicker
    {
        internal static bool TryShow(IntPtr owner, string startFolderPath, bool russian, out string selectedFolder)
        {
            selectedFolder = null;
            WindowsShellInterop.IFileDialog dialog = null;
            WindowsShellInterop.IShellItem result = null;
            WindowsShellInterop.IShellItem startFolder = null;
            IntPtr displayName = IntPtr.Zero;

            try
            {
                dialog = (WindowsShellInterop.IFileDialog)new WindowsShellInterop.FileOpenDialog();
                dialog.SetOptions(WindowsShellInterop.FOS.FOS_PICKFOLDERS | WindowsShellInterop.FOS.FOS_FORCEFILESYSTEM | WindowsShellInterop.FOS.FOS_PATHMUSTEXIST);
                dialog.SetTitle(russian ? "Выберите папку extracted для просмотра" : "Choose extracted folder to preview");
                dialog.SetOkButtonLabel(russian ? "Выбрать папку" : "Select Folder");

                string folder = startFolderPath;
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                {
                    Guid shellItemGuid = typeof(WindowsShellInterop.IShellItem).GUID;
                    WindowsShellInterop.SHCreateShellItemFromParsingName(folder, IntPtr.Zero, ref shellItemGuid, out startFolder);
                    dialog.SetFolder(startFolder);
                }

                int hr = dialog.Show(owner);
                if (hr == unchecked((int)0x800704C7))
                {
                    return true;
                }

                if (hr != 0)
                {
                    return false;
                }

                dialog.GetResult(out result);
                result.GetDisplayName(WindowsShellInterop.SIGDN.SIGDN_FILESYSPATH, out displayName);
                selectedFolder = Marshal.PtrToStringUni(displayName);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (displayName != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(displayName);
                }

                if (startFolder != null)
                {
                    Marshal.ReleaseComObject(startFolder);
                }

                if (result != null)
                {
                    Marshal.ReleaseComObject(result);
                }

                if (dialog != null)
                {
                    Marshal.ReleaseComObject(dialog);
                }
            }
        }
    }
}
