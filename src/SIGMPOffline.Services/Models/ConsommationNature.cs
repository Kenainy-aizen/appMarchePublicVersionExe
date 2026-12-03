using SIGMPOffline.Domain.Enums;

namespace SIGMPOffline.Services.Models;

/// <summary>Ventilation financière d'une nature de marché (prévisionnel du PPM et engagé des marchés).</summary>
/// <param name="Nature">Nature du marché.</param>
/// <param name="Previsionnel">Montant prévisionnel cumulé.</param>
/// <param name="Engage">Montant engagé cumulé, avenants inclus.</param>
public sealed record ConsommationNature(NatureMarche Nature, decimal Previsionnel, decimal Engage);
