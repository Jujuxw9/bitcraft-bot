using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// Libre : rien autour. Encombree : une ressource tout près à l'écran, mais pas sur la case visée. Occupee : case prise.
public enum GroundSpot { Libre, Encombree, Occupee }

// 22/12 : clic gauche au sol (« Move To Cursor ») dans une forêt serrée. Règle exacte du jeu (PlayerActionController, type Move) :
// - le rayon du clic ne s'arrête que sur les personnages (_moveCollidersLayerMask = CharacterCollider) : arbres, roches, fougères et
//   bâtiments sont traversés, le but est le SOL sous le pixel ;
// - il ne lance jamais autre chose qu'une marche (OnSelect, Move → GetMoveAction), quel que soit l'objet entouré.
// Un contour vert ou rouge sous la souris n'est donc pas un danger. Refuser toutes ces places laissait le bot sans aucun clic en forêt,
// y compris pour arrêter la coupe d'un arbre interdit. Le sol dégagé reste choisi d'abord ; le reste ne sert que s'il n'y a rien d'autre.
public static class GroundClick
{
    // Une ressource à cette distance de la case visée (cases de l'écran) : la marche pourrait échouer (case pleine).
    public const double ClearCases = 1;

    // nearOnScreen : une ressource est tout près du pixel.
    public static GroundSpot Judge(ServerPosition target, bool nearOnScreen, IEnumerable<ServerPosition> resources) =>
        !nearOnScreen ? GroundSpot.Libre
        : resources.Any(r => r.ScreenDistanceTo(target) <= ClearCases) ? GroundSpot.Occupee
        : GroundSpot.Encombree;

    // Places à survoler, dans l'ordre : les libres d'abord, puis les encombrées ; « each » au plus de chaque.
    public static IReadOnlyList<T> Order<T>(IEnumerable<(T Place, GroundSpot Spot)> places, int each)
    {
        var all = places.ToList();
        return all.Where(p => p.Spot == GroundSpot.Libre).Take(each)
            .Concat(all.Where(p => p.Spot == GroundSpot.Encombree).Take(each)).Select(p => p.Place).ToList();
    }
}
