namespace BitcraftBot.Perception.Screen;

public enum FacingStep
{
    Ready,
    ClickStash,
    ClickSource,
    GiveUp,
}

// Titres à cliquer pour que le stash et la source soient les deux inventaires visés (StashScreen.StashFacing), un par un, en regardant
// l'écran avant chacun : stash, source, stash, source, puis abandon. La source, cliquée en dernier, passe devant.
// Déjà visés à l'ouverture mais une autre fenêtre touche la source : son titre est cliqué une fois, pour la mettre devant.
public sealed class StashFacingSteps(Func<string?, bool> source)
{
    public const int MaxClicks = 4;

    private int _clicks;
    private bool _sourceInFront;

    public FacingStep Next(IReadOnlyList<OpenWindow> windows)
    {
        if (StashScreen.StashFacing(windows, source))
        {
            if (_sourceInFront || StashScreen.Overlapping(StashScreen.Single(windows, source)!, windows) is null)
            {
                return FacingStep.Ready;
            }
            _sourceInFront = true;
            return FacingStep.ClickSource;
        }
        if (_clicks >= MaxClicks)
        {
            return FacingStep.GiveUp;
        }
        _sourceInFront = _clicks++ % 2 == 1;
        return _sourceInFront ? FacingStep.ClickSource : FacingStep.ClickStash;
    }
}
