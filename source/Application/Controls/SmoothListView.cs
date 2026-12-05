using System.Windows.Forms;

namespace GameAssetTool.ApplicationUi
{
    /// <summary>
    /// Double-buffered ListView that avoids flicker while thumbnails arrive.
    /// </summary>
    internal sealed class SmoothListView : ListView
    {
        public SmoothListView()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            DoubleBuffered = true;
        }
    }
}
