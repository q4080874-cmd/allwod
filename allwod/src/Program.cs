namespace AllWod;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--register-association"))
        {
            FileAssociation.Register();
            var ok = FileAssociation.IsCurrent();
            Console.WriteLine(ok ? "association: registered" : "association: failed");
            Environment.ExitCode = ok ? 0 : 1;
            return;
        }
        if (args.Contains("--verify-runtime"))
        {
            var example = WodDocument.Example(); example.Validate();
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new
            {
                runtime = Environment.Version.ToString(),
                core = typeof(object).Assembly.Location,
                forms = typeof(Form).Assembly.Location,
                instances = example.All().Count(),
                read = example.Read(example.Tree)
            }));
            return;
        }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetDefaultFont(new Font("Microsoft YaHei UI", 9f));
        Loc.Load();
        using (var splash = new Form
        {
            Text = "all wod", StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.None, ClientSize = new Size(250, 90),
            ShowInTaskbar = false, BackColor = SystemColors.Window
        })
        {
            splash.Controls.Add(new Label { Text = "all wod", Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 25f) });
            using var timer = new System.Windows.Forms.Timer { Interval = 650 };
            timer.Tick += (_, _) => { timer.Stop(); splash.Close(); };
            splash.Shown += (_, _) => timer.Start();
            Application.Run(splash);
        }
        Application.Run(new MainForm(args.FirstOrDefault(File.Exists)));
    }
}
