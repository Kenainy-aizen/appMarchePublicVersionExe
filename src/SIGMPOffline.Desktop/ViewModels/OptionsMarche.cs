namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>Option de liste déroulante représentant un dossier DAO (référence + objet).</summary>
public sealed record OptionDossier(string RefDossier, string Libelle)
{
    /// <inheritdoc />
    public override string ToString() => Libelle;
}

/// <summary>Option de liste déroulante représentant un acheteur titulaire possible.</summary>
/// <param name="IdEntreprise">Identifiant de l'entreprise du référentiel (0 pour « aucun titulaire »).</param>
/// <param name="Libelle">Libellé affiché (raison sociale et numéro de statistique).</param>
public sealed record OptionTitulaire(int IdEntreprise, string Libelle)
{
    /// <inheritdoc />
    public override string ToString() => Libelle;
}
