using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopLayouts
{
    internal sealed class LayoutPreview : Control
    {
        private readonly ToolTip tooltip = new ToolTip { ShowAlways = true, InitialDelay = 180 };
        private readonly List<MonitorPreview> monitors = new List<MonitorPreview>();
        private readonly List<IconPreview> icons = new List<IconPreview>();
        private readonly List<KeyValuePair<Rectangle, string>> hits = new List<KeyValuePair<Rectangle, string>>();
        private Layout layout;
        private MonitorPreview zoomed;
        private string hovered;

        public LayoutPreview()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            TabStop = false;
            BackColor = Color.FromArgb(18, 32, 48);
            ForeColor = Color.FromArgb(223, 231, 242);
            AccessibleName = Localization.Text("全部屏幕的图标布局预览", "Desktop icon preview for all screens");
        }

        public void ShowLayout(Layout newLayout)
        {
            if (layout == newLayout)
                return;

            layout = newLayout;
            zoomed = null;
            ResetIcons();
            monitors.Clear();
            if (layout != null)
            {
                string[] parts = layout.DisplaySignature.Split(';');
                for (int index = 0; index < parts.Length; index++)
                {
                    MonitorPreview monitor;
                    if (MonitorPreview.TryRead(parts[index], out monitor))
                        monitors.Add(monitor);
                }

                if (monitors.Count > 0)
                {
                    Rectangle bounds = monitors.Select(monitor => monitor.Bounds).Aggregate(Rectangle.Union);
                    int left = layout.PreviewOriginX ?? bounds.Left;
                    int top = layout.PreviewOriginY ?? bounds.Top;
                    var names = layout.MonitorNames ?? new string[0];
                    for (int index = 0; index < monitors.Count && index < names.Length; index++)
                        monitors[index].Name = names[index];
                    foreach (IconPosition item in layout.Icons)
                    {
                        icons.Add(new IconPreview
                        {
                            Location = new Point(item.X + left, item.Y + top),
                            Name = IconLabel(item),
                            Image = DecodeIcon(item.PreviewImage)
                        });
                    }
                }
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            hits.Clear();
            if (monitors.Count == 0)
            {
                string emptyText = layout == null ? Localization.Text("选中已保存的布局查看预览", "Select a saved layout to preview it") : Localization.Text("此布局缺少屏幕位置数据", "This layout has no display geometry");
                TextRenderer.DrawText(e.Graphics, emptyText, Font, ClientRectangle, ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            MonitorPreview[] visible = zoomed == null ? monitors.ToArray() : new[] { zoomed };
            Rectangle scene = visible.Select(monitor => monitor.Bounds).Aggregate(Rectangle.Union);
            int pad = Math.Max(10, Font.Height);
            float scale = Math.Min((Width - 2f * pad) / scene.Width, (Height - 2f * pad) / scene.Height);
            if (scale <= 0)
                return;

            float left = (Width - scene.Width * scale) / 2;
            float top = (Height - scene.Height * scale) / 2;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            foreach (MonitorPreview monitor in visible)
            {
                Rectangle frame = Project(monitor.Bounds, scene, left, top, scale);
                if (frame.Width <= 1 || frame.Height <= 1)
                    continue;

                monitor.Frame = frame;
                using (var background = new LinearGradientBrush(frame, Color.FromArgb(31, 89, 117),
                    Color.FromArgb(25, 48, 79), LinearGradientMode.ForwardDiagonal))
                    e.Graphics.FillRectangle(background, frame);

                GraphicsState screenClip = e.Graphics.Save();
                e.Graphics.SetClip(frame);
                Rectangle work = Project(Rectangle.Intersect(monitor.Bounds, monitor.WorkArea), scene, left, top, scale);
                if (!work.IsEmpty && work != frame)
                {
                    using (var bar = new SolidBrush(Color.FromArgb(115, 13, 24, 43)))
                    using (var outside = new Region(frame))
                    {
                        outside.Exclude(work);
                        e.Graphics.FillRegion(bar, outside);
                    }
                }

                int iconSize = Math.Max(5, Math.Min(28, (int)(36 * monitor.Scale * scale / 100)));
                foreach (IconPreview icon in icons)
                {
                    if (!monitor.Bounds.Contains(icon.Location))
                        continue;

                    int x = (int)Math.Round(left + (icon.Location.X - scene.Left) * scale);
                    int y = (int)Math.Round(top + (icon.Location.Y - scene.Top) * scale);
                    var glyph = new Rectangle(x, y, iconSize, iconSize);
                    if (icon.Image != null)
                        e.Graphics.DrawImage(icon.Image, glyph);
                    else
                    {
                        using (var fill = new SolidBrush(Color.FromArgb(200, 200, 225, 248)))
                            e.Graphics.FillRectangle(fill, glyph);
                    }

                    Rectangle hit = glyph;
                    if (iconSize >= 11)
                    {
                        int labelWidth = Math.Max(iconSize, (int)(layout.SpacingX * scale));
                        var label = new Rectangle(x + (iconSize - labelWidth) / 2, y + iconSize + 1,
                            labelWidth, Font.Height);
                        TextRenderer.DrawText(e.Graphics, icon.Name, Font, label, Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine
                            | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
                        hit = Rectangle.Union(hit, label);
                    }
                    hits.Add(new KeyValuePair<Rectangle, string>(Rectangle.Intersect(frame, hit), icon.Name));
                }
                e.Graphics.Restore(screenClip);

                using (var outline = new Pen(monitor.Primary ? Color.FromArgb(118, 207, 255) : Color.FromArgb(113, 147, 177)))
                    e.Graphics.DrawRectangle(outline, frame.X, frame.Y, frame.Width - 1, frame.Height - 1);
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || monitors.Count < 2)
                return;

            MonitorPreview focus = zoomed ?? monitors.Find(monitor => monitor.Frame.Contains(e.Location));
            if (focus == null)
                return;

            zoomed = zoomed == null ? focus : null;
            SetTooltip(null);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string tip = hits.LastOrDefault(hit => hit.Key.Contains(e.Location)).Value;
            MonitorPreview screen = zoomed ?? monitors.Find(monitor => monitor.Frame.Contains(e.Location));
            if (tip == null && screen != null && screen.Frame.Contains(e.Location))
            {
                string title = string.IsNullOrWhiteSpace(screen.Name)
                    ? (screen.Primary ? Localization.Text("主屏", "Primary") : Localization.Text("扩展屏", "External display")) : screen.Name;
                tip = string.Format("{0} · {1} × {2}", title, screen.Bounds.Width, screen.Bounds.Height);
            }
            SetTooltip(tip);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetTooltip(null);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ResetIcons();
                tooltip.Dispose();
            }
            base.Dispose(disposing);
        }

        private void SetTooltip(string text)
        {
            if (hovered == text)
                return;
            hovered = text;
            tooltip.SetToolTip(this, text);
        }

        private void ResetIcons()
        {
            foreach (IconPreview icon in icons)
            {
                if (icon.Image != null)
                    icon.Image.Dispose();
            }
            icons.Clear();
            hits.Clear();
            SetTooltip(null);
        }

        private static string IconLabel(IconPosition item)
        {
            if (!string.IsNullOrWhiteSpace(item.DisplayName))
                return item.DisplayName;
            if (!item.Identity.StartsWith("name:", StringComparison.Ordinal) || item.Identity.StartsWith("name:::", StringComparison.Ordinal))
                return Localization.Text("桌面图标", "Desktop icon");

            string name = item.Identity.Substring(5);
            return name.Substring(Math.Max(name.LastIndexOf('\\'), name.LastIndexOf('/')) + 1);
        }

        private static Bitmap DecodeIcon(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
                return null;
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                using (var image = Image.FromStream(stream))
                    return new Bitmap(image);
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (ExternalException)
            {
                return null;
            }
        }

        private static Rectangle Project(Rectangle rectangle, Rectangle scene, float left, float top, float scale)
        {
            return Rectangle.Round(new RectangleF(
                left + (rectangle.Left - scene.Left) * scale, top + (rectangle.Top - scene.Top) * scale,
                rectangle.Width * scale, rectangle.Height * scale));
        }

        private sealed class IconPreview
        {
            public Point Location;
            public string Name;
            public Bitmap Image;
        }

        private sealed class MonitorPreview
        {
            public Rectangle Bounds;
            public Rectangle WorkArea;
            public int Scale;
            public bool Primary;
            public string Name;
            public Rectangle Frame;

            public static bool TryRead(string geometry, out MonitorPreview screen)
            {
                screen = null;
                string[] parts = geometry.Split('/');
                Rectangle bounds, work;
                int flags, scale;
                if (parts.Length != 4 || !ReadRectangle(parts[0], out bounds) || !ReadRectangle(parts[1], out work)
                    || !ParseNumber(parts[2], out flags) || !ParseNumber(parts[3], out scale))
                    return false;

                screen = new MonitorPreview
                {
                    Bounds = bounds, WorkArea = work, Scale = Math.Max(50, Math.Min(scale, 500)), Primary = (flags & 1) != 0
                };
                return true;
            }

            private static bool ReadRectangle(string part, out Rectangle rect)
            {
                rect = Rectangle.Empty;
                string[] values = part.Split(',');
                int left, top, right, bottom;
                if (values.Length != 4 || !ParseNumber(values[0], out left) || !ParseNumber(values[1], out top)
                    || !ParseNumber(values[2], out right) || !ParseNumber(values[3], out bottom))
                    return false;

                rect = Rectangle.FromLTRB(left, top, right, bottom);
                return rect.Width > 0 && rect.Height > 0;
            }

            private static bool ParseNumber(string text, out int value)
            {
                return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
            }
        }
    }
}
