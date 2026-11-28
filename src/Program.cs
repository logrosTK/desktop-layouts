using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace DesktopLayouts
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] arguments)
        {
            Localization.Initialize(arguments);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var instance = new Mutex(false, @"Local\DesktopLayouts.LayoutStore"))
            {
                try
                {
                    if (!instance.WaitOne(0))
                    {
                        MessageBox.Show(Localization.Text("桌面布局助手已经打开。如果窗口已隐藏，可双击通知区域里的程序图标。", "Desktop Layouts is already running. Double-click its notification-area icon if the window is hidden."), Localization.Text("桌面布局助手", "Desktop Layouts"));
                        return;
                    }
                }
                catch (AbandonedMutexException)
                {
                    // The previous instance closed before releasing the mutex.
                }

                try
                {
                    string filePath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "DesktopLayouts", "layouts.xml");
                    using (var window = new MainWindow(new LayoutStore(filePath), arguments.Contains("--background")))
                        Application.Run(window);
                }
                finally
                {
                    instance.ReleaseMutex();
                }
            }
        }
    }

    internal sealed partial class MainWindow : Form
    {
        private static readonly string[] DefaultNames =
            { "单屏", "外接 A", "外接 B", "外接 C", "备用 1", "备用 2" };

        private readonly LayoutStore store;
        private readonly ListView list;
        private readonly Label displayLabel;
        private readonly Label statusLabel;
        private readonly Button createButton;
        private readonly Button saveButton;
        private readonly Button restoreButton;
        private readonly Button defaultButton;
        private readonly CheckBox autoRestore;
        private readonly LayoutPreview preview;
        private readonly Label previewTitle;
        private readonly Label previewHelp;
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip trayMenu;
        private readonly System.Windows.Forms.Timer displayTimer;
        private readonly DisplayTransitions transitions = new DisplayTransitions();
        private List<Layout> layouts = new List<Layout>();
        private bool storeReady;
        private bool automatic;
        private bool updatingSwitch;
        private bool exitRequested;
        private bool busy;

        public MainWindow(LayoutStore store, bool startInTray = false)
        {
            this.store = store;
            Text = L("桌面布局助手", "Desktop Layouts");
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Microsoft YaHei UI", 9F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1050, 570);
            MinimumSize = new Size(860, 460);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(246, 248, 251);
            ForeColor = Color.FromArgb(24, 39, 57);

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 16, 20, 14),
                ColumnCount = 1,
                RowCount = 4
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(grid);

            var title = new Label
            {
                Text = L("桌面图标布局", "Desktop icon layouts"),
                Font = new Font(Font.FontFamily, 17F, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0)
            };
            displayLabel = new Label
            {
                Text = L("正在读取显示器…", "Reading displays…"),
                AutoSize = true,
                ForeColor = Color.FromArgb(73, 94, 113),
                Margin = new Padding(0, 4, 0, 12)
            };
            grid.Controls.Add(title, 0, 0);
            var options = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0) };
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            options.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            options.Controls.Add(displayLabel, 0, 0);
            autoRestore = new CheckBox
            {
                Text = L("插拔屏幕后自动恢复", "Restore when displays change"),
                AutoSize = true,
                Margin = new Padding(10, 3, 0, 8),
                Enabled = false
            };
            autoRestore.CheckedChanged += delegate { UpdateAutomaticSetting(); };
            options.Controls.Add(autoRestore, 1, 0);
            grid.Controls.Add(options, 0, 1);

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
            var actions = new TableLayoutPanel
                { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0, 0, 15, 0) };
            actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var previewPanel = new TableLayoutPanel
                { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0) };
            previewPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            previewPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            previewPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.Controls.Add(actions, 0, 0);
            body.Controls.Add(previewPanel, 1, 0);
            grid.Controls.Add(body, 0, 2);

            list = new ListView
            {
                AccessibleName = L("已保存布局", "Saved layouts"),
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                BorderStyle = BorderStyle.FixedSingle
            };
            list.Columns.Add(L("布局名称", "Layout name"));
            list.Columns.Add(L("屏幕", "Screens"));
            list.Columns.Add(L("图标", "Icons"));
            list.Columns.Add(L("默认布局", "Default"));
            list.Resize += delegate { ResizeColumns(); };
            list.SelectedIndexChanged += delegate { UpdateSelection(); };
            actions.Controls.Add(list, 0, 0);

            var commands = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 12, 0, 6)
            };
            createButton = CommandButton(L("新建并保存…", "New and save…"), delegate { CreateLayout(); });
            saveButton = CommandButton(L("保存当前位置", "Save current"), delegate { SaveSelected(); });
            restoreButton = CommandButton(L("恢复布局", "Restore layout"), delegate { RestoreSelected(); });
            restoreButton.UseVisualStyleBackColor = false;
            restoreButton.FlatStyle = FlatStyle.Flat;
            restoreButton.FlatAppearance.BorderSize = 0;
            defaultButton = CommandButton(L("设为此配置的默认布局", "Set as default for this setup"), delegate { ToggleDefault(); });
            commands.Controls.AddRange(new Control[] { createButton, saveButton, restoreButton });
            actions.Controls.Add(commands, 0, 1);
            actions.Controls.Add(defaultButton, 0, 2);

            previewTitle = new Label
            {
                Text = L("布局预览", "Layout preview"),
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Height = 27,
                Font = new Font(Font.FontFamily, 10F, FontStyle.Bold),
                Margin = new Padding(0)
            };
            preview = new LayoutPreview { Dock = DockStyle.Fill, Margin = new Padding(0) };
            previewHelp = new Label
            {
                Text = L("位置来自保存时的桌面布局", "Positions are drawn from the saved layout"),
                AutoSize = true,
                ForeColor = Color.FromArgb(73, 94, 113),
                Margin = new Padding(0, 6, 0, 0)
            };
            previewPanel.Controls.Add(previewTitle, 0, 0);
            previewPanel.Controls.Add(preview, 0, 1);
            previewPanel.Controls.Add(previewHelp, 0, 2);

            statusLabel = new Label
            {
                Text = L("摆好图标后，选中一个名称并保存，或新建布局。", "Arrange your desktop icons, then save over a selected layout or create a new one."),
                AutoSize = true,
                ForeColor = Color.FromArgb(73, 94, 113),
                Margin = new Padding(0, 12, 0, 0)
            };
            grid.Controls.Add(statusLabel, 0, 3);
            grid.Resize += delegate { statusLabel.MaximumSize = new Size(Math.Max(1, grid.DisplayRectangle.Width), 0); };

            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add(L("打开桌面布局助手", "Open Desktop Layouts"), null, delegate { ShowFromTray(); });
            trayMenu.Items.Add(L("退出", "Exit"), null, delegate { exitRequested = true; Close(); });
            tray = new NotifyIcon { Text = Text, Icon = Icon, ContextMenuStrip = trayMenu };
            tray.DoubleClick += delegate { ShowFromTray(); };
            displayTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            displayTimer.Tick += delegate { PollDisplays(); };

            MainMenuStrip = CreateMenu();
            Controls.Add(MainMenuStrip);
            MainMenuStrip.BringToFront();
            Load += delegate { LoadLayouts(); };
            if (startInTray)
            {
                Opacity = 0;
                Shown += delegate
                {
                    if (automatic)
                        Hide();
                    Opacity = 1;
                };
            }
            Activated += delegate { RefreshDisplayLabel(); };
            ResizeColumns();
            UpdateSelection();
        }

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg == 0x007E && displayLabel != null) // WM_DISPLAYCHANGE
                RefreshDisplayLabel();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!exitRequested && automatic && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                tray.ShowBalloonTip(2500, Text, L("自动恢复仍在运行。双击托盘图标可以重新打开。", "Auto-restore is still running. Double-click the tray icon to reopen."), ToolTipIcon.Info);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                displayTimer.Dispose();
                tray.Dispose();
                trayMenu.Dispose();
            }
            base.Dispose(disposing);
        }

        private static Button CommandButton(string text, EventHandler click)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true,
                Padding = new Padding(7, 4, 7, 4),
                Margin = new Padding(0, 0, 8, 0)
            };
            button.Click += click;
            return button;
        }

        private void LoadLayouts()
        {
            try
            {
                layouts = store.Read();
                storeReady = true;
                autoRestore.Enabled = true;
                ApplyAutomaticSetting(store.AutoRestoreEnabled);
            }
            catch (Exception error)
            {
                ShowError(L("读取存档", "Read archive"), error);
                statusLabel.Text = L(@"布局存档读取失败。可在 %LOCALAPPDATA%\DesktopLayouts 中查找 layouts.xml.bak。", "Could not read the archive. Look for layouts.xml.bak in %LOCALAPPDATA%\\DesktopLayouts.");
            }
            RefreshList(null);
            RefreshDisplayLabel();
            LoadStartupOption();
        }

        private void RefreshList(string selected)
        {
            var names = DefaultNames.Union(layouts.Select(layout => layout.Name), StringComparer.OrdinalIgnoreCase);
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                foreach (string name in names)
                {
                    Layout layout = FindLayout(name);
                    var row = new ListViewItem(Localization.LayoutName(name)) { Tag = name };
                    row.SubItems.Add(layout == null ? "—" : layout.DisplayCount + L(" 块", ""));
                    row.SubItems.Add(layout == null ? "—" : layout.Icons.Count.ToString());
                    row.SubItems.Add(layout == null ? L("未保存", "Unsaved") : layout.IsDefault ? L("默认", "Yes") : "");
                    list.Items.Add(row);
                    if (string.Equals(selected, name, StringComparison.OrdinalIgnoreCase))
                    {
                        row.Selected = true;
                        row.EnsureVisible();
                    }
                }
                if (list.SelectedItems.Count == 0)
                    list.Items[0].Selected = true;
            }
            finally
            {
                list.EndUpdate();
            }
            UpdateSelection();
        }

        private void ResizeColumns()
        {
            int width = Math.Max(0, list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 3);
            list.Columns[0].Width = width * 48 / 100;
            list.Columns[1].Width = width * 16 / 100;
            list.Columns[2].Width = width * 14 / 100;
            list.Columns[3].Width = width - list.Columns[0].Width - list.Columns[1].Width - list.Columns[2].Width;
        }

        private string SelectedName
        {
            get { return list.SelectedItems.Count == 0 ? null : (string)list.SelectedItems[0].Tag; }
        }

        private Layout FindLayout(string name)
        {
            return layouts.Find(layout => string.Equals(layout.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private void UpdateSelection()
        {
            if (preview == null)
                return;

            Layout layout = FindLayout(SelectedName);
            createButton.Enabled = storeReady;
            saveButton.Enabled = storeReady && SelectedName != null;
            restoreButton.Enabled = storeReady && layout != null;
            restoreButton.BackColor = restoreButton.Enabled
                ? Color.FromArgb(36, 91, 181)
                : Color.FromArgb(227, 233, 239);
            restoreButton.ForeColor = restoreButton.Enabled ? Color.White : SystemColors.GrayText;
            defaultButton.Enabled = storeReady && layout != null;
            defaultButton.Text = layout != null && layout.IsDefault ? L("取消默认布局", "Clear default") : L("设为此配置的默认布局", "Set as default for this setup");
            previewTitle.Text = layout == null ? L("布局预览", "Layout preview") : Localization.LayoutName(layout.Name) + "  ·  " + layout.SavedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            previewHelp.Text = layout != null && layout.DisplayCount > 1
                ? L("点击屏幕放大，再点一次回到全景", "Click a display to zoom. Click again to show all displays.")
                : L("悬停图标查看名称", "Hover over an icon to see its name");
            preview.ShowLayout(layout);
            UpdateMenu(layout);
        }

        private void RefreshDisplayLabel()
        {
            try
            {
                UpdateDisplayLabel(DisplaySetup.Read());
            }
            catch (InvalidOperationException)
            {
                displayLabel.Text = L("当前显示器：无法读取", "Displays: unavailable");
            }
        }

        private void UpdateDisplayLabel(DisplaySetup displays)
        {
            string label = displays.Count == 1 ? L("当前显示器：单屏", "Displays: single screen") : L("当前显示器：", "Displays: ") + displays.Count + L(" 块独立屏幕", " extended screens");
            Layout preferred = FindDefault(displays.Key);
            if (preferred != null)
                label += L("    ·    默认：", "    ·    Default: ") + Localization.LayoutName(preferred.Name);
            else if (displays.Key == null)
                label += L("    ·    暂无法识别设备", "    ·    Device identity unavailable");
            displayLabel.Text = label;
        }

        private Layout FindDefault(string displayKey)
        {
            return displayKey == null ? null : layouts.Find(layout => layout.IsDefault && layout.DisplayKey == displayKey);
        }

        private void ToggleDefault()
        {
            Layout selected = FindLayout(SelectedName);
            if (selected == null)
                return;
            try
            {
                string key = selected.DisplayKey;
                if (!selected.IsDefault && key == null)
                {
                    DisplaySetup current = DisplaySetup.Read();
                    selected.CheckDisplay(current.Signature);
                    if (current.Key == null)
                        throw new InvalidOperationException(L("当前屏幕无法提供设备标识。请接回对应的扩展屏配置后再绑定。", "Windows did not report a device identifier. Reconnect the displays before assigning a default."));
                    if (MessageBox.Show(this, L("这份旧布局将绑定到当前连接的显示器。确定设为默认？", "Associate this older layout with the connected displays and use it as their default?"),
                            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                        return;
                    current.VerifyUnchanged();
                    key = current.Key;
                }
                var updated = new List<Layout>(layouts);
                Layout previous = FindDefault(key);
                if (previous != null && previous != selected)
                    updated[updated.IndexOf(previous)] = previous.WithDefault(key, false);
                updated[updated.IndexOf(selected)] = selected.WithDefault(key, !selected.IsDefault);
                store.Save(updated);
                layouts = updated;
                RefreshList(selected.Name);
                RefreshDisplayLabel();
                statusLabel.Text = selected.IsDefault
                    ? string.Format(L("已取消「{0}」的默认设置。", "Cleared “{0}” as the default."), Localization.LayoutName(selected.Name))
                    : string.Format(L("已设为默认。切换回此屏幕配置时将使用「{0}」。",
                        "When auto-restore is on, switching back to this setup will load “{0}”."), Localization.LayoutName(selected.Name));
            }
            catch (Exception error)
            {
                ShowError(L("设置默认布局", "Set default layout"), error);
            }
        }

        private void UpdateAutomaticSetting()
        {
            if (updatingSwitch || !storeReady)
                return;
            try
            {
                store.AutoRestoreEnabled = autoRestore.Checked;
                ApplyAutomaticSetting(autoRestore.Checked);
                statusLabel.Text = automatic
                    ? L("自动恢复已开启。关闭窗口后会留在通知区域。", "Auto-restore is on. Closing the window keeps the app in the notification area.")
                    : L("自动恢复已关闭。仍可手动选择并恢复布局。", "Auto-restore is off. You can still select and restore layouts manually.");
            }
            catch (Exception error)
            {
                ApplyAutomaticSetting(automatic);
                ShowError(L("切换自动恢复", "Change auto-restore"), error);
            }
        }

        private void ApplyAutomaticSetting(bool enabled)
        {
            automatic = enabled;
            updatingSwitch = true;
            autoRestore.Checked = enabled;
            updatingSwitch = false;
            displayTimer.Enabled = enabled;
            tray.Visible = enabled;
            transitions.UseCurrent(null);
            if (enabled)
            {
                try { transitions.UseCurrent(DisplaySetup.Read().Key); }
                catch (InvalidOperationException) { }
            }
        }

        private void ShowFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Activate();
        }

        private void PollDisplays()
        {
            if (busy)
                return;
            DisplaySetup displays;
            try
            {
                displays = DisplaySetup.Read();
            }
            catch (InvalidOperationException)
            {
                transitions.ForgetCandidate();
                return;
            }
            if (!transitions.Observe(displays.Key))
                return;

            UpdateDisplayLabel(displays);
            Layout preferred = FindDefault(displays.Key);
            if (preferred == null)
            {
                statusLabel.Text = L("当前屏幕配置还没有默认布局。", "This display setup has no default layout yet.");
                return;
            }

            try
            {
                busy = true;
                string result = Restore(preferred, displays);
                statusLabel.Text = string.Format(L("自动恢复「{0}」。", "Auto-restored “{0}”. "),
                    Localization.LayoutName(preferred.Name)) + result;
            }
            catch (Exception error)
            {
                statusLabel.Text = string.Format(L("自动恢复「{0}」失败。", "Could not auto-restore “{0}”. "),
                    Localization.LayoutName(preferred.Name)) + error.Message;
                if (!Visible)
                    tray.ShowBalloonTip(3500, Text, statusLabel.Text, ToolTipIcon.Warning);
            }
            finally
            {
                busy = false;
            }
        }

        private void CreateLayout()
        {
            string name = PromptName(L("新建布局", "New layout"), null);
            if (name == null)
                return;
            if (IsNameTaken(name, null))
            {
                MessageBox.Show(this, L("这个名字已经存在。可选择已有布局，然后点「保存当前位置」。",
                    "That name is already in use. Select the existing layout and choose Save current."), Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SaveLayout(name);
        }

        private string PromptName(string title, string initialName)
        {
            using (var dialog = new Form())
            {
                dialog.Text = title;
                dialog.Font = Font;
                dialog.AutoScaleMode = AutoScaleMode.Font;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.ShowInTaskbar = false;
                dialog.MinimizeBox = false;
                dialog.MaximizeBox = false;
                dialog.ClientSize = new Size(330, 125);

                var label = new Label { Text = L("布局名称", "Layout name"), AutoSize = true, Location = new Point(15, 14) };
                var nameBox = new TextBox
                {
                    Left = 15, Top = 38, Width = 300, MaxLength = 60, AccessibleName = L("布局名称", "Layout name"), Text = initialName ?? ""
                };
                var ok = new Button { Text = L("保存", "Save"), DialogResult = DialogResult.OK, Left = 153, Top = 82, Size = new Size(76, 27) };
                var cancel = new Button { Text = L("取消", "Cancel"), DialogResult = DialogResult.Cancel, Left = 239, Top = 82, Size = new Size(76, 27) };
                dialog.Controls.AddRange(new Control[] { label, nameBox, ok, cancel });
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                ok.Enabled = !string.IsNullOrWhiteSpace(nameBox.Text);
                nameBox.TextChanged += delegate { ok.Enabled = !string.IsNullOrWhiteSpace(nameBox.Text); };
                dialog.ActiveControl = nameBox;

                return dialog.ShowDialog(this) == DialogResult.OK ? nameBox.Text.Trim() : null;
            }
        }

        private void SaveSelected()
        {
            string name = SelectedName;
            if (name == null)
                return;
            SaveLayout(name);
        }

        private void SaveLayout(string name)
        {
            if (busy)
                return;
            try
            {
                busy = true;
                DisplaySetup displays = DisplaySetup.Read();
                Layout previous = FindLayout(name);
                bool retainDefault = previous != null && previous.IsDefault && previous.DisplayKey == displays.Key;
                if (previous != null)
                {
                    string prompt = string.Format(L("更新「{0}」为当前的图标位置？", "Update “{0}” with the current icon positions?"),
                        Localization.LayoutName(name));
                    if (previous.IsDefault && !retainDefault)
                        prompt += L("\n\n当前屏幕配置不同。更新后这份布局会取消原来的默认设置。", "\n\nThe display setup has changed. Updating this layout will clear its previous default assignment.");
                    if (MessageBox.Show(this, prompt, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                            MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                        return;
                    displays.VerifyUnchanged();
                }

                Layout layout;
                statusLabel.Text = L("正在保存图标位置与预览…", "Saving icon positions and preview…");
                statusLabel.Update();
                using (var desktop = DesktopShell.Open())
                {
                    IconPoint spacing = desktop.GetSpacing();
                    Point origin = desktop.GetPreviewOrigin(displays.Bounds);
                    layout = new Layout
                    {
                        Name = name,
                        SavedAt = DateTime.UtcNow,
                        DisplaySignature = displays.Signature,
                        DisplayKey = displays.Key,
                        MonitorNames = displays.Names,
                        IsDefault = retainDefault,
                        DisplayCount = displays.Count,
                        SpacingX = spacing.X,
                        SpacingY = spacing.Y,
                        PreviewOriginX = origin.X,
                        PreviewOriginY = origin.Y,
                        Icons = desktop.Capture(true)
                    };
                }
                displays.VerifyUnchanged();

                var updated = new List<Layout>(layouts);
                int index = updated.IndexOf(previous);
                if (index < 0)
                    updated.Add(layout);
                else
                    updated[index] = layout;

                store.Save(updated);
                layouts = updated;
                RefreshList(name);
                RefreshDisplayLabel();
                statusLabel.Text = string.Format(L("已保存「{0}」的 {1} 个图标。", "Saved “{0}” with {1} icons."),
                    Localization.LayoutName(name), layout.Icons.Count);
            }
            catch (Exception error)
            {
                statusLabel.Text = L("保存布局失败。", "Could not save the layout.");
                ShowError(L("保存布局", "Save layout"), error);
            }
            finally
            {
                busy = false;
            }
        }

        private void RestoreSelected()
        {
            Layout layout = FindLayout(SelectedName);
            if (layout == null || busy)
                return;
            try
            {
                busy = true;
                DisplaySetup displays = DisplaySetup.Read();
                statusLabel.Text = string.Format(L("手动恢复「{0}」。", "Restored “{0}”. "), Localization.LayoutName(layout.Name))
                    + Restore(layout, displays);
                transitions.UseCurrent(displays.Key);
            }
            catch (Exception error)
            {
                ShowError(L("恢复布局", "Restore layout"), error);
            }
            finally
            {
                busy = false;
            }
        }

        private string Restore(Layout layout, DisplaySetup displays)
        {
            layout.CheckDisplay(displays.Signature);
            using (var desktop = DesktopShell.Open())
            {
                IconPoint spacing = desktop.GetSpacing();
                undoLayout = new Layout
                {
                    DisplayKey = displays.Key,
                    DisplaySignature = displays.Signature,
                    SpacingX = spacing.X,
                    SpacingY = spacing.Y,
                    Icons = desktop.Capture(false)
                };
                UpdateMenu(FindLayout(SelectedName));
                return desktop.Restore(layout, displays);
            }
        }

        private void ShowError(string action, Exception error)
        {
            MessageBox.Show(this, action + L("失败。\n\n", " failed.\n\n") + error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
