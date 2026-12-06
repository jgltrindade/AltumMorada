namespace AltumMorada.Domain.Properties;

public enum PropertyType
{
    Apartamento, Casa, Sobrado, Terreno, SalaComercial, LojaComercial, Galpao, Cobertura, Kitnet, Rural, Outro,
}

/// <summary>Situação cadastral/física do imóvel: EmCaptacao → Ativo ↔ Indisponivel → Inativo (reativável para EmCaptacao).</summary>
public enum PropertyStatus { EmCaptacao, Ativo, Indisponivel, Inativo }

public enum FeatureCategory { Lazer, Seguranca, Infraestrutura, Interno, Outro }

public enum PropertyBrokerRole { Captador, Responsavel }

public enum OfferPurpose { Venda, Locacao }

/// <summary>Condição comercial: Rascunho → Disponivel ↔ Reservada/Suspensa → Vendida/Alugada/Encerrada.</summary>
public enum OfferStatus { Rascunho, Disponivel, Reservada, Suspensa, Vendida, Alugada, Encerrada }

/// <summary>Composição de proprietários vigentes.</summary>
public enum OwnershipComposition
{
    /// <summary>Nenhum proprietário vigente.</summary>
    SemProprietario,
    /// <summary>Há vínculo sem percentual: contratos de locação não podem ser ativados.</summary>
    Pendente,
    /// <summary>Todos com percentual, somando 100%.</summary>
    Completa,
}

public static class OfferStatuses
{
    public static readonly IReadOnlySet<OfferStatus> Open = new HashSet<OfferStatus>
    {
        OfferStatus.Rascunho, OfferStatus.Disponivel, OfferStatus.Reservada, OfferStatus.Suspensa,
    };

    public static bool IsOpen(OfferStatus s) => Open.Contains(s);
}
