using System.Globalization;
using Avalonia.Media;

namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>Part d'un graphique en anneau : libellé de légende, couleur et tracé de l'arc.</summary>
/// <param name="Libelle">Libellé de la légende.</param>
/// <param name="Detail">Texte secondaire de la légende.</param>
/// <param name="Couleur">Couleur hexadécimale de la part.</param>
/// <param name="DonneesArc">Tracé de l'arc (syntaxe « path » d'Avalonia) dans un carré de 120 × 120.</param>
/// <param name="Fraction">Part du total, entre 0 et 1.</param>
public sealed record PartDonut(string Libelle, string Detail, string Couleur, string DonneesArc, double Fraction)
{
    /// <summary>Taille du carré de dessin.</summary>
    public const double Taille = 120d;

    /// <summary>Rayon de l'anneau (la couche de dessin fait 18 de large).</summary>
    public const double Rayon = 46d;

    private const double Centre = Taille / 2d;
    private const double Interstice = 1.2d;

    /// <summary>Construit les parts d'un anneau ; les valeurs nulles ou négatives sont ignorées.</summary>
    public static IReadOnlyList<PartDonut> Construire(
        IEnumerable<(string Libelle, string Detail, double Valeur, string Couleur)> entrees)
    {
        var parts = entrees.Where(entree => entree.Valeur > 0).ToList();
        var total = parts.Sum(entree => entree.Valeur);
        if (total <= 0)
        {
            return [];
        }

        var resultat = new List<PartDonut>(parts.Count);
        var debut = 0d;

        foreach (var (libelle, detail, valeur, couleur) in parts)
        {
            var fraction = valeur / total;
            var angle = fraction * 360d;
            var donnees = parts.Count == 1
                ? Cercle()
                : Arc(debut, debut + Math.Max(angle - Interstice, 0.5d));

            resultat.Add(new PartDonut(libelle, detail, couleur, donnees, fraction));
            debut += angle;
        }

        return resultat;
    }

    private static string Cercle()
    {
        var haut = Point(0d);
        var bas = Point(180d);
        return FormattableString.Invariant(
            $"M {haut.X:0.##},{haut.Y:0.##} A {Rayon},{Rayon} 0 1 1 {bas.X:0.##},{bas.Y:0.##} A {Rayon},{Rayon} 0 1 1 {haut.X:0.##},{haut.Y:0.##}");
    }

    private static string Arc(double debut, double fin)
    {
        var depart = Point(debut);
        var arrivee = Point(fin);
        var grandArc = fin - debut > 180d ? 1 : 0;
        return FormattableString.Invariant(
            $"M {depart.X:0.##},{depart.Y:0.##} A {Rayon},{Rayon} 0 {grandArc} 1 {arrivee.X:0.##},{arrivee.Y:0.##}");
    }

    private static (double X, double Y) Point(double angleDegres)
    {
        var radians = angleDegres * Math.PI / 180d;
        return (Centre + (Rayon * Math.Sin(radians)), Centre - (Rayon * Math.Cos(radians)));
    }

    /// <summary>Pinceau de la couleur de la part, pour la légende et le tracé.</summary>
    public IBrush Pinceau => new SolidColorBrush(Color.Parse(Couleur));

    /// <summary>Pourcentage affichable de la part.</summary>
    public string PourcentageAffiche => $"{(Fraction * 100d).ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} %";
}
