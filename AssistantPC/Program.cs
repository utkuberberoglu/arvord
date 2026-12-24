using System.ServiceProcess;

namespace ArvordAI
{
    /// <summary>
    /// One file, its uses by its arguments: none - the window; --service - the Windows service (Windows starts it);
    /// --install "code" and --uninstall - run elevated by the window; --dev - the window with the work inside it, as the
    /// signed-in person, nothing installed (a development machine, a server with a certificate only this person trusts).
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            switch (args)
            {
                case ["--service"]:
                    ServiceBase.Run(new AgentService());
                    return 0;
                case ["--install", var code]:
                    return Installer.Install(code);
                case ["--uninstall"]:
                    return Installer.Uninstall();
                case ["--request", var action]:
                    return Requests.Write(action, null);
                case ["--request", var action, var model]:
                    return Requests.Write(action, model);
            }
            Places.Dev = args.Contains("--dev");
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
            return 0;
        }
    }

    /// <summary>The Windows service: the agent's work from start to stop.</summary>
    internal sealed class AgentService : ServiceBase
    {
        private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(20);
        private CancellationTokenSource? stop;
        private Task? work;

        public AgentService()
        {
            ServiceName = Places.ServiceName;
            CanStop = true;
            CanShutdown = true;
        }

        protected override void OnStart(string[] args)
        {
            stop = new CancellationTokenSource();
            var token = stop.Token;
            work = Task.Run(async () =>
            {
                try
                {
                    using var agent = new Agent(() => Task.Run(Stop));
                    await agent.RunAsync(token);
                }
                catch (Exception e) when (!token.IsCancellationRequested)
                {
                    Log.Write($"The agent stopped unexpectedly: {e}");
                    Environment.Exit(1); // Windows starts the service again
                }
            });
        }

        protected override void OnStop()
        {
            stop?.Cancel();
            try
            {
                work?.Wait(StopWait);
            }
            catch (AggregateException)
            {
                // it ended as it stopped: nothing left to do
            }
        }

        protected override void OnShutdown() => OnStop();
    }
}
