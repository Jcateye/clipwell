using System.Text.RegularExpressions;
using Clipwell.Core.Settings;

namespace Clipwell.Core.AI;

public static class CopyTranslation
{
    public static IReadOnlyList<string> Languages { get; } =
        ["Simplified Chinese", "Traditional Chinese", "English", "Japanese", "Korean",
         "French", "German", "Spanish", "Italian", "Portuguese"];

    public static bool Enabled(AppSettings s) => s.TranslateOnCopy && s.ProEnabled && s.ProAIEnabled && !s.MonitoringPaused;
    public static bool ValidEndpoint(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback));

    public static string? Instruction(AppSettings settings, string text)
    {
        var from = settings.CopySource;
        var to = settings.CopyTarget;
        if (from == to || !Languages.Contains(from) || !Languages.Contains(to) || !text.Any(char.IsLetter)) return null;
        if ((from == "English" && to.EndsWith("Chinese")) || (to == "English" && from.EndsWith("Chinese")))
        {
            var sample = text[..Math.Min(text.Length, 2048)];
            if (Regex.IsMatch(sample, @"[\u3040-\u30ff\uac00-\ud7af]")) return null;
            var han = Regex.Count(sample, @"[\u3400-\u9fff]");
            var english = Regex.Count(sample, "[A-Za-z]+");
            if (han + english == 0) return null;
            if ((han >= english) != from.EndsWith("Chinese"))
            {
                if (!settings.ReverseAutomatically) return null;
                (from, to) = (to, from);
            }
        }
        else if (settings.ReverseAutomatically)
            return $"Detect whether the text is in {from} or {to} and translate it into the other language.";
        return $"Translate from {from} into {to}.";
    }

    public static bool IsReserved(HotkeyDefinition key) =>
        key.Modifiers == 0 || key.Key == 0 ||
        (key.Modifiers == HotkeyDefinition.ModControl && key.Key is 0x43 or 0x56 or 0x58);
}
