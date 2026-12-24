using ArvordAI.Protocol;
using System.ComponentModel;

namespace ArvordAI
{
    /// <summary>
    /// The window's management (user decision 2026-11-07): the assistant's switch and its model - install a suggested one or
    /// any other of the Ollama library by its name, remove one. Every change is a request to the server (Requests; Windows
    /// asks for an administrator's permission) and comes back as the service's state, so this window and the page in
    /// Administration → Assistant always show the same. The rows are drawn again only when what they say changed.
    /// </summary>
    internal sealed partial class MainForm
    {
        private static readonly Color Frame = Color.FromArgb(0xD6, 0xD6, 0xD6);
        // A column with a frame drawn round it (not a GroupBox: a docked box inside it is not measured, so the window would
        // not fit what it holds). Nothing in it is docked: each part is as large as it needs.
        private readonly TableLayoutPanel management = Column();
        private readonly Label switchLine = Words(string.Empty);
        private readonly Button switchButton = new() { AutoSize = true, Padding = new Padding(8, 2, 8, 2) };
        private readonly TableLayoutPanel modelRows = new() { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
        private readonly TextBox otherModel = new() { Width = 220, PlaceholderText = Texts.Of("otherPlaceholder"), Margin = new Padding(0, 5, 8, 4) };
        private readonly Button installOther = new() { AutoSize = true, Padding = new Padding(8, 2, 8, 2) };
        private readonly Label notice = Words(string.Empty);
        private string drawnRows = string.Empty;
        private string drawnShape = string.Empty;
        private string? localNotice;
        private bool asking;
        private bool currentIsOn = true;

        /// <summary>A model's row: what it is, what it is doing here, and what can be done with it.</summary>
        private sealed record ModelRow(string Name, string Facts, string Status, bool CanInstall, bool CanRemove, bool InUse)
        {
            public string Key => $"{Name}|{Status}|{CanInstall}|{CanRemove}";
        }

        private void BuildManagement(TableLayoutPanel layout)
        {
            management.Padding = new Padding(14, 10, 14, 10);
            management.Margin = new Padding(0, 0, 0, 12);
            management.Visible = false;
            management.Paint += (_, e) =>
            {
                using var pen = new Pen(Frame);
                e.Graphics.DrawRectangle(pen, 0, 0, management.Width - 1, management.Height - 1);
            };
            management.Resize += (_, _) => management.Invalidate();

            Told(installOther, "install");
            var manage = Told(Words(string.Empty), "manage");
            manage.Font = new Font(Font, FontStyle.Bold);
            manage.Margin = new Padding(0, 0, 0, 4);
            management.Controls.Add(manage);
            var switchRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
            switchLine.Margin = new Padding(0, 8, 12, 4);
            switchRow.Controls.Add(switchLine);
            switchRow.Controls.Add(switchButton);
            management.Controls.Add(switchRow);

            var title = Told(Words(string.Empty), "model");
            title.Font = new Font(Font, FontStyle.Bold);
            title.Margin = new Padding(0, 12, 0, 4);
            management.Controls.Add(title);
            modelRows.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            modelRows.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            management.Controls.Add(modelRows);

            var otherLabel = Told(Words(string.Empty), "otherModel");
            otherLabel.Margin = new Padding(0, 10, 0, 2);
            management.Controls.Add(otherLabel);
            var otherRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
            otherRow.Controls.Add(otherModel);
            otherRow.Controls.Add(installOther);
            management.Controls.Add(otherRow);

            notice.ForeColor = Bad;
            notice.Visible = false;
            management.Controls.Add(notice);
            var hint = Told(Words(string.Empty), "changeHint");
            hint.ForeColor = Muted;
            hint.Margin = new Padding(0, 10, 0, 0);
            management.Controls.Add(hint);
            layout.Controls.Add(management);

            switchButton.Click += async (_, _) => await RequestAsync(currentIsOn ? Requests.Off : Requests.On, null, null);
            installOther.Click += async (_, _) =>
            {
                var name = otherModel.Text.Trim();
                if (!Requests.IsName(name))
                {
                    localNotice = Texts.Of("typeModelName");
                    ShowState();
                    return;
                }
                await RequestAsync(Requests.Choose, name, null);
                otherModel.Clear();
            };
        }

        private void ShowManagement(AgentState? state)
        {
            management.Visible = state is not null;
            if (state is not null)
            {
                currentIsOn = state.IsOn;
                switchLine.Text = Texts.Of(state.IsOn ? "assistantOn" : "assistantOff");
                switchButton.Text = Texts.Of(asking ? "asking" : state.IsOn ? "turnOff" : "turnOn");
                switchButton.Enabled = installOther.Enabled = otherModel.Enabled = !asking;
                notice.Text = localNotice ?? state.Notice ?? string.Empty;
                notice.Visible = notice.Text.Length > 0;
                DrawRows(state);
            }
            // What it shows grew or shrank: the window fits it again (Visible is not read back: it is false while the
            // window itself is not shown yet).
            var shape = $"{state is not null}|{drawnRows}|{notice.Text.Length > 0}";
            if (shape == drawnShape)
                return;
            drawnShape = shape;
            FitToContent(force: false);
        }

        private void DrawRows(AgentState state)
        {
            var rows = RowsOf(state);
            var signature = string.Join(";", rows.Select(r => r.Key)) + (asking ? "!" : string.Empty);
            if (signature == drawnRows)
                return;
            drawnRows = signature;
            modelRows.SuspendLayout();
            modelRows.Controls.Clear();
            modelRows.RowStyles.Clear();
            modelRows.RowCount = 0;
            foreach (var row in rows)
            {
                var about = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 16, 6) };
                var name = Words(row.Name);
                name.Font = new Font(Font, FontStyle.Bold);
                name.Margin = new Padding(0);
                about.Controls.Add(name);
                if (row.Facts.Length > 0)
                {
                    var facts = Words(row.Facts);
                    facts.ForeColor = Muted;
                    facts.Margin = new Padding(0);
                    about.Controls.Add(facts);
                }
                if (row.Status.Length > 0)
                {
                    var status = Words(row.Status);
                    status.ForeColor = row.InUse ? Good : Muted;
                    status.Margin = new Padding(0);
                    about.Controls.Add(status);
                }
                var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 6) };
                if (row.CanInstall)
                    actions.Controls.Add(Action(Texts.Of("install"), () => RequestAsync(Requests.Choose, row.Name, null)));
                if (row.CanRemove)
                    actions.Controls.Add(Action(Texts.Of("remove"), () => RequestAsync(Requests.Remove, row.Name, row.InUse
                        ? Texts.Of("removeInUseAsk", new { model = row.Name })
                        : null)));
                var index = modelRows.RowCount++;
                modelRows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                modelRows.Controls.Add(about, 0, index);
                modelRows.Controls.Add(actions, 1, index);
            }
            ScaleWrapping(modelRows);
            modelRows.ResumeLayout();
        }

        // The suggested models, then any other on its disk or chosen: each with what it is doing here and what can be done.
        private static List<ModelRow> RowsOf(AgentState state)
        {
            var suggested = state.Suggested ?? [];
            var disk = state.Models ?? [];
            var pull = state.Pull is { } p && !Agent.IsProgram(p) ? p : null;
            ModelRow Row(string name, string facts, bool fits)
            {
                var inUse = ModelNames.Same(name, state.Model);
                var onDisk = disk.Any(d => ModelNames.Same(d.Name, name));
                var status = inUse
                    ? ModelNames.Same(state.Ready, name) ? Texts.Of("inUse")
                        : pull is not null && ModelNames.Same(pull.Model, name) ? Texts.Of("downloadingPercent", new { percent = Percent(pull) })
                        : !state.IsOn ? Texts.Of("chosenTurnOn")
                        : Texts.Of("gettingReadyShort")
                    : onDisk ? Texts.Of("onComputer")
                    : !fits ? Texts.Of("needsMemory")
                    : string.Empty;
                return new ModelRow(name, facts, status, CanInstall: !inUse && (fits || onDisk), CanRemove: inUse || onDisk, inUse);
            }
            var rows = suggested.Select(s => Row(s.Name, $"{s.SizeGb:0.#} GB · {s.Note}", s.Fits)).ToList();
            rows.AddRange(disk.Where(d => !rows.Any(r => ModelNames.Same(r.Name, d.Name))).Select(d => Row(d.Name, $"{d.SizeGb:0.#} GB", true)));
            if (state.Model is { } chosen && !rows.Any(r => ModelNames.Same(r.Name, chosen)))
                rows.Add(Row(chosen, string.Empty, true));
            return rows;
        }

        // One change, as a request (Windows asks for an administrator's permission; in development it is written here).
        private async Task RequestAsync(string action, string? model, string? confirm)
        {
            if (asking)
                return;
            if (confirm is not null && MessageBox.Show(this, confirm, "Arvord AI", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            asking = true;
            localNotice = null;
            ShowState();
            try
            {
                var exitCode = Places.Dev
                    ? Requests.Write(action, model)
                    : await RunElevatedAsync(model is null ? $"--request {action}" : $"--request {action} \"{model}\"");
                if (exitCode != 0)
                    localNotice = Texts.Of("changeNotSent");
            }
            catch (Win32Exception e) when (e.NativeErrorCode == 1223)
            {
                localNotice = Texts.Of("permissionNotGiven");
            }
            finally
            {
                asking = false;
                ShowState();
            }
        }

        private Button Action(string text, Func<Task> run)
        {
            var button = new Button { Text = text, AutoSize = true, Padding = new Padding(6, 0, 6, 0), Enabled = !asking };
            button.Click += async (_, _) => await run();
            return button;
        }
    }
}
