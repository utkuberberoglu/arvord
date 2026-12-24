using ArvordAI.Protocol;
using System.ComponentModel;
using System.Diagnostics;
using System.ServiceProcess;

namespace ArvordAI
{
    /// <summary>
    /// The app's one window. Before this computer belongs to a server: paste the code, Connect (Windows asks once for an
    /// administrator's permission; the install runs elevated). After: three lines - the server, the model program, the model -
    /// each with a mark and a plain sentence, read from what the service writes (status.json) every two seconds; Open logs
    /// and Disconnect. Closing the window changes nothing: the service works on. In development (--dev) the work runs here.
    /// </summary>
    internal sealed partial class MainForm : Form
    {
        private static readonly Color Good = Color.FromArgb(0x08, 0x70, 0x00);
        private static readonly Color Busy = Color.FromArgb(0x00, 0x4F, 0xD6);
        private static readonly Color Bad = Color.FromArgb(0xC4, 0x10, 0x10);
        private static readonly Color Muted = Color.FromArgb(0x66, 0x66, 0x66);
        private static readonly TimeSpan ReadEvery = TimeSpan.FromSeconds(2);

        // A label wraps at this many pixels at 100 % - more on a screen whose text Windows makes larger (ScaleWrapping).
        private const int WrapWidth = 520;
        private readonly Panel connectView = new() { Dock = DockStyle.Fill, AutoScroll = true };
        private readonly Panel statusView = new() { Dock = DockStyle.Fill, AutoScroll = true };
        private readonly TableLayoutPanel connectColumn = Column();
        private readonly TableLayoutPanel statusColumn = Column();
        // The person sized the window themselves: it no longer fits itself to what it shows.
        private bool sizedByHand;
        private readonly TextBox codeBox = new() { Dock = DockStyle.Top, Font = new Font("Consolas", 10f) };
        private readonly Button connect = new() { AutoSize = true, Padding = new Padding(12, 4, 12, 4) };
        private readonly Label connectMessage = Words(string.Empty);
        private readonly Label serverLine = Words(string.Empty);
        private readonly Label programLine = Words(string.Empty);
        private readonly Label modelLine = Words(string.Empty);
        private readonly Label summary = Words(string.Empty);
        private readonly Label heading = Words(string.Empty);
        private readonly System.Windows.Forms.Timer reader = new() { Interval = (int)ReadEvery.TotalMilliseconds };
        // The window's fixed words with their keys, said again when the language changes (Retell).
        private readonly List<(Control Control, string Key)> told = [];
        private string toldIn = Texts.English;
        private CancellationTokenSource? devWork;
        private Task? devTask;

        public MainForm()
        {
            Text = Places.Dev ? "Arvord AI (development)" : "Arvord AI";
            // The company's language as the server last said it (English before it did). The fields made before this line said
            // their words in English: toldIn stays English, so the first read of the state says them again (Retell).
            Texts.Use(Settings.Load()?.Language);
            Font = new Font("Segoe UI", 10f);
            StartPosition = FormStartPosition.CenterScreen;
            Padding = new Padding(20);
            BackColor = Color.White;
            BuildConnectView();
            BuildStatusView();
            Controls.Add(statusView);
            Controls.Add(connectView);
            reader.Tick += (_, _) => ShowState();
            // It opens showing all it holds, as large as that is (at most the screen; then it scrolls).
            Load += (_, _) =>
            {
                MinimumSize = new Size(LogicalToDeviceUnits(420), LogicalToDeviceUnits(320));
                ScaleWrapping(this);
                ShowView();
                FitToContent(force: true);
                CenterToScreen();
            };
            // Moving it is no sizing: only a size of its own stops it fitting itself.
            var sizeBefore = Size.Empty;
            ResizeBegin += (_, _) => sizeBefore = Size;
            ResizeEnd += (_, _) => sizedByHand |= Size != sizeBefore;
            FormClosing += (_, _) => StopDevWork();
        }

        // ---- The views --------------------------------------------------------------------------------------------------

        private void BuildConnectView()
        {
            var layout = connectColumn;
            layout.Controls.Add(Told(Heading(string.Empty), "connectTitle"));
            layout.Controls.Add(Told(Words(string.Empty), "connectIntro"));
            Told(connect, "connect");
            layout.Controls.Add(codeBox);
            layout.Controls.Add(connect);
            layout.Controls.Add(connectMessage);
            connectView.Controls.Add(layout);
            AcceptButton = connect;
            connect.Click += async (_, _) => await ConnectAsync();
        }

