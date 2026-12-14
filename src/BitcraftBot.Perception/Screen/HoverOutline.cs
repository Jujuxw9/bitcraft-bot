namespace BitcraftBot.Perception.Screen;

// v0.4.38 (demande de Julien, 28/11) : premier coup donné par le bot. Le jeu entoure d'un trait vert vif l'objet
// survolé par la souris (capture du 22/11 à 21:02:54). La confirmation finale vient toujours du serveur
// (ressource frappée = celle visée).
// Ménage du 14/12 : seules restent les zones d'interface et la couleur du contour (lecture fine : OutlineScan,
// visée calculée : TrunkAim). La recherche par points de survol et le comptage des pixels verts sont retirés.
public static class HoverOutline
{
    // Zones de l'interface du jeu à ne jamais survoler ni compter (en part de la largeur / hauteur) :
    // panneau de la cible en haut, mini-carte et boussole à droite, barres et panneau d'action en bas.
    public static bool IsInterface(double fx, double fy) =>
        fy < 0.11 || fy > 0.74 || (fx > 0.80 && fy < 0.40) || (fx < 0.26 && fy > 0.70);

    // Vert du contour (mesuré sur la capture du 22/11 : rouge 0 à 50, vert 160 à 210, bleu 60 à 95). L'herbe claire
    // d'une prairie (capture du 23/11 à 19:33) a un rouge de 80 à 112 : elle n'est pas comptée.
    public static bool IsOutlineGreen(int r, int g, int b) => r <= 60 && g >= 160 && g - r >= 120 && b <= 110 && g - b >= 70;
}
