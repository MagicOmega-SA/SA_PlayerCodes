using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SA_PlayerCodes
{
    internal sealed class MonitorWindow : Form
    {
        private const int RoomView = 3;
        private const int NoteColumn = 3;
        private readonly PlayerCodeMonitor monitor;
        private readonly PlayerLists lists;
        private readonly string logPath;
        private readonly Timer timer;
        private readonly HostedRoom room = new HostedRoom();
        private readonly NotifyIcon notifications = new NotifyIcon { Icon = SystemIcons.Application, Text = "SA_PlayerCodes" };
        private bool hasPolled;
        private KeyValuePair<string, string>[] recordsSnapshot;
        private readonly DataGridView grid = new DataGridView();
        private readonly TabControl view = new TabControl { Dock = DockStyle.Fill };
        private readonly ComboBox matchBy = new ComboBox();
        private readonly TextBox search = new TextBox();
        private readonly Button refresh = new Button { Text = "刷新", AutoSize = true };
        private readonly Button allow = new Button { Text = "加入白名单", AutoSize = true };
        private readonly Button block = new Button { Text = "加入黑名单", AutoSize = true };
        private readonly Button remove = new Button { Text = "移出名单", AutoSize = true };
        private readonly Button editNote = new Button { Text = "编辑备注…", AutoSize = true, Visible = false };
        private readonly ComboBox entryType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 105 };
        private readonly TextBox entryValue = new TextBox { Width = 185, AccessibleName = "要添加的玩家 ID 或机器码" };
        private readonly Button addEntry = new Button { AutoSize = true, Enabled = false };
        private readonly Label entryFeedback = new Label { AutoSize = true, Margin = new Padding(7, 7, 0, 0) };
        private readonly ToolStripStatusLabel count = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel status = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel roomStatus = new ToolStripStatusLabel();

        internal MonitorWindow(PlayerCodeMonitor monitor, PlayerLists lists, string logPath)
        {
            this.monitor = monitor;
            this.lists = lists;
            this.logPath = logPath;
            Text = "玩家记录 · SA_PlayerCodes";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(920, 560);
            MinimumSize = new Size(760, 400);
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.FromArgb(243, 246, 250);

            foreach (string title in new[] { "全部记录", "白名单", "黑名单", "我的房间" })
                view.TabPages.Add(new TabPage(title) { BackColor = BackColor, Padding = new Padding(8) });
            matchBy.DropDownStyle = ComboBoxStyle.DropDownList;
            matchBy.Items.AddRange(new object[] { "按玩家 ID", "按机器码" });
            matchBy.SelectedIndex = 0;
            matchBy.Width = 105;
            search.Width = 160;
            search.AccessibleName = "搜索玩家 ID 或机器码";

            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 2, 0, 6),
                WrapContents = false
            };
            toolbar.Controls.AddRange(new Control[] {
                refresh,
                new Label { Text = "搜索", AutoSize = true, Margin = new Padding(3, 7, 3, 0) },
                search, matchBy, allow, block, remove, editNote
            });

            entryType.Items.AddRange(new object[] { "玩家 ID", "机器码" });
            entryType.SelectedIndex = 0;
            entryType.AccessibleName = "条目类型";
            var editor = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 0, 0, 6),
                WrapContents = true, Visible = false
            };
            editor.Controls.AddRange(new Control[] {
                new Label { Text = "手动添加", AutoSize = true, Margin = new Padding(3, 7, 3, 0) },
                entryType, entryValue, addEntry, entryFeedback
            });

            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.MultiSelect = false;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.RowTemplate.Height = 30;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(246, 249, 253);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(222, 234, 251);
            grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(24, 42, 71);
            grid.Columns.Add("player", "玩家 ID");
            grid.Columns.Add("code", "机器码");
            grid.Columns.Add("list", "名单状态");
            grid.Columns.Add("note", "备注");
            grid.Columns[2].FillWeight = 55;
            grid.Columns[NoteColumn].FillWeight = 140;
            grid.Columns[NoteColumn].Visible = false;
            grid.Columns[NoteColumn].HeaderCell.ToolTipText = "双击备注单元格可编辑";
            foreach (DataGridViewColumn column in grid.Columns)
                column.SortMode = DataGridViewColumnSortMode.NotSortable;

            var strip = new StatusStrip { SizingGrip = false, ShowItemToolTips = true };
            status.Spring = true;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.ToolTipText = logPath;
            strip.Items.AddRange(new ToolStripItem[] { status, roomStatus, count });

            var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            content.Controls.Add(toolbar, 0, 0);
            content.Controls.Add(editor, 0, 1);
            content.Controls.Add(grid, 0, 2);
            view.TabPages[0].Controls.Add(content);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12, 8, 12, 4) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(view, 0, 0);
            layout.Controls.Add(strip, 0, 1);
            Controls.Add(layout);

            view.SelectedIndexChanged += (sender, args) =>
            {
                if (view.SelectedTab == null)
                    return;
                view.SelectedTab.Controls.Add(content);
                editor.Visible = CurrentList != PlayerList.None;
                addEntry.Text = CurrentList == PlayerList.Allow ? "添加到白名单" : "添加到黑名单";
                entryValue.Clear();
                entryFeedback.Text = "";
                RefreshRows();
            };
            matchBy.SelectedIndexChanged += (sender, args) => UpdateButtons();
            search.TextChanged += (sender, args) => RefreshRows();
            refresh.Click += (sender, args) => LoadAllRecords();
            grid.SelectionChanged += (sender, args) => UpdateButtons();
            grid.CellDoubleClick += (sender, args) =>
            {
                if (args.RowIndex >= 0 && args.ColumnIndex == NoteColumn)
                    EditSelectedNote();
            };
            allow.Click += (sender, args) => SetSelected(PlayerList.Allow);
            block.Click += (sender, args) => SetSelected(PlayerList.Block);
            remove.Click += (sender, args) => SetSelected(PlayerList.None);
            editNote.Click += (sender, args) => EditSelectedNote();
            entryType.SelectedIndexChanged += (sender, args) => entryFeedback.Text = "";
            entryValue.TextChanged += (sender, args) =>
            {
                addEntry.Enabled = !string.IsNullOrWhiteSpace(entryValue.Text);
                entryFeedback.Text = "";
            };
            entryValue.KeyDown += (sender, args) =>
            {
                if (args.KeyCode == Keys.Enter && addEntry.Enabled)
                {
                    args.SuppressKeyPress = true;
                    AddManualEntry();
                }
            };
            addEntry.Click += (sender, args) => AddManualEntry();

            timer = new Timer { Interval = 1000 };
            timer.Tick += (sender, args) => Poll();
            Shown += (sender, args) =>
            {
                notifications.Visible = true;
                LoadAllRecords();
                timer.Start();
            };
        }

        private PlayerList CurrentList
        {
            get
            {
                if (view.SelectedIndex == (int)PlayerList.Allow || view.SelectedIndex == (int)PlayerList.Block)
                    return (PlayerList)view.SelectedIndex;
                return PlayerList.None;
            }
        }

        private void LoadAllRecords()
        {
            Poll();
            recordsSnapshot = monitor.GetRecords();
            RefreshRows();
        }

        private void Poll()
        {
            try
            {
                long revision = room.Revision;
                string channel = room.Channel;
                string[] previous = GetBlockedPlayers();
                monitor.Poll(room);
                if (room.Revision != revision && view.SelectedIndex == RoomView)
                    RefreshRows();
                string[] blocked = GetBlockedPlayers();
                UpdateRoomStatus(blocked);
                if (hasPolled && notifications.Visible)
                {
                    var newBlocked = string.Equals(room.Channel, channel, StringComparison.OrdinalIgnoreCase)
                        ? blocked.Except(previous, StringComparer.OrdinalIgnoreCase) : blocked;
                    string[] names = newBlocked.Union(room.GetJoinedPlayers()
                        .Where(player => lists.GetStatus(player.Key, player.Value) == PlayerList.Block)
                        .Select(player => player.Key), StringComparer.OrdinalIgnoreCase).ToArray();
                    if (names.Length > 0)
                        notifications.ShowBalloonTip(4500, "我的房间 · 黑名单", string.Join("、", names), ToolTipIcon.Warning);
                }
                hasPolled = true;
                status.Text = File.Exists(logPath) ? "正在监测 client.log" : "等待 client.log";
                status.ToolTipText = logPath;
            }
            catch (IOException error) { ShowReadError(error); }
            catch (UnauthorizedAccessException error) { ShowReadError(error); }
        }

        private void ShowReadError(Exception error)
        {
            hasPolled = false;
            if (view.SelectedIndex == RoomView)
                RefreshRows();
            UpdateRoomStatus(GetBlockedPlayers());
            status.Text = "读取或写入失败，将重试";
            status.ToolTipText = error.Message;
        }

        private string[] GetBlockedPlayers()
        {
            return room.GetPlayers().Where(player => lists.GetStatus(player.Key, player.Value) == PlayerList.Block)
                .Select(player => player.Key).ToArray();
        }

        private void UpdateRoomStatus(string[] blocked)
        {
            roomStatus.ForeColor = blocked.Length > 0 ? Color.Maroon : SystemColors.ControlText;
            roomStatus.Text = room.Channel == null ? "未检测到自建房间"
                : blocked.Length > 0 ? "我的房间 · 黑名单 " + blocked.Length + " 人" : "我的房间 · 已检测到";
            roomStatus.ToolTipText = blocked.Length > 0 ? string.Join("、", blocked) : room.Channel;
        }

        private void RefreshRows()
        {
            string selectedId = SelectedValue(0);
            string selectedCode = SelectedValue(1);
            int firstVisible = grid.FirstDisplayedScrollingRowIndex;
            string query = search.Text.Trim();
            grid.SuspendLayout();
            try
            {
                grid.Rows.Clear();
                grid.Columns[NoteColumn].Visible = CurrentList != PlayerList.None;
                if (view.SelectedIndex == 0)
                {
                    foreach (var record in recordsSnapshot ?? Enumerable.Empty<KeyValuePair<string, string>>())
                        AddRow(record.Key, record.Value, lists.GetStatus(record.Key, record.Value), query);
                }
                else if (view.SelectedIndex == RoomView)
                {
                    foreach (var player in room.GetPlayers())
                        AddRow(player.Key, player.Value ?? "", lists.GetStatus(player.Key, player.Value), query);
                }
                else
                {
                    PlayerList list = CurrentList;
                    foreach (var entry in lists.GetEntries(list))
                        AddRow(entry.Key == MatchBy.PlayerId ? entry.Value : "",
                            entry.Key == MatchBy.MachineCode ? entry.Value : "", list, query,
                            lists.GetNote(entry.Key, entry.Value));
                }
                grid.ClearSelection();
                foreach (DataGridViewRow row in grid.Rows)
                {
                    if ((string)row.Cells[0].Value == selectedId && (string)row.Cells[1].Value == selectedCode)
                    {
                        grid.CurrentCell = row.Cells[0];
                        row.Selected = true;
                        break;
                    }
                }
                if (grid.Rows.Count > 0 && firstVisible >= 0)
                    grid.FirstDisplayedScrollingRowIndex = Math.Min(firstVisible, grid.Rows.Count - 1);
            }
            finally
            {
                grid.ResumeLayout();
            }
            count.Text = view.SelectedIndex == 0 && recordsSnapshot == null
                ? "点击「刷新」载入本地记录" : grid.Rows.Count + " 条";
            UpdateButtons();
        }

        private void AddRow(string id, string code, PlayerList list, string query, string note = "")
        {
            if (id.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                code.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                return;
            string label;
            if (list == PlayerList.Block)
                label = "黑名单";
            else if (view.SelectedIndex == RoomView && code.Length == 0)
                label = "机器码待识别";
            else if (list == PlayerList.Allow)
                label = "白名单";
            else
                label = view.SelectedIndex == RoomView ? "未命中黑名单" : "未标记";
            int index = grid.Rows.Add(id, code, label, note);
            grid.Rows[index].Cells[NoteColumn].ToolTipText = note;
            if (list == PlayerList.Block)
                grid.Rows[index].Cells[2].Style.ForeColor = Color.Maroon;
            else if (list == PlayerList.Allow)
                grid.Rows[index].Cells[2].Style.ForeColor = Color.DarkGreen;
        }

        private string SelectedValue(int column)
        {
            return grid.SelectedRows.Count == 1 ? (string)grid.SelectedRows[0].Cells[column].Value : null;
        }

        private void UpdateButtons()
        {
            PlayerList list = CurrentList;
            refresh.Visible = view.SelectedIndex == 0;
            matchBy.Visible = list == PlayerList.None;
            allow.Visible = list != PlayerList.Allow;
            block.Visible = list != PlayerList.Block;
            editNote.Visible = list != PlayerList.None;
            allow.Text = list == PlayerList.Block ? "转入白名单" : "加入白名单";
            block.Text = list == PlayerList.Allow ? "转入黑名单" : "加入黑名单";
            MatchBy match;
            string value;
            bool selected = TryGetSelected(out match, out value);
            PlayerList current = selected ? lists.GetEntry(match, value) : PlayerList.None;
            allow.Enabled = selected && current != PlayerList.Allow;
            block.Enabled = selected && current != PlayerList.Block;
            remove.Enabled = current != PlayerList.None;
            editNote.Enabled = list != PlayerList.None && current == list;
            remove.Text = current == PlayerList.Allow ? "移出白名单"
                : current == PlayerList.Block ? "移出黑名单" : "移出名单";
        }

        private bool TryGetSelected(out MatchBy match, out string value)
        {
            string id = SelectedValue(0);
            string code = SelectedValue(1);
            match = CurrentList == PlayerList.None ? (MatchBy)matchBy.SelectedIndex
                : string.IsNullOrEmpty(id) ? MatchBy.MachineCode : MatchBy.PlayerId;
            value = match == MatchBy.PlayerId ? id : code;
            return !string.IsNullOrEmpty(value);
        }

        private void SetSelected(PlayerList list)
        {
            MatchBy match;
            string value;
            if (TryGetSelected(out match, out value))
                SaveEntry(match, value, list);
        }

        private void EditSelectedNote()
        {
            MatchBy match;
            string value;
            if (CurrentList == PlayerList.None || !TryGetSelected(out match, out value))
                return;

            using (var dialog = new Form
            {
                Text = "编辑备注", StartPosition = FormStartPosition.CenterParent, Font = Font,
                ClientSize = new Size(480, 120), AutoScaleMode = AutoScaleMode.Font,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                ShowInTaskbar = false
            })
            {
                var label = new Label
                {
                    Text = (match == MatchBy.PlayerId ? "玩家 ID · " : "机器码 · ") + value,
                    Dock = DockStyle.Fill, AutoEllipsis = true
                };
                var input = new TextBox { Text = lists.GetNote(match, value), Dock = DockStyle.Fill, AccessibleName = "备注" };
                var save = new Button { Text = "保存", AutoSize = true };
                var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
                var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
                buttons.Controls.AddRange(new Control[] { cancel, save });
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12, 10, 12, 6) };
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.Controls.Add(label, 0, 0);
                layout.Controls.Add(input, 0, 1);
                layout.Controls.Add(buttons, 0, 2);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                dialog.ActiveControl = input;
                save.Click += (sender, args) =>
                {
                    try
                    {
                        lists.SetNote(match, value, input.Text);
                        dialog.DialogResult = DialogResult.OK;
                    }
                    catch (IOException error) { ShowWriteError(error, dialog); }
                    catch (UnauthorizedAccessException error) { ShowWriteError(error, dialog); }
                    catch (ArgumentException error) { ShowWriteError(error, dialog); }
                };
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    RefreshRows();
            }
        }

        private void AddManualEntry()
        {
            PlayerList list = CurrentList;
            if (list == PlayerList.None)
                return;
            MatchBy match = (MatchBy)entryType.SelectedIndex;
            string value = PlayerLists.NormalizeEntry(match, entryValue.Text);
            entryFeedback.ForeColor = Color.Maroon;
            if (value == null)
            {
                entryFeedback.Text = match == MatchBy.PlayerId
                    ? "请输入有效的玩家 ID（不含空格）"
                    : "请输入 MO.XXXXXX 或 CNCNET.XXXXXX";
                return;
            }
            PlayerList previous = lists.GetEntry(match, value);
            if (previous == list)
            {
                entryFeedback.Text = "该条目已在当前名单";
                return;
            }
            if (!SaveEntry(match, value, list))
                return;

            entryValue.Clear();
            entryFeedback.ForeColor = Color.DarkGreen;
            entryFeedback.Text = previous == PlayerList.None ? "已添加" : "已从另一名单转入";
            entryValue.Focus();
        }

        private bool SaveEntry(MatchBy match, string value, PlayerList list)
        {
            try
            {
                lists.Set(match, value, list);
                RefreshRows();
                UpdateRoomStatus(GetBlockedPlayers());
                return true;
            }
            catch (IOException error) { ShowWriteError(error); }
            catch (UnauthorizedAccessException error) { ShowWriteError(error); }
            return false;
        }

        private void ShowWriteError(Exception error, IWin32Window owner = null)
        {
            MessageBox.Show(owner ?? this, error.Message, "名单未保存", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer?.Dispose();
                notifications.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
