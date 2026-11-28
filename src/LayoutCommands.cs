using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DesktopLayouts
{
    internal sealed partial class MainWindow
    {
        private Layout undoLayout;
        private ToolStripMenuItem undoItem;
        private ToolStripMenuItem renameItem;
        private ToolStripMenuItem deleteItem;
        private ToolStripMenuItem exportItem;
        private ToolStripMenuItem importItem;
        private ToolStripMenuItem startupItem;

        private static string L(string chinese, string english)
        {
            return Localization.Text(chinese, english);
        }

        private MenuStrip CreateMenu()
        {
            var menu = new MenuStrip { BackColor = BackColor, ForeColor = ForeColor };
            var library = new ToolStripMenuItem(L("布局", "Layouts"));
            var options = new ToolStripMenuItem(L("选项", "Options"));
            undoItem = new ToolStripMenuItem(L("撤销上次恢复", "Undo last restore"), null, delegate { UndoRestore(); }, Keys.Control | Keys.Z);
            renameItem = new ToolStripMenuItem(L("重命名…", "Rename…"), null, delegate { RenameLayout(); });
            deleteItem = new ToolStripMenuItem(L("删除布局…", "Delete layout…"), null, delegate { DeleteLayout(); });
            exportItem = new ToolStripMenuItem(L("导出全部布局…", "Export all layouts…"), null, delegate { ExportLayouts(); });
            importItem = new ToolStripMenuItem(L("导入布局…", "Import layouts…"), null, delegate { ImportLayouts(); });
            startupItem = new ToolStripMenuItem(L("登录 Windows 时启动", "Start when I sign in"), null, delegate { ToggleStartup(); });
            library.DropDownItems.AddRange(new ToolStripItem[]
            {
                undoItem, new ToolStripSeparator(), renameItem, deleteItem, new ToolStripSeparator(), exportItem, importItem
            });
            options.DropDownItems.Add(startupItem);
            menu.Items.AddRange(new ToolStripItem[] { library, options });
            return menu;
        }

        private void UpdateMenu(Layout selection)
        {
            if (undoItem == null)
                return;
            undoItem.Enabled = undoLayout != null;
            renameItem.Enabled = storeReady && selection != null;
            deleteItem.Enabled = storeReady && selection != null;
            exportItem.Enabled = storeReady && layouts.Count > 0;
            importItem.Enabled = storeReady;
        }

        private void UndoRestore()
        {
            if (undoLayout == null || busy)
                return;
            try
            {
                busy = true;
                DisplaySetup current = DisplaySetup.Read();
                undoLayout.CheckDisplay(current.Signature);
                if (undoLayout.DisplayKey != null && undoLayout.DisplayKey != current.Key)
                    throw new InvalidOperationException(L("请接回撤销记录对应的显示器。", "Reconnect the monitors used before the restore."));

                using (var shell = DesktopShell.Open())
                    statusLabel.Text = L("已撤销上次恢复。", "Undid the last restore. ") + shell.Restore(undoLayout, current);
                undoLayout = null;
                transitions.UseCurrent(current.Key);
                UpdateMenu(FindLayout(SelectedName));
            }
            catch (Exception error)
            {
                ShowError(L("撤销恢复", "Undo restore"), error);
            }
            finally
            {
                busy = false;
            }
        }

        private void RenameLayout()
        {
            Layout selected = FindLayout(SelectedName);
            if (selected == null || busy)
                return;
            string name = PromptName(L("重命名布局", "Rename layout"), Localization.LayoutName(selected.Name));
            if (name == null || name == Localization.LayoutName(selected.Name))
                return;
            if (IsNameTaken(name, selected))
            {
                MessageBox.Show(this, L("这个布局名称已存在。", "That layout name is already in use."), Text);
                return;
            }
            var updated = new List<Layout>(layouts);
            updated[updated.IndexOf(selected)] = selected.WithName(name);
            SaveLibrary(updated, name, L("布局已重命名。", "Layout renamed."));
        }

        private void DeleteLayout()
        {
            Layout selected = FindLayout(SelectedName);
            if (selected == null || busy)
                return;
            string name = Localization.LayoutName(selected.Name);
            string prompt = string.Format(L("删除布局「{0}」？", "Delete the layout “{0}”?"), name);
            if (MessageBox.Show(this, prompt, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
                != DialogResult.Yes)
                return;
            var updated = new List<Layout>(layouts);
            updated.Remove(selected);
            SaveLibrary(updated, null, L("布局已删除。", "Layout deleted."));
        }

        private void SaveLibrary(List<Layout> updated, string selection, string message)
        {
            try
            {
                store.Save(updated);
                layouts = updated;
                RefreshList(selection);
                RefreshDisplayLabel();
                statusLabel.Text = message;
            }
            catch (Exception error)
            {
                ShowError(L("更新布局", "Update layouts"), error);
            }
        }

        private void ExportLayouts()
        {
            using (var dialog = new SaveFileDialog
            {
                Title = L("导出布局备份", "Export layout backup"),
                Filter = L("布局备份 (*.xml)|*.xml", "Layout backup (*.xml)|*.xml"),
                FileName = "desktop-layouts-backup.xml"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    if (store.IsArchive(dialog.FileName))
                        throw new InvalidOperationException(L("请选择另一个文件作为备份。", "Choose a different file for the backup."));
                    new LayoutStore(dialog.FileName).Save(layouts);
                    statusLabel.Text = L("布局备份已导出。", "Layout backup exported.");
                }
                catch (Exception error)
                {
                    ShowError(L("导出布局", "Export layouts"), error);
                }
            }
        }

        private void ImportLayouts()
        {
            using (var dialog = new OpenFileDialog
            {
                Title = L("导入布局备份", "Import layout backup"),
                Filter = L("布局备份 (*.xml)|*.xml", "Layout backup (*.xml)|*.xml"),
                CheckFileExists = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    if (store.IsArchive(dialog.FileName))
                        throw new InvalidOperationException(L("请选择单独导出的备份文件。", "Choose a separate backup file."));
                    var imported = new LayoutStore(dialog.FileName).Read();
                    if (imported.Count == 0)
                    {
                        statusLabel.Text = L("备份中没有布局。", "The backup contains no layouts.");
                        return;
                    }
                    SaveLibrary(LayoutStore.Merge(layouts, imported), SelectedName,
                        string.Format(L("已导入 {0} 套布局。", "Imported {0} layouts."), imported.Count));
                }
                catch (Exception error)
                {
                    ShowError(L("导入布局", "Import layouts"), error);
                }
            }
        }

        private bool IsNameTaken(string name, Layout except)
        {
            return DefaultNames.Any(value => SameName(value, name)
                    && (except == null || !string.Equals(value, except.Name, StringComparison.OrdinalIgnoreCase)))
                || layouts.Any(layout => layout != except && SameName(layout.Name, name));
        }

        private static bool SameName(string stored, string proposed)
        {
            return string.Equals(stored, proposed, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Localization.LayoutName(stored), proposed, StringComparison.OrdinalIgnoreCase);
        }

        private void LoadStartupOption()
        {
            try
            {
                startupItem.Checked = LoginStartup.IsEnabled(Application.ExecutablePath);
            }
            catch (Exception error)
            {
                startupItem.Enabled = false;
                statusLabel.Text = L("无法读取登录启动设置。", "Could not read the sign-in startup setting.") + " " + error.Message;
            }
        }

        private void ToggleStartup()
        {
            try
            {
                bool enabled = !startupItem.Checked;
                LoginStartup.SetEnabled(Application.ExecutablePath, enabled);
                startupItem.Checked = enabled;
                statusLabel.Text = enabled ? L("登录 Windows 时将启动。", "The app will start at Windows sign-in.")
                    : L("已关闭登录时启动。", "Sign-in startup is off.");
            }
            catch (Exception error)
            {
                ShowError(L("修改登录启动设置", "Change sign-in startup"), error);
            }
        }
    }
}
