using System;
using System.Drawing;
using System.Windows.Forms;
using GamepadTesterOffline.Backends;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Window-level utility actions (PNG capture & interactive file export helpers) decoupled from Backends.
    /// </summary>
    internal static class WindowActions
    {
        public static void ExportHealthReport(IWin32Window owner, ReportExportData data, Action<string, bool> notifyBanner = null)
        {
            try
            {
                using (var dlg = new SaveFileDialog())
                {
                    dlg.Title = Core.LocalizationStrings.Get("rep.export_title");
                    dlg.Filter = "Text Report (*.txt)|*.txt|HTML Report (*.html)|*.html|Shop Receipt Printout (*.receipt.html)|*.receipt.html";
                    dlg.FileName = string.Format("Gamepad_Report_{0:yyyyMMdd_HHmm}", DateTime.Now);
                    if (dlg.ShowDialog(owner) != DialogResult.OK)
                        return;

                    ReportExporter.WriteReportToPath(dlg.FileName, data);
                    string okMsg = Core.LocalizationStrings.Get("rep.saved_ok");
                    if (notifyBanner != null)
                        notifyBanner(okMsg, false);
                    else
                        MessageBox.Show(owner, okMsg, Core.LocalizationStrings.Get("rep.export_cap"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("ExportHealthReport", ex);
                string errMsg = string.Format(Core.LocalizationStrings.Get("shot.err_fmt"), ex.Message);
                if (notifyBanner != null)
                    notifyBanner(errMsg, true);
                else
                    MessageBox.Show(owner, ex.Message, Core.LocalizationStrings.Get("rep.export_cap"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static void SaveScreenshotPng(Control owner, Action<string, bool> notifyBanner = null, Control web3DOverlay = null)
        {
            if (owner == null || owner.IsDisposed || owner.ClientSize.Width <= 0 || owner.ClientSize.Height <= 0)
                return;
            try
            {
                using (var dlg = new SaveFileDialog())
                {
                    dlg.Title = Core.LocalizationStrings.Get("dlg.screenshot_title");
                    dlg.Filter = "PNG Image (*.png)|*.png";
                    dlg.FileName = string.Format("Gamepad_{0:yyyyMMdd_HHmmss}.png", DateTime.Now);
                    if (dlg.ShowDialog(owner) != DialogResult.OK)
                        return;

                    using (var bmp = new Bitmap(owner.ClientSize.Width, owner.ClientSize.Height))
                    {
                        owner.DrawToBitmap(bmp, new Rectangle(0, 0, owner.ClientSize.Width, owner.ClientSize.Height));
                        // Composite GPU WebGL 3D view via screen capture when visible so PNG never has a blank 3D card
                        if (web3DOverlay != null && !web3DOverlay.IsDisposed && web3DOverlay.Visible && web3DOverlay.Width > 8 && web3DOverlay.Height > 8)
                        {
                            try
                            {
                                Point screenPt = web3DOverlay.PointToScreen(Point.Empty);
                                Point clientPt = owner.PointToClient(screenPt);
                                using (var g = Graphics.FromImage(bmp))
                                {
                                    g.CopyFromScreen(screenPt, clientPt, web3DOverlay.Size);
                                }
                            }
                            catch { }
                        }
                        bmp.Save(dlg.FileName, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    if (notifyBanner != null)
                        notifyBanner(Core.LocalizationStrings.Get("shot.saved_ok"), false);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("SaveScreenshotPng", ex);
                string errMsg = string.Format(Core.LocalizationStrings.Get("shot.err_fmt"), ex.Message);
                if (notifyBanner != null)
                    notifyBanner(errMsg, true);
                else
                    MessageBox.Show(owner, ex.Message, "Screenshot Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
