using System.Net.Mail;
using System.Text.RegularExpressions;

namespace SIGMPOffline.Domain.Common;

/// <summary>
/// Règles de normalisation et de validation communes aux entreprises,
/// partagées par les services métier et les formulaires de l'interface.
/// </summary>
public static class ReglesEntreprise
{
    private const string MotifTelephoneMalgache = @"^03[23458]\d{7}$";

    private static readonly Regex TelephoneMalgache = new(
        MotifTelephoneMalgache, RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Normalise un numéro de statistique : espaces retirés et majuscules.</summary>
    public static string NormaliserNumStat(string? valeur)
        => (valeur ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>Normalise un NIF : espaces retirés et majuscules.</summary>
    public static string NormaliserNumNif(string? valeur)
        => (valeur ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>Normalise un email en minuscules, ou retourne <c>null</c> s'il est vide.</summary>
    public static string? NormaliserEmail(string? valeur)
        => string.IsNullOrWhiteSpace(valeur) ? null : valeur.Trim().ToLowerInvariant();

    /// <summary>Indique si l'email renseigné est syntaxiquement valide.</summary>
    public static bool EstEmailValide(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return true;
        }

        var valeur = email.Trim();
        return MailAddress.TryCreate(valeur, out var adresse)
            && string.Equals(adresse.Address, valeur, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Normalise un téléphone malgache au format d'affichage
    /// <c>+261 34 12 345 67</c>. Retourne <c>null</c> si la valeur est vide
    /// ou si le numéro n'est pas reconnu.
    /// </summary>
    public static string? NormaliserTelephone(string? valeur)
    {
        if (string.IsNullOrWhiteSpace(valeur))
        {
            return null;
        }

        var chiffres = new string(valeur.Where(char.IsDigit).ToArray());
        var national = chiffres.StartsWith("261", StringComparison.Ordinal)
            ? "0" + chiffres[3..]
            : chiffres;

        if (!TelephoneMalgache.IsMatch(national))
        {
            return null;
        }

        return $"+261 {national[1..3]} {national[3..5]} {national[5..8]} {national[8..10]}";
    }

    /// <summary>Indique si le téléphone renseigné est un numéro malgache valide.</summary>
    public static bool EstTelephoneValide(string? telephone)
        => string.IsNullOrWhiteSpace(telephone) || NormaliserTelephone(telephone) is not null;

    /// <summary>Normalise une chaîne facultative : <c>null</c> si elle est vide.</summary>
    public static string? NormaliserTexteFacultatif(string? valeur)
        => string.IsNullOrWhiteSpace(valeur) ? null : valeur.Trim();
}
