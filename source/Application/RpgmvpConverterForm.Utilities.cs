using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RpgmvpConverterWinForms
{
    public sealed partial class RpgmvpConverterForm
    {
        /// <summary>
        /// Invokes an action on the UI thread if required.
        /// </summary>
        private void BeginUi(Action action)
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke((MethodInvoker)delegate { action(); });
            else action();
        }

        /// <summary>
        /// Writes a message to the log box on the UI thread.
        /// </summary>
        private void SafeLog(string message)
        {
            BeginUi(delegate { WriteLog(message); });
        }

        /// <summary>
        /// Appends a message to the log box.
        /// </summary>
        private void WriteLog(string message)
        {
            if (logBox.TextLength > 0) logBox.AppendText(Environment.NewLine);
            logBox.AppendText(message);
        }

        private sealed class ReadableButton : Button
        {
            public Color ActiveBackColor { get; set; }
            public Color ActiveForeColor { get; set; }
            public Color DisabledBackColor { get; set; }
            public Color DisabledForeColor { get; set; }
            public Color BorderColor { get; set; }

            protected override void OnEnabledChanged(EventArgs e)
            {
                base.OnEnabledChanged(e);
                Cursor = Enabled ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Rectangle bounds = ClientRectangle;
                using (SolidBrush background = new SolidBrush(Enabled ? ActiveBackColor : DisabledBackColor))
                    e.Graphics.FillRectangle(background, bounds);

                if (bounds.Width > 0 && bounds.Height > 0)
                {
                    using (Pen outline = new Pen(BorderColor))
                        e.Graphics.DrawRectangle(outline, 0, 0, bounds.Width - 1, bounds.Height - 1);
                }

                TextRenderer.DrawText(
                    e.Graphics,
                    Text,
                    Font,
                    bounds,
                    Enabled ? ActiveForeColor : DisabledForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

                if (Focused && ShowFocusCues)
                {
                    Rectangle focus = Rectangle.Inflate(bounds, -4, -4);
                    ControlPaint.DrawFocusRectangle(e.Graphics, focus);
                }
            }
        }
    }
}
