namespace LexAgent.Api.Contracts;

public sealed class ResearchRequest
{
    public required string ClauseType { get; set; }

    public required string ContractType { get; set; }

    public required ValueBandInput ValueBand { get; set; }

    public required string Industry { get; set; }

    public required SupplierInput Supplier { get; set; }

    public int RecencyWindowMonths { get; set; }
}

public sealed class ValueBandInput
{
    public decimal Min { get; set; }

    public decimal Max { get; set; }

    public required string Currency { get; set; }
}

public sealed class SupplierInput
{
    public required string Name { get; set; }

    public string? Duns { get; set; }

    public string? Ticker { get; set; }

    public required string HeadquartersCountry { get; set; }

    public List<string> LegalEntityHints { get; set; } = new();
}

public sealed class ResearchResponse
{
    public required MetadataSection Metadata { get; set; }

    public required BenchmarkSection Benchmark { get; set; }

    public required SupplierRiskSection SupplierRisk { get; set; }
}

public sealed class MetadataSection
{
    public required string ResearchId { get; set; }

    public required DateTimeOffset GeneratedAt { get; set; }

    public required string ClauseType { get; set; }

    public required SupplierInput Supplier { get; set; }

    public int RecencyWindowMonths { get; set; }

    public List<string> SourcesAttempted { get; set; } = new();

    public List<string> SourcesSucceeded { get; set; } = new();

    public List<DataGapItem> DataGaps { get; set; } = new();
}

public sealed class DataGapItem
{
    public required string Source { get; set; }

    public required string Reason { get; set; }
}

public sealed class BenchmarkSection
{
    public required SecEdgarSection SecEdgar { get; set; }

    public required WorldCcRankingSection WorldccRanking { get; set; }

    public object? PracticalLaw { get; set; }
}

public sealed class SecEdgarSection
{
    public int PeerCount { get; set; }

    public required NumericDistribution NumericDistribution { get; set; }

    public required CarveoutFrequencies CarveoutFrequencies { get; set; }

    public List<RepresentativeClauseItem> RepresentativeClauses { get; set; } = new();

    public required string Confidence { get; set; }
}

public sealed class NumericDistribution
{
    public string? Parameter { get; set; }

    public decimal? P10 { get; set; }

    public decimal? P25 { get; set; }

    public decimal? P50 { get; set; }

    public decimal? P75 { get; set; }

    public decimal? P90 { get; set; }

    public string? Unit { get; set; }
}

public sealed class CarveoutFrequencies
{
    public decimal? IpInfringement { get; set; }

    public decimal? ConfidentialityBreach { get; set; }

    public decimal? Indemnification { get; set; }

    public decimal? WillfulMisconduct { get; set; }

    public decimal? DeathOrInjury { get; set; }

    public decimal? GrossNegligence { get; set; }

    public decimal? DataBreach { get; set; }

    public decimal? RegulatoryFines { get; set; }

    public List<string> OtherCarveouts { get; set; } = new();
}

public sealed class RepresentativeClauseItem
{
    public string? Filer { get; set; }

    public string? FilingDate { get; set; }

    public string? FilingUrl { get; set; }

    public string? ExtractedText { get; set; }

    public decimal? ParsedCap { get; set; }
}

public sealed class WorldCcRankingSection
{
    public int? RankCurrentYear { get; set; }

    public int? RankPriorYear { get; set; }

    public string? DirectionalCommentary { get; set; }

    public string? SourceUrl { get; set; }

    public required string Confidence { get; set; }
}

public sealed class SupplierRiskSection
{
    public required FinancialHealthSection FinancialHealth { get; set; }

    public required CertificationsSection Certifications { get; set; }

    public List<NewsEventItem> NewsEvents { get; set; } = new();

    public required SanctionsStatusSection SanctionsStatus { get; set; }
}

public sealed class FinancialHealthSection
{
    public bool IsPublic { get; set; }

    public required CreditRatingSection CreditRating { get; set; }

    public required RecentFilingsSummarySection RecentFilingsSummary { get; set; }

    public List<FinancialSignalItem> Signals { get; set; } = new();

    public string? CompositeSignal { get; set; }

    public required string Confidence { get; set; }
}

public sealed class CreditRatingSection
{
    public string? Moodys { get; set; }

    public string? Sp { get; set; }

    public string? AsOf { get; set; }
}

public sealed class RecentFilingsSummarySection
{
    public decimal? RevenueTrendYoyPct { get; set; }

    public decimal? CashAndEquivalentsUsd { get; set; }

    public decimal? TotalDebtUsd { get; set; }

    public decimal? OperatingMarginPct { get; set; }

    public string? FiscalPeriod { get; set; }
}

public sealed class FinancialSignalItem
{
    public string? Type { get; set; }

    public string? Date { get; set; }

    public string? Polarity { get; set; }

    public string? SourceUrl { get; set; }

    public string? Summary { get; set; }
}

public sealed class CertificationsSection
{
    public required StatusDateSection Soc2Type2 { get; set; }

    public required StatusDateSection Iso27001 { get; set; }

    public required StatusDateSection PciDss { get; set; }

    public required HipaaStatusSection Hipaa { get; set; }

    public string? GdprAlignment { get; set; }

    public string? TrustCenterUrl { get; set; }

    public required string Confidence { get; set; }
}

public sealed class StatusDateSection
{
    public required string Status { get; set; }

    public string? AsOf { get; set; }
}

public sealed class HipaaStatusSection
{
    public required string Status { get; set; }
}

public sealed class NewsEventItem
{
    public string? Date { get; set; }

    public string? Category { get; set; }

    public string? Headline { get; set; }

    public string? Source { get; set; }

    public string? Url { get; set; }

    public string? Severity { get; set; }

    public string? Polarity { get; set; }
}

public sealed class SanctionsStatusSection
{
    public required string Ofac { get; set; }

    public required string Eu { get; set; }

    public required string Un { get; set; }

    public required string AsOf { get; set; }
}