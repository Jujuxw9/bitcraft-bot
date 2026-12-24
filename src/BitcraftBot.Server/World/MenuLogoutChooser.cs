namespace BitcraftBot.Server.World;

// 24/12 (D-143) : quitter la partie par le menu Options du jeu (OptionsMainPage.cs, SettingsLogoutInsetOverlay.cs). Textes exacts du code du jeu,
// jamais vus en capture : tout ce qui n'est pas lu exactement = aucun clic. « Exit to Desktop » fermerait le jeu : jamais choisi.
public static class MenuLogoutChooser
{
    // Bouton Options du HUD : le dernier à droite en bas (1920 × 1080).
    public static readonly (int X, int Y) OptionsButton = (1884, 1044);

    // De haut en bas ; la même ligne lue deux fois (texte clair, puis foncé) ne compte qu'une fois.
    private static List<(GetUpChooser.Word Word, string Text)> Read(IReadOnlyList<GetUpChooser.Word> lines)
    {
        var read = new List<(GetUpChooser.Word Word, string Text)>();
        foreach (var w in lines.OrderBy(l => l.CenterY).ThenBy(l => l.X))
        {
            var text = new string(w.Text.Replace('0', 'o').Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());
            if (text.Length > 0 && !read.Any(r => r.Text == text && Math.Abs(r.Word.CenterY - w.CenterY) <= 12 && Math.Abs(r.Word.CenterX - w.CenterX) <= 25))
            {
                read.Add((w, text));
            }
        }
        return read;
    }

    // Menu ouvert, pas encore de question : « Logout », juste au-dessus de « Exit to Desktop ».
    public static (int X, int Y)? Logout(IReadOnlyList<GetUpChooser.Word> lines)
    {
        var words = Read(lines);
        if (words.Any(w => w.Text.Contains("areyousure")) || words.FirstOrDefault(w => w.Text == "exittodesktop") is not { Text: not null } exit)
        {
            return null;
        }
        return Single(words.Where(w => w.Text == "logout" && w.Word.CenterY < exit.Word.CenterY
            && exit.Word.CenterY - w.Word.CenterY <= 120 && Math.Abs(w.Word.CenterX - exit.Word.CenterX) <= 40).ToList());
    }

    // Question « Are you sure you want to log out of BitCraft? » : son bouton « Logout », entre le texte et « Cancel ».
    public static (int X, int Y)? Confirm(IReadOnlyList<GetUpChooser.Word> lines)
    {
        var words = Read(lines);
        var all = string.Concat(words.Select(w => w.Text));
        // Le texte peut être coupé en deux lignes n'importe où ; celui de « Exit to Desktop » dit « want to exit BitCraft ».
        if (!all.Contains("wanttologout") || all.Contains("toexit") || all.Contains("exitbitcraft"))
        {
            return null;
        }
        var bodyY = words.Where(w => w.Text.Contains("areyousure")).Select(w => (int?)w.Word.CenterY).Max();
        var cancels = words.Where(w => w.Text == "cancel").ToList();
        if (bodyY is not { } top || Single(cancels) is not { } cancel)
        {
            return null;
        }
        return Single(words.Where(w => w.Text == "logout" && w.Word.CenterY > top && w.Word.CenterY < cancel.Y
            && cancel.Y - w.Word.CenterY <= 90 && Math.Abs(w.Word.CenterX - cancel.X) <= 40).ToList());
    }

    private static (int X, int Y)? Single(List<(GetUpChooser.Word Word, string Text)> found) =>
        found.Count == 1 ? (found[0].Word.CenterX, found[0].Word.CenterY) : null;
}