        private void BuildStatusView()
        {
            var layout = statusColumn;
            layout.Controls.Add(heading);
            heading.Font = new Font(Font.FontFamily, 13f, FontStyle.Bold);
            layout.Controls.Add(serverLine);
            layout.Controls.Add(programLine);
            layout.Controls.Add(modelLine);
            summary.ForeColor = Muted;
            summary.Margin = new Padding(0, 12, 0, 12);
            layout.Controls.Add(summary);
            BuildManagement(layout);
            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, FlowDirection = FlowDirection.LeftToRight };
            var logs = Told(new Button { AutoSize = true, Padding = new Padding(8, 2, 8, 2) }, "openLogs");
            logs.Click += (_, _) => OpenLogs();
            var disconnect = Told(new Button { AutoSize = true, Padding = new Padding(8, 2, 8, 2) }, "disconnect");
            disconnect.Click += async (_, _) => await DisconnectAsync();
            buttons.Controls.Add(logs);
            buttons.Controls.Add(disconnect);
            layout.Controls.Add(buttons);
            statusView.Controls.Add(layout);
        }

        // The connect view until this computer belongs to a server; then the status view.
        private void ShowView()
        {
            var connected = Settings.Load() is not null && (Places.Dev || ServiceInstalled());
            var changed = connectView.Visible == connected;
            connectView.Visible = !connected;
            statusView.Visible = connected;
            if (connected)
            {
                if (Places.Dev)
                    StartDevWork();
                ShowState();
                reader.Start();
            }
            else
            {
                reader.Stop();
                codeBox.Focus();
            }
            if (changed)
                FitToContent(force: false);
        }

        // What the service wrote: three lines and a summary, then (while it works) the management.
        private void ShowState()
        {
            // The service keeps the language the server said in config.json (in development it is this process's own).
            Texts.Use(Settings.Load()?.Language ?? Texts.Language);
            if (toldIn != Texts.Language)
                Retell();
            var state = StatusFile.Read();
            ShowManagement(ShowLines(state) ? state : null);
        }

        // The three lines and the summary; whether the computer works with a server (then it can be managed).
        private bool ShowLines(AgentState? state)
        {
            var server = state?.Server ?? Settings.Load()?.Server ?? Texts.Of("theServer");
            var host = Uri.TryCreate(server, UriKind.Absolute, out var uri) ? uri.Host : server;
            heading.Text = Texts.Of("statusTitle");
            if (!Places.Dev && !ServiceRunning())
            {
                Line(serverLine, Bad, Texts.Of("serviceNotRunning"));
                Line(programLine, Muted, Texts.Of("programNone"));
                Line(modelLine, Muted, Texts.Of("modelNone"));
                summary.Text = Texts.Of("serviceStartsItself");
                return false;
            }
            if (state is null)
            {
                Line(serverLine, Busy, Texts.Of("starting", new { host }));
                Line(programLine, Muted, Texts.Of("programNone"));
                Line(modelLine, Muted, Texts.Of("modelNone"));
                summary.Text = Texts.Of("updatesItself");
                return false;
            }
            if (state.Removed)
            {
                Line(serverLine, Bad, state.LinkProblem ?? Texts.Of("belongsToNone"));
                Line(programLine, Muted, Texts.Of("programNone"));
                Line(modelLine, Muted, Texts.Of("modelNone"));
                summary.Text = Texts.Of("connectAgain");
                return false;
            }

            if (state.Connected)
                Line(serverLine, Good, Texts.Of("connectedTo", new { host }));
            else if (state.LinkProblem is not null)
                Line(serverLine, Bad, Texts.Of("cannotReach", new { host, problem = state.LinkProblem }));
            else
                Line(serverLine, Busy, Texts.Of("connectingTo", new { host }));

            var programDownload = state.Pull is { } p && Agent.IsProgram(p);
            if (state.Ollama is not null)
                Line(programLine, Good, Texts.Of("programRunning", new { version = state.Ollama }));
            else if (programDownload)
                Line(programLine, Busy, Texts.Of("gettingProgram", new { percent = Percent(state.Pull!) }));
            else if (state.Problem is not null)
                Line(programLine, Bad, Texts.Of("programProblem", new { problem = state.Problem }));
            else
                Line(programLine, Busy, Texts.Of("programStarting"));

            if (!state.IsOn)
                Line(modelLine, Muted, Texts.Of("switchedOff"));
            else if (state.Model is null)
                Line(modelLine, Busy, Texts.Of("noModel"));
            else if (state.Pull is { } pull && !programDownload)
                Line(modelLine, Busy, Texts.Of("downloading", new { model = state.Model, percent = Percent(pull) }));
            else if (state.Ready is not null)
                Line(modelLine, Good, Texts.Of("modelReady", new { model = state.Ready }));
            else if (state.Problem is not null && state.Ollama is not null)
                Line(modelLine, Bad, $"{state.Model}: {state.Problem}");
            else
                Line(modelLine, Busy, Texts.Of("gettingReady", new { model = state.Model }));

            summary.Text = state.Connected && state.Ready is not null
                ? Texts.Of("allWell")
                : Texts.Of("working");
            return true;
        }

