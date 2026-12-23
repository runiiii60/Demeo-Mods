using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

static class Program
{
    // former name of the app, kept: the settings of its users are there
    public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DemeoModsWorkshop");
    // display language of Windows: French, or English for everyone else
    static readonly bool French = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr";
    public static string Lang => French ? "fr" : "en";
    public static string T(string fr, string en) => French ? fr : en;
    public const string Title = "Demeo Workshop";

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (s, e) => Fail(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Fail(e.ExceptionObject as Exception);
        // the WebView2 DLLs are inside the exe
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            var name = new AssemblyName(e.Name).Name;
            // the same DLL loaded twice would give two copies of each type, foreign to each other
            var known = Array.Find(AppDomain.CurrentDomain.GetAssemblies(), x => x.GetName().Name == name);
            var dll = known == null ? Resource("lib/" + name + ".dll") : null;
            return dll == null ? known : Assembly.Load(dll);
        };
        try { Run(); }
        catch (Exception e) { Fail(e); }
    }

    // apart from Main: this method needs the WebView2 DLLs, which AssemblyResolve must be ready to give
    static void Run()
    {
        Application.Run(new MainForm());
    }

    public static byte[] Resource(string name)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            if (s == null) return null;
            var m = new MemoryStream();
            s.CopyTo(m);
            return m.ToArray();
        }
    }

    public static void Fail(Exception e)
    {
        var log = Path.Combine(DataDir, "erreur.txt");
        try { Directory.CreateDirectory(DataDir); File.WriteAllText(log, DateTime.Now + Environment.NewLine + e); }
        catch (IOException) { }
        MessageBox.Show(T("L'atelier a rencontré une erreur :", "The workshop ran into an error:") + "\n\n" + (e == null ? "" : e.Message) + "\n\n" + T("Détail : ", "Details: ") + log,
            Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}

class MainForm : Form
{
    // answered from the exe itself; ".invalid" can never be a real site
    const string Origin = "https://atelier.invalid/";
    const string Csp = "default-src 'self' 'unsafe-inline' data: blob:"; // nothing can leave the app
    readonly WebView2 _web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(0x1e, 0x1e, 0x1e) };

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1;
        // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE: dark title bar; older Windows return an error code and keep theirs
        DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));
    }

    public MainForm()
    {
        Text = Program.Title;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Color.FromArgb(0x1e, 0x1e, 0x1e);
        ClientSize = new Size(1400, 900);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        Controls.Add(_web);
        Bridge.AskSavePath = AskSavePath;
        Load += async (s, e) =>
        {
            try { await Start(); }
            catch (WebView2RuntimeNotFoundException) { AskForRuntime(); Close(); }
            catch (Exception x) { Program.Fail(x); Close(); }
        };
    }

    async Task Start()
    {
        var loaderDir = Path.Combine(Program.DataDir, "loader");
        var loader = Path.Combine(loaderDir, "WebView2Loader.dll");
        var bytes = Program.Resource("lib/WebView2Loader.dll");
        Directory.CreateDirectory(loaderDir);
        if (!File.Exists(loader) || new FileInfo(loader).Length != bytes.Length) File.WriteAllBytes(loader, bytes);
        CoreWebView2Environment.SetLoaderDllFolderPath(loaderDir);

        var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.DataDir, "WebView2"));
        await _web.EnsureCoreWebView2Async(env);
        var core = _web.CoreWebView2;
        core.AddWebResourceRequestedFilter(Origin + "*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (s, e) =>
        {
            var name = Uri.UnescapeDataString(new Uri(e.Request.Uri).AbsolutePath).TrimStart('/');
            var file = Program.Resource("www/" + (name == "" ? "index.html" : name));
            e.Response = file == null
                ? env.CreateWebResourceResponse(null, 404, "Not Found", "")
                : env.CreateWebResourceResponse(new MemoryStream(file), 200, "OK", "Content-Type: " + Mime(name) + "\r\nContent-Security-Policy: " + Csp);
        };
        core.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith(Origin)) { e.Cancel = true; OpenOutside(e.Uri); } };
        core.NewWindowRequested += (s, e) => { e.Handled = true; OpenOutside(e.Uri); };
        // never a page from elsewhere: NavigationStarting refuses them
        core.WebMessageReceived += (s, e) => core.PostWebMessageAsJson(Bridge.Handle(e.TryGetWebMessageAsString()));
        core.Navigate(Origin + "?lang=" + Program.Lang);
    }

    static string Mime(string name)
    {
        switch (Path.GetExtension(name))
        {
            case ".js": return "text/javascript; charset=utf-8";
            case ".css": return "text/css; charset=utf-8";
            case ".json": return "application/json; charset=utf-8";
            case ".woff2": return "font/woff2";
            default: return "text/html; charset=utf-8";
        }
    }

    static void OpenOutside(string url)
    {
        if (url.StartsWith("https://") || url.StartsWith("http://")) Process.Start(url);
    }

    string AskSavePath(string name)
    {
        using (var d = new SaveFileDialog { FileName = name, Filter = Program.T("Mode HouseRules", "HouseRules game mode") + " (*.json)|*.json", DefaultExt = "json" })
            return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
    }

    static void AskForRuntime()
    {
        if (MessageBox.Show(Program.T("Il manque Microsoft Edge WebView2, un composant gratuit de Windows.\n\nOuvrir la page de téléchargement de Microsoft ?",
                "Microsoft Edge WebView2, a free Windows component, is missing.\n\nOpen Microsoft's download page?"),
                Program.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/");
    }
}
