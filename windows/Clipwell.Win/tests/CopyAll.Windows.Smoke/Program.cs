using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Threading;
using Clipwell.Core.AI;
using Clipwell.Core.Data;
using Clipwell.Core.Settings;
using Clipwell.Win.Interop;
using Clipwell.Win.Services;

class Program
{
    [STAThread]
    static int Main()
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") return 2;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            try { await Verify(); app.Shutdown(0); }
            catch (Exception ex) { Console.Error.WriteLine(ex); app.Shutdown(1); }
        };
        return app.Run();
    }

    static async Task Verify()
    {
        var home = Directory.CreateTempSubdirectory().FullName;
        var store = new SettingsStore(Path.Combine(home, "prefs.json"));
        store.Update(s => s.TranslateOnCopy = true);
        using var repo = new ClipRepository(Path.Combine(home, "test.db"));
        using var messages = new MessageWindow();
        var monitor = new ClipboardMonitorService(messages, repo, new PayloadStore(home), store, new ClipboardReader(), new ForegroundAppService());
        var handler = new Responses();
        var ai = new OpenAICompatibleTextAIService(() => new OpenAICompatibleConfig("https://test.invalid/v1", "", "test"), new HttpClient(handler));
        using var service = new CopyTranslationService(store, monitor, ai, messages);
        using var keys = new HotkeyService(messages, store);
        var icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Clipwell;component/Assets/clipwell.ico"));
        if (icon.PixelWidth < 16) throw new Exception("Missing icon.");
        using var tray = new TrayService(store, () => {}, () => {}, () => {}, service.ToggleCopy, service.TogglePaste, () => {});
        Clipboard.SetText("你好");
        for (int i = 0; i < 60 && handler.Count == 0; i++) await Task.Delay(100);
        await Task.Delay(500);
        if (handler.Count != 1 || Clipboard.GetText() != "你好" || Application.Current.Windows.Count < 1)
            throw new Exception("Missing translation bubble or original changed.");
        store.Update(s => s.PasteTranslation = true);
        if (Clipboard.GetText() != "Hello") throw new Exception("Translated paste failed.");
        store.Update(s => s.PasteTranslation = false);
        if (Clipboard.GetText() != "你好") throw new Exception("Original restore failed.");
        store.Update(s => s.PasteTranslation = true);
        Clipboard.SetText("新的内容");
        store.Update(s => s.MonitoringPaused = true);
        if (Clipboard.GetText() != "新的内容") throw new Exception("New copy overwritten.");
        await Task.Delay(400);
        if (handler.Count != 1) throw new Exception("Unexpected extra request.");
        Console.WriteLine("Passed Windows clipboard, bubble, paste, restore and pause checks.");
    }

    sealed class Responses : HttpMessageHandler
    {
        public int Count;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Count++;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            { Content = new StringContent("""{"choices":[{"message":{"content":"Hello"}}]}""") });
        }
    }
}
