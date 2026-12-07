using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.4.59 (P8, D-115) : données du jeu lues sur le serveur, une fois par connexion, comparées aux données
// communautaires (BitCraft_GameData) dans le journal. Le bot garde les données communautaires pour décider :
// la comparaison de l'essai dira si on peut passer au serveur sans surprise.
public partial class MainWindow
{
    private const string DescLog = "Données du jeu";

    private ServerReader? _descComparedFor;

    private void RunServerDesc(ServerReader reader)
    {
        if (ReferenceEquals(_descComparedFor, reader) || reader.ServerDesc is not { } server || _gameData.Current is not { } community)
        {
            return;
        }
        _descComparedFor = reader;
        try
        {
            var resources = community.Resources
                .Select(r => new GameDataCheck.DescResource(r.Id, r.Name, r.Tier, r.MaxHealth, r.RespawnSeconds))
                .GroupBy(r => r.Id).Select(g => g.First()).ToList();
            var tools = community.Tools.Values.Select(t => new GameDataCheck.DescTool(t.ItemId, t.ToolType, t.Level)).ToList();
            foreach (var line in GameDataCheck.CompareResources(server.Resources, resources)
                         .Concat(GameDataCheck.CompareTools(server.Tools, tools)))
            {
                _log.Info(DescLog, line);
            }
        }
        catch (Exception ex)
        {
            _log.Alerte(DescLog, $"Comparaison impossible : {ex.Message}");
        }
    }
}