        private static string Percent(MachinePull pull) =>
            pull.Total > 0
                ? Texts.Of("percentOf", new
                {
                    percent = pull.Completed * 100 / pull.Total,
                    done = (pull.Completed / 1024d / 1024 / 1024).ToString("0.0"),
                    total = (pull.Total / 1024d / 1024 / 1024).ToString("0.0")
                })
                : Texts.Of("percentStarting");

        // ---- Connecting and disconnecting -------------------------------------------------------------------------------

        private async Task ConnectAsync()
        {
            var code = codeBox.Text.Trim();
            if (MachineProtocol.ReadCode(code) is not { } read)
            {
                Say(Texts.Of("notACode"), Bad);
                return;
            }
            connect.Enabled = false;
            Say(Texts.Of("connecting"), Busy);
            try
            {
                if (Places.Dev)
                {
                    var (answer, problem) = await Task.Run(() => Installer.Pair(read.Address, read.Sealed));
                    if (answer is null)
                    {
                        Say(problem ?? Texts.Of("codeRefused"), Bad);
                        return;
                    }
                    Settings.Save(new Config(read.Address, answer.MachineId, answer.Language));
                    Settings.SaveKey(answer.Key);
                    ShowView();
                    return;
                }
                var started = DateTime.UtcNow.AddSeconds(-2);
                var exitCode = await RunElevatedAsync($"--install \"{code}\"");
                var result = File.Exists(Places.InstallResult) && File.GetLastWriteTimeUtc(Places.InstallResult) >= started
                    ? File.ReadAllText(Places.InstallResult).Trim()
                    : null;
                if (exitCode == 0 && result == Installer.Ok)
                {
                    codeBox.Clear();
                    Say(string.Empty, Muted);
                    ShowView();
                }
                else
                {
                    Say(result ?? Texts.Of("installUnfinished"), Bad);
                }
            }
            catch (Win32Exception e) when (e.NativeErrorCode == 1223)
            {
                Say(Texts.Of("permissionNotGivenConnect"), Bad);
            }
            catch (Exception e)
            {
                Say(Texts.Of("connectUnfinished", new { problem = e.Message }), Bad);
            }
            finally
            {
                connect.Enabled = true;
            }
        }

