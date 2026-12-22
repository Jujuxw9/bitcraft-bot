namespace BitcraftBot.Tests;

// La mémoire des fuites (DangerRecovery) est commune à tout le programme. Les classes qui s'en servent passent l'une après l'autre :
// sinon l'une l'efface pendant que l'autre compte ses fuites (échec au hasard sur GitHub, 22/12).
public static class DangerMemory
{
    public const string Name = "Mémoire du danger";
}
