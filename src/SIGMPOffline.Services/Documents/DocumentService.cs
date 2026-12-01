using Microsoft.EntityFrameworkCore;
using SIGMPOffline.Data;
using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;

namespace SIGMPOffline.Services.Documents;

/// <summary>Stocke les pièces jointes dans SQLite : elles restent hors-ligne et suivent les sauvegardes.</summary>
public sealed class DocumentService : IDocumentService
{
    public const long TailleMaximale = 25 * 1024 * 1024;
    private static readonly HashSet<string> ExtensionsAutorisees = new(StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".jpeg", ".png", ".txt", ".odt", ".ods" };
    private readonly AppDbContext _db;

    public DocumentService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<DocumentJoint>> ListerAsync(string typeEntite, string reference, CancellationToken cancellationToken = default)
    {
        ValiderReference(typeEntite, reference);
        return await _db.DocumentsJoints.AsNoTracking()
            .Where(d => d.TypeEntite == typeEntite && d.ReferenceEntite == reference)
            .Select(d => new DocumentJoint
            {
                IdDocument = d.IdDocument, IdProvince = d.IdProvince, TypeEntite = d.TypeEntite,
                ReferenceEntite = d.ReferenceEntite, NomFichier = d.NomFichier, TypeContenu = d.TypeContenu,
                TailleOctets = d.TailleOctets, DateAjout = d.DateAjout
            })
            .OrderByDescending(d => d.DateAjout).ToListAsync(cancellationToken);
    }

    public async Task<DocumentJoint> AjouterAsync(string typeEntite, string reference, string cheminFichier, CancellationToken cancellationToken = default)
    {
        ValiderReference(typeEntite, reference);
        if (!await ReferenceExisteAsync(typeEntite, reference.Trim(), cancellationToken))
            throw new DomainException($"Aucun élément « {reference.Trim()} » n'existe dans le module {typeEntite} de la province active.");
        if (string.IsNullOrWhiteSpace(cheminFichier) || !File.Exists(cheminFichier))
            throw new DomainException("Le fichier sélectionné est introuvable.");
        var info = new FileInfo(cheminFichier);
        if (!ExtensionsAutorisees.Contains(info.Extension))
            throw new DomainException("Format non autorisé. Formats acceptés : PDF, Word, Excel, image, texte, OpenDocument.");
        if (info.Length is <= 0 or > TailleMaximale)
            throw new DomainException("Le document doit faire moins de 25 Mo et ne peut pas être vide.");

        var document = new DocumentJoint
        {
            TypeEntite = typeEntite,
            ReferenceEntite = reference.Trim(),
            NomFichier = Path.GetFileName(info.Name),
            TypeContenu = TypeMime(info.Extension),
            TailleOctets = info.Length,
            DateAjout = DateTime.Now,
            Contenu = await File.ReadAllBytesAsync(cheminFichier, cancellationToken)
        };
        _db.DocumentsJoints.Add(document);
        await _db.SaveChangesAsync(cancellationToken);
        return SansContenu(document);
    }

    public async Task<DocumentJoint> ObtenirAsync(int idDocument, CancellationToken cancellationToken = default)
        => await _db.DocumentsJoints.AsNoTracking().FirstOrDefaultAsync(d => d.IdDocument == idDocument, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DocumentJoint), idDocument.ToString());

    public async Task SupprimerAsync(int idDocument, CancellationToken cancellationToken = default)
    {
        var document = await _db.DocumentsJoints.FirstOrDefaultAsync(d => d.IdDocument == idDocument, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(DocumentJoint), idDocument.ToString());
        _db.DocumentsJoints.Remove(document);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private Task<bool> ReferenceExisteAsync(string typeEntite, string reference, CancellationToken cancellationToken)
        => typeEntite switch
        {
            "PPM" => _db.PpmEntetes.AnyAsync(e => e.NumPPM == reference
                || e.Details.Any(d => d.NumPPMDetail == reference), cancellationToken),
            "DAO" => _db.DossiersDao.AnyAsync(d => d.RefDossier == reference, cancellationToken),
            "Marché" => _db.Marches.AnyAsync(m => m.RefMarche == reference, cancellationToken),
            _ => Task.FromResult(false)
        };

    private static void ValiderReference(string typeEntite, string reference)
    {
        if (typeEntite is not ("PPM" or "DAO" or "Marché"))
            throw new DomainException("Type de dossier invalide (PPM, DAO ou Marché attendu).");
        if (string.IsNullOrWhiteSpace(reference) || reference.Trim().Length > 120)
            throw new DomainException("Indiquez une référence valide (120 caractères maximum).");
    }

    private static DocumentJoint SansContenu(DocumentJoint d) => new()
    {
        IdDocument = d.IdDocument, IdProvince = d.IdProvince, TypeEntite = d.TypeEntite,
        ReferenceEntite = d.ReferenceEntite, NomFichier = d.NomFichier, TypeContenu = d.TypeContenu,
        TailleOctets = d.TailleOctets, DateAjout = d.DateAjout
    };

    private static string TypeMime(string extension) => extension.ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf", ".doc" => "application/msword",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".xls" => "application/vnd.ms-excel",
        ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".txt" => "text/plain",
        ".odt" => "application/vnd.oasis.opendocument.text", ".ods" => "application/vnd.oasis.opendocument.spreadsheet",
        _ => "application/octet-stream"
    };
}