        private async Task DisconnectAsync()
        {
            var server = Settings.Load()?.Server ?? Texts.Of("theServer");
            if (MessageBox.Show(this, Texts.Of("disconnectAsk", new { server }), "Arvord AI", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                if (Places.Dev)
                {
                    StopDevWork();
                    if (Settings.Load() is { } config && Settings.Key() is { } key)
                        await Task.Run(() => Installer.Leave(config, key));
                    Settings.Forget();
                    File.Delete(Places.Status);
                    ShowView();
                    return;
                }
                reader.Stop();
                var exitCode = await RunElevatedAsync("--uninstall");
                if (exitCode == 0)
                {
                    MessageBox.Show(this, Texts.Of("removed"), "Arvord AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Close();
                    return;
                }
                MessageBox.Show(this, Texts.Of("removeUnfinished"), "Arvord AI",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowView();
            }
            catch (Win32Exception e) when (e.NativeErrorCode == 1223)
            {
                ShowView(); // permission not given: nothing changed
            }
        }

        // This program again, as an administrator (Windows asks); its exit code.
        private static async Task<int> RunElevatedAsync(string arguments)
        {
            using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, arguments) { UseShellExecute = true, Verb = "runas" })
                ?? throw new IOException("It did not start.");
            await process.WaitForExitAsync();
            return process.ExitCode;
        }

        // ---- Development: the work in this window ---------------------------------------------------------------------

        private void StartDevWork()
        {
            if (devTask is { IsCompleted: false })
                return;
            devWork = new CancellationTokenSource();
            var token = devWork.Token;
            devTask = Task.Run(async () =>
            {
                using var agent = new Agent(() => devWork?.Cancel());
                try
                {
                    await agent.RunAsync(token);
                }
                catch (Exception e) when (!token.IsCancellationRequested)
                {
                    Log.Write($"The agent stopped: {e}");
                }
            });
        }

        private void StopDevWork()
        {
            devWork?.Cancel();
            try
            {
                devTask?.Wait(TimeSpan.FromSeconds(10));
            }
            catch (AggregateException)
            {
                // it ended as it stopped
            }
        }

        // ---- Small parts ------------------------------------------------------------------------------------------------

        private static void OpenLogs()
        {
            Directory.CreateDirectory(Places.Logs);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Places.Logs}\"") { UseShellExecute = true });
        }

        private static bool ServiceInstalled() => ServiceController.GetServices().Any(s => s.ServiceName == Places.ServiceName);

        private static bool ServiceRunning()
        {
            try
            {
                using var service = new ServiceController(Places.ServiceName);
                return service.Status == ServiceControllerStatus.Running;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private void Say(string text, Color color)
        {
            connectMessage.Text = text;
            connectMessage.ForeColor = color;
        }

        private static void Line(Label label, Color color, string text)
        {
            var mark = color == Good ? "✓" : color == Bad ? "✗" : color == Busy ? "…" : "·";
            label.Text = $"{mark}  {text}";
            label.ForeColor = color == Muted ? Muted : color;
        }

        private static TableLayoutPanel Column() => new()
        {
            ColumnCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            GrowStyle = TableLayoutPanelGrowStyle.AddRows
        };

        // The window takes the size of what it shows - all of it, up to the screen's working area (then the view scrolls) -
        // when it opens and when what it shows changed, unless the person sized it themselves (force: when it opens).
        private void FitToContent(bool force)
        {
            if (WindowState != FormWindowState.Normal || (sizedByHand && !force))
                return;
            var column = connectView.Visible ? connectColumn : statusColumn;
            column.PerformLayout();
            var wanted = column.GetPreferredSize(Size.Empty);
            var area = Screen.FromControl(this).WorkingArea;
            var chrome = Size - ClientSize;
            var room = LogicalToDeviceUnits(8);
            var width = Math.Min(wanted.Width + Padding.Horizontal + SystemInformation.VerticalScrollBarWidth + room, area.Width - chrome.Width);
            var height = Math.Min(wanted.Height + Padding.Vertical + room, area.Height - chrome.Height);
            ClientSize = new Size(Math.Max(width, MinimumSize.Width - chrome.Width), Math.Max(height, MinimumSize.Height - chrome.Height));
            Location = new Point(Math.Max(area.Left, Math.Min(Left, area.Right - Width)), Math.Max(area.Top, Math.Min(Top, area.Bottom - Height)));
        }

        // Labels that wrap do so at WrapWidth at 100 %, more where Windows makes text larger.
        private void ScaleWrapping(Control root)
        {
            foreach (Control control in root.Controls)
            {
                if (control is Label { MaximumSize.Width: WrapWidth } label)
                    label.MaximumSize = new Size(LogicalToDeviceUnits(WrapWidth), 0);
                ScaleWrapping(control);
            }
        }

        private static Label Heading(string text) => Copyable(new()
        {
            Text = text,
            AutoSize = true,
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 8)
        });

        private static Label Words(string text) => Copyable(new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(WrapWidth, 0),
            Margin = new Padding(0, 4, 0, 4)
        });

        // What the window says can be copied (owner, 2026-12-04: a problem's sentence is pasted to whoever helps): a right
        // click on any text offers that text, or everything the window shows now, top to bottom.
        private static Label Copyable(Label label)
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add(Texts.Of("copy"), null, (_, _) => Put(label.Text));
            menu.Items.Add(Texts.Of("copyAll"), null, (_, _) => Put(label.FindForm() is { } form ? ShownText(form) : label.Text));
            label.ContextMenuStrip = menu;
            return label;
        }

        // A fixed word of the window: said now, and again by Retell when the language changes.
        private T Told<T>(T control, string key) where T : Control
        {
            told.Add((control, key));
            control.Text = Texts.Of(key);
            return control;
        }

        // The language changed (the server said another): the fixed words, the copy menus and the hint in the model box are
        // said again; the changing lines are said anew on every read anyway.
        private void Retell()
        {
            toldIn = Texts.Language;
            foreach (var (control, key) in told)
                control.Text = Texts.Of(key);
            otherModel.PlaceholderText = Texts.Of("otherPlaceholder");
            void Menus(Control parent)
            {
                foreach (Control control in parent.Controls)
                {
                    if (control.ContextMenuStrip is { Items.Count: 2 } menu)
                    {
                        menu.Items[0].Text = Texts.Of("copy");
                        menu.Items[1].Text = Texts.Of("copyAll");
                    }
                    Menus(control);
                }
            }
            Menus(this);
            drawnRows = string.Empty; // the model rows say their states again
            FitToContent(force: false);
        }

        private static void Put(string text)
        {
            if (!string.IsNullOrWhiteSpace(text))
                Clipboard.SetText(text.Trim());
        }

        // Every visible text of the window, in the order it is laid out (labels, buttons' words left out).
        private static string ShownText(Control root)
        {
            var lines = new List<string>();
            void Walk(Control parent)
            {
                foreach (var control in parent.Controls.Cast<Control>().Where(c => c.Visible).OrderBy(c => c.Top).ThenBy(c => c.Left))
                {
                    if (control is Label label && !string.IsNullOrWhiteSpace(label.Text))
                        lines.Add(label.Text.Trim());
                    Walk(control);
                }
            }
            Walk(root);
            return string.Join(Environment.NewLine, lines);
        }
    }
}
