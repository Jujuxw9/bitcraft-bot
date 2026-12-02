using BitcraftBot.Core.Overlay;
using Xunit;

namespace BitcraftBot.Tests;

// Chantier overlay, étape 8 : placement des bulles sans chevauchement avec le menu.
// v0.4.44 (Julien, 02/12) : à droite sous la mini-carte ; en haut à gauche si le menu est à droite.
public class OverlayStep8Tests
{
    [Fact]
    public void ToastsSitUnderTheMinimapWhenMenuIsOnTheLeft()
    {
        var (x, y) = OverlayLayout.ToastOrigin(OverlayPosition.Left, 0, 0, 1920, 1080, 300);
        Assert.Equal(1920 - 300 - OverlayLayout.EdgeMargin, x);
        Assert.Equal(Math.Round(1080 * OverlayLayout.ToastTop), y);
        // Sous « KELDAN (R18) » (vers y = 366 en 1080) et au-dessus de la barre d'action.
        Assert.InRange(y, 380, 420);
    }

    [Fact]
    public void ToastsGoTopLeftWhenMenuIsOnTheRight()
    {
        var (x, y) = OverlayLayout.ToastOrigin(OverlayPosition.Right, 0, 0, 1920, 1080, 300);
        Assert.Equal(OverlayLayout.EdgeMargin, x);
        Assert.Equal(Math.Round(1080 * OverlayLayout.ToastTopLeft), y);
    }

    [Fact]
    public void ToastsStayInsideTheGameArea()
    {
        // Zone du jeu décalée (fenêtre non plein écran) et bulles plus larges que la zone.
        var (x, _) = OverlayLayout.ToastOrigin(OverlayPosition.Left, 100, 50, 300, 600, 500);
        Assert.Equal(100, x);
        var (x2, y2) = OverlayLayout.ToastOrigin(OverlayPosition.Center, 100, 50, 800, 600, 200);
        Assert.InRange(x2, 100, 700);
        Assert.Equal(Math.Round(50 + 600 * OverlayLayout.ToastTop), y2);
    }

    [Fact]
    public void ToastsDoNotCoverCenterMenu()
    {
        var panelWidth = OverlayTheme.PanelWidth(OverlayScale.L);
        var (panelX, _) = OverlayLayout.PanelOrigin(OverlayPosition.Center, 0, 0, 1920, 1080, panelWidth, 600);
        var (toastX, _) = OverlayLayout.ToastOrigin(OverlayPosition.Center, 0, 0, 1920, 1080, 300);
        Assert.True(toastX >= panelX + panelWidth);
    }

    [Theory]
    [InlineData("✔ Terminé : « Mature Spruce Tree » épuisé.", "Terminé", "« Mature Spruce Tree » épuisé")]
    [InlineData("⏸ En pause (F7 pour reprendre).", "En pause (F7 pour reprendre)", null)]
    [InlineData("■ Arrêté (F8). F7 ou une nouvelle tâche pour reprendre.", "Arrêté (F8)", "F7 ou une nouvelle tâche pour reprendre")]
    [InlineData("Premier coup raté : vérifie le jeu", "Premier coup raté", "Vérifie le jeu")]
    public void ToastTextHasAShortTitleAndADetail(string text, string title, string? detail)
    {
        var split = ToastText.Split(text);
        Assert.Equal(title, split.Title);
        Assert.Equal(detail, split.Detail);
    }

    [Fact]
    public void LongDetailIsCutOnAWord()
    {
        var text = "Récolter du bois T3 : pas arrivé près de l'arbre parce que le chemin est bloqué par une colline très haute et une rivière large";
        var (title, detail) = ToastText.Split(text);
        Assert.Equal("Récolter du bois T3", title);
        Assert.NotNull(detail);
        Assert.True(detail!.Length <= ToastText.MaxDetail + 1);
        Assert.EndsWith("…", detail);
    }
}
