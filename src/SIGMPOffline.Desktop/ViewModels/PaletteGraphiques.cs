namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>Charte graphique commune aux graphiques de l'écran et au PDF de synthèse.</summary>
public static class PaletteGraphiques
{
    /// <summary>Prévisionnel du PPM.</summary>
    public const string Previsionnel = "#4A7FB5";

    /// <summary>Montant engagé par les marchés.</summary>
    public const string Engage = "#2E9E6B";

    /// <summary>Alerte « à surveiller ».</summary>
    public const string Orange = "#E08A1E";

    /// <summary>Alerte « seuil dépassé ».</summary>
    public const string Rouge = "#C63B3B";

    /// <summary>Marché non démarré ou sans information.</summary>
    public const string Neutre = "#9AA3AF";

    /// <summary>Couleurs des natures de marché, dans l'ordre : fournitures, travaux, prestations intellectuelles, services.</summary>
    public static readonly IReadOnlyList<string> Natures = ["#4A7FB5", "#2F9E9E", "#7B61C4", "#8A94A6"];

    /// <summary>Couleur d'une nature selon sa position dans la liste ordonnée.</summary>
    public static string PourNature(int index) => Natures[index % Natures.Count];
}
