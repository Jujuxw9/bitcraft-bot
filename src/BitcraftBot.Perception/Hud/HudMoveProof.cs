using System.Globalization;
using System.Text.RegularExpressions;

namespace BitcraftBot.Perception.Hud;

// 24/12 (D-143) : le personnage a-t-il bougé dans CE jeu, sans le serveur ? Coordonnées « N 8958, E 6747 » sous la mini-carte, lues à l'écran.
// Une lecture ne compte que si elle est lue deux fois de suite : un chiffre mal lu ne doit pas passer pour un pas.
public sealed partial class HudMoveProof
{
    // Un petit pas change les coordonnées de quelques cases ; plus loin, c'est une erreur de lecture.
    public const int MaxStep = 40;

    private (int N, int E)? _last;
    private (int N, int E)? _start;

    public bool Ready => _start is not null;

    // Vrai dès que deux lectures égales de suite diffèrent du départ.
    public bool Read(string? text)
    {
        var at = Parse(text);
        var twice = at is not null && at == _last;
        _last = at;
        if (!twice || at is not { } p)
        {
            return false;
        }
        if (_start is not { } s)
        {
            _start = p;
            return false;
        }
        return p != s && Math.Abs(p.N - s.N) <= MaxStep && Math.Abs(p.E - s.E) <= MaxStep;
    }

    public static (int N, int E)? Parse(string? text) =>
        text is not null && Shape().Match(text) is { Success: true } m
            ? (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)) : null;

    [GeneratedRegex(@"\bN\s*(\d{2,6})\D{1,4}E\s*(\d{2,6})\b")]
    private static partial Regex Shape();
}
