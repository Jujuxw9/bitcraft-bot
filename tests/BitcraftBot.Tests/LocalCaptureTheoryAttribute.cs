namespace BitcraftBot.Tests;

// Test qui lit des captures de Julien (images/analyse), gardées sur son PC et jamais dans Git (D-026).
// Une image manque (clone neuf, GitHub Actions) : le test est IGNORÉ, avec la raison affichée, au lieu d'échouer ou de
// passer pour vert. Sur le PC de Julien, les images sont là et le test tourne normalement.
[AttributeUsage(AttributeTargets.Method)]
public sealed class LocalCaptureTheoryAttribute : TheoryAttribute
{
    public LocalCaptureTheoryAttribute(params string[] files)
    {
        var folder = Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse");
        var missing = files.Where(f => !File.Exists(Path.Combine(folder, f))).ToList();
        if (missing.Count > 0)
        {
            Skip = $"Captures absentes de Git (D-026), test à lancer sur le PC de Julien : {string.Join(", ", missing)}";
        }
    }
}
