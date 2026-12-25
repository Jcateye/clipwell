using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Documents;
using Clipwell.Core.AI;
using Clipwell.Core.Models;
using Clipwell.Core.Settings;
using Clipwell.Win.Interop;
using Clipwell.Win.Views;

namespace Clipwell.Win.Services;

internal sealed class CopyTranslationService : IDisposable
{
    private readonly SettingsStore _settings;
    private readonly ClipboardMonitorService _monitor;
    private readonly OpenAICompatibleTextAIService _ai;
    private readonly MessageWindow _messages;
    private CancellationTokenSource? _pending;
    private TranslationBubble? _bubble;
    private uint _sequence;
    private uint _skip;
    private DataObject? _translation;
    private DataObject? _original;
    private bool _published;
    private bool _writing;
    private (bool, string, string, bool, string, string, string) _configuration;

    private static uint Sequence => NativeMethods.GetClipboardSequenceNumber();
    private AppSettings Current => _settings.Current;
    private (bool, string, string, bool, string, string, string) Configuration =>
        (CopyTranslation.Enabled(Current), Current.CopySource, Current.CopyTarget, Current.ReverseAutomatically,
            Current.ProAIBaseUrl, Current.ProAIModel, Current.ProAIApiKey);

    public CopyTranslationService(SettingsStore settings, ClipboardMonitorService monitor,
        OpenAICompatibleTextAIService ai, MessageWindow messages)
    {
        _settings = settings;
        _monitor = monitor;
        _ai = ai;
        _messages = messages;
        _configuration = Configuration;
        _skip = Sequence;
        _monitor.Copied += OnCopy;
        _messages.ClipboardUpdated += Changed;
        settings.SettingsChanged += OnSettingsChanged;
    }

    public void ToggleCopy()
    {
        if (!Current.TranslateOnCopy)
        {
            if (!Current.ProEnabled || !Current.ProAIEnabled || !CopyTranslation.ValidEndpoint(Current.ProAIBaseUrl))
            {
                MessageBox.Show("Enable AI and set an HTTPS or local endpoint in Settings → AI.", "CopyAll");
                return;
            }
            if (MessageBox.Show($"Send text you copy to {new Uri(Current.ProAIBaseUrl).Host} for translation until you turn it off? Avoid copying sensitive information. Provider charges may apply.",
                "CopyAll · Translate on Copy", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        }
        _settings.Update(s => s.TranslateOnCopy = !s.TranslateOnCopy);
    }

    public void TogglePaste() => _settings.Update(s => s.PasteTranslation = !s.PasteTranslation);

    private void OnSettingsChanged(object? sender, EventArgs args)
    {
        if (_configuration != Configuration)
        {
            Reset();
            _skip = Sequence;
            _configuration = Configuration;
        }
        else UpdatePaste();
    }

    private void Changed(object? sender, EventArgs args)
    {
        if (!_writing && Sequence != _sequence) Reset();
    }

    private static bool Sensitive() =>
        Clipboard.ContainsFileDropList() || Clipboard.ContainsData("ExcludeClipboardContentFromMonitorProcessing") ||
        Clipboard.ContainsData("CanIncludeInClipboardHistory") || Clipboard.ContainsData("Clipboard Viewer Ignore") ||
        Clipboard.ContainsData("ClipboardOwnerIgnore") || Clipboard.ContainsData("KeePassUnicodeText");

    private async void OnCopy(ParsedClip clip, uint sequence)
    {
        if (!CopyTranslation.Enabled(Current) || !CopyTranslation.ValidEndpoint(Current.ProAIBaseUrl) ||
            sequence == _skip || Sequence != sequence || sequence == 0 || clip.Type == ClipType.Document) return;
        Reset();
        _sequence = sequence;
        var cts = _pending = new CancellationTokenSource();
        var token = cts.Token;
        try
        {
            if (Sensitive()) return;
            var plain = clip.PlainText ?? Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(plain) || (clip.Type == ClipType.Media && clip.PayloadData == null)) return;
            var instruction = CopyTranslation.Instruction(Current, plain);
            if (instruction == null) return;
            var rich = new RichCopy(clip, plain);
            if (Sequence != sequence || token.IsCancellationRequested) return;
            var title = instruction.StartsWith("Detect") ? $"{Current.CopySource} ↔ {Current.CopyTarget}" :
                instruction["Translate from ".Length..].TrimEnd('.').Replace(" into ", " → ");
            var bubble = _bubble = new TranslationBubble(title, rich.Render(rich.Input, true));
            bubble.Closed += (_, _) => { if (_bubble == bubble) _bubble = null; };
            bubble.Show();
            var response = await _ai.TranslateCopyAsync(rich.Input, instruction, token);
            if (token.IsCancellationRequested || Sequence != sequence || !CopyTranslation.Enabled(Current)) return;
            if (string.IsNullOrWhiteSpace(rich.Plain(response))) throw new TextAIException("Empty translation.");
            _bubble?.Finish(rich.Render(response, true));
            _translation = rich.ForPaste(response);
            UpdatePaste();
        }
        catch (Exception) when (token.IsCancellationRequested) { }
        catch (Exception)
        {
            _bubble?.Finish(new Paragraph(new Run("Translation unavailable. Check Settings → AI and test your connection.")));
        }
    }

    private static DataObject? Snapshot()
    {
        var current = Clipboard.GetDataObject();
        if (current == null || Sensitive()) return null;
        var saved = new DataObject();
        foreach (var format in current.GetFormats(false))
        {
            // Only materialize trusted clipboard representations. Never deserialize private objects.
            if (format == DataFormats.Locale || format == DataFormats.OemText) continue;
            if (format != DataFormats.UnicodeText && format != DataFormats.Text && format != DataFormats.Rtf &&
                format != DataFormats.Html && format != DataFormats.StringFormat && format != DataFormats.CommaSeparatedValue)
                return null;
            if (current.GetData(format, false) is not string value) return null;
            saved.SetData(format, value, false);
        }
        return saved.GetFormats(false).Length > 0 ? saved : null;
    }

    private void UpdatePaste()
    {
        if (_translation == null || Sequence != _sequence) return;
        var enable = Current.PasteTranslation && CopyTranslation.Enabled(Current);
        if (enable == _published) return;
        try
        {
            if (enable) _original ??= Snapshot();
            if (_original == null || Sequence != _sequence) return;
            _writing = true;
            Clipboard.SetDataObject(enable ? _translation : _original, true);
            _sequence = Sequence;
            _monitor.MarkOwnWrite(_sequence);
            _published = enable;
            _bubble?.SetPaste(enable);
        }
        catch (Exception ex) when (ex is ExternalException or InvalidOperationException or IOException or ArgumentException) { }
        finally { _writing = false; }
    }

    private void Reset()
    {
        _pending?.Cancel();
        _pending?.Dispose();
        _pending = null;
        _bubble?.Close();
        _translation = null;
        if (_published && _original != null && Sequence == _sequence)
        {
            try
            {
                _writing = true;
                Clipboard.SetDataObject(_original, true);
                _sequence = Sequence;
                _monitor.MarkOwnWrite(_sequence);
            }
            catch (ExternalException) { }
            finally { _writing = false; }
        }
        _original = null;
        _published = false;
    }

    public void Dispose()
    {
        _messages.ClipboardUpdated -= Changed;
        _settings.SettingsChanged -= OnSettingsChanged;
        _monitor.Copied -= OnCopy;
        Reset();
    }
}
