using System;
using Avalonia;
using Avalonia.Controls;

namespace SIGMPOffline.Desktop.Views;

/// <summary>
/// Ajuste les fenêtres à la zone utile de l'écran en tenant compte de la
/// mise à l'échelle Windows (125 %, 150 %, 200 %…). Une fenêtre de 1200 × 720
/// unités logiques occupe 1800 × 1080 pixels à 150 % : sans cet ajustement,
/// elle peut dépasser l'écran et donner l'impression d'être « zoomée ».
/// </summary>
internal static class FenetreUtils
{
    private const double MargeParDefaut = 16d;

    /// <summary>
    /// Réduit une fenêtre de taille fixe pour qu'elle tienne dans l'écran,
    /// puis la recentre dans la zone utile.
    /// </summary>
    public static void AjusterAuEcran(Window fenetre, double marge = MargeParDefaut)
    {
        if (EcranDe(fenetre) is not { } ecran)
        {
            return;
        }

        var (largeurDisponible, hauteurDisponible) = DimensionsDisponibles(ecran, marge);
        var largeur = Math.Min(
            double.IsFinite(fenetre.Width) ? fenetre.Width : largeurDisponible,
            largeurDisponible);
        var hauteur = Math.Min(
            double.IsFinite(fenetre.Height) ? fenetre.Height : hauteurDisponible,
            hauteurDisponible);

        fenetre.Width = largeur;
        fenetre.Height = hauteur;

        var zone = ecran.WorkingArea;
        var echelle = Echelle(ecran);
        var x = zone.X + (zone.Width - (int)Math.Round(largeur * echelle)) / 2;
        var y = zone.Y + (zone.Height - (int)Math.Round(hauteur * echelle)) / 2;
        fenetre.Position = new PixelPoint(x, y);
    }

    /// <summary>
    /// Pour une fenêtre à hauteur automatique (<c>SizeToContent="Height"</c>) :
    /// limite sa largeur et sa hauteur maximale sans figer sa hauteur.
    /// </summary>
    public static void LimiterAuEcran(Window fenetre, double marge = MargeParDefaut)
    {
        if (EcranDe(fenetre) is not { } ecran)
        {
            return;
        }

        var (largeurDisponible, hauteurDisponible) = DimensionsDisponibles(ecran, marge);
        fenetre.Width = Math.Min(
            double.IsFinite(fenetre.Width) ? fenetre.Width : largeurDisponible,
            largeurDisponible);
        var hauteurMax = double.IsFinite(fenetre.MaxHeight)
            ? fenetre.MaxHeight
            : hauteurDisponible;
        fenetre.MaxHeight = Math.Min(hauteurMax, hauteurDisponible);
    }

    private static Avalonia.Platform.Screen? EcranDe(Window fenetre)
        => fenetre.Screens.ScreenFromWindow(fenetre) ?? fenetre.Screens.Primary;

    private static double Echelle(Avalonia.Platform.Screen ecran)
        => ecran.Scaling > 0 ? ecran.Scaling : 1d;

    private static (double Largeur, double Hauteur) DimensionsDisponibles(
        Avalonia.Platform.Screen ecran,
        double marge)
    {
        var echelle = Echelle(ecran);
        var largeur = Math.Max(320d, ecran.WorkingArea.Width / echelle - marge * 2);
        var hauteur = Math.Max(240d, ecran.WorkingArea.Height / echelle - marge * 2);
        return (largeur, hauteur);
    }
}
