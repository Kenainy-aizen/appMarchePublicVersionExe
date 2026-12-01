using SIGMPOffline.Domain.Common;

namespace SIGMPOffline.Domain.Entities;

/// <summary>Pièce jointe rattachée à une référence métier de la province.</summary>
public class DocumentJoint : IProvinceScoped
{
    public int IdDocument { get; set; }
    public int? IdProvince { get; set; }
    public string TypeEntite { get; set; } = string.Empty;
    public string ReferenceEntite { get; set; } = string.Empty;
    public string NomFichier { get; set; } = string.Empty;
    public string TypeContenu { get; set; } = "application/octet-stream";
    public long TailleOctets { get; set; }
    public string TailleAffiche => TailleOctets switch
    {
        < 1024 => $"{TailleOctets} o",
        < 1024 * 1024 => $"{TailleOctets / 1024d:N0} Ko",
        _ => $"{TailleOctets / (1024d * 1024):N1} Mo"
    };
    public DateTime DateAjout { get; set; }
    /// <summary>Fichier stocké dans SQLite pour être inclus dans chaque sauvegarde locale.</summary>
    public byte[] Contenu { get; set; } = [];
}
