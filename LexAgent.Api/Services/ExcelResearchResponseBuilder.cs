using System.Globalization;

using ClosedXML.Excel;

using LexAgent.Api.Contracts;

namespace LexAgent.Api.Services;

public sealed class ExcelResearchResponseBuilder : IResearchResponseBuilder
{
    private const int MaxNewsItems = 5;
    private const string DefaultBasePath = "C:/Users/njadav/Downloads/Hackathon_2026/Dummy Data/Supplier Perf Data";

    private readonly string _acmeWorkbookPath;
    private readonly string _externalWorkbookPath;

    public ExcelResearchResponseBuilder(IConfiguration configuration)
    {
        string basePath = configuration["LexAgent:DataPath"] ?? DefaultBasePath;
        _acmeWorkbookPath = configuration["LexAgent:AcmeWorkbook"] ?? Path.Combine(basePath, "LexAgent_Acme_Supplier_Performance.xlsx");
        _externalWorkbookPath = configuration["LexAgent:ExternalWorkbook"] ?? Path.Combine(basePath, "LexAgent_External_Source_Mock_Data.xlsx");
    }

    public ResearchResponse Build(ResearchRequest request)
    {
        List<DataGapItem> dataGaps = new();
        HashSet<string> sourcesSucceeded = new(StringComparer.OrdinalIgnoreCase);

        using XLWorkbook acmeWb = new(_acmeWorkbookPath);
        using XLWorkbook externalWb = new(_externalWorkbookPath);

        var worldCc = BuildWorldCc(request, externalWb, dataGaps, sourcesSucceeded);
        var secEdgar = BuildSecEdgar(request, externalWb, dataGaps, sourcesSucceeded);
        var financialHealth = BuildFinancialHealth(request, acmeWb, externalWb, dataGaps, sourcesSucceeded);
        var certifications = BuildCertifications(request, acmeWb, externalWb, dataGaps, sourcesSucceeded);
        var newsEvents = BuildNewsEvents(request, externalWb, dataGaps, sourcesSucceeded);
        var sanctions = BuildSanctionsStatus(request, externalWb, dataGaps, sourcesSucceeded);

        if (!dataGaps.Any(d => d.Source.Equals("practical_law", StringComparison.OrdinalIgnoreCase)))
        {
            dataGaps.Add(new DataGapItem { Source = "practical_law", Reason = "paid_subscription" });
        }

        List<string> attempted =
        [
            "sec_edgar",
            "worldcc",
            "practical_law",
            "supplier_financial_health",
            "trust_center_certifications",
            "news_litigation",
            "sanctions_screening"
        ];

        return new ResearchResponse
        {
            Metadata = new MetadataSection
            {
                ResearchId = Guid.NewGuid().ToString(),
                GeneratedAt = DateTimeOffset.UtcNow,
                ClauseType = request.ClauseType,
                Supplier = request.Supplier,
                RecencyWindowMonths = request.RecencyWindowMonths,
                SourcesAttempted = attempted,
                SourcesSucceeded = sourcesSucceeded.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList(),
                DataGaps = dataGaps
            },
            Benchmark = new BenchmarkSection
            {
                SecEdgar = secEdgar,
                WorldccRanking = worldCc,
                PracticalLaw = null
            },
            SupplierRisk = new SupplierRiskSection
            {
                FinancialHealth = financialHealth,
                Certifications = certifications,
                NewsEvents = newsEvents,
                SanctionsStatus = sanctions
            }
        };
    }

    private static WorldCcRankingSection BuildWorldCc(
        ResearchRequest request,
        XLWorkbook externalWb,
        List<DataGapItem> dataGaps,
        HashSet<string> sourcesSucceeded)
    {
        var result = new WorldCcRankingSection
        {
            RankCurrentYear = null,
            RankPriorYear = null,
            DirectionalCommentary = null,
            SourceUrl = "https://www.worldcc.com/Resources/Research",
            Confidence = "low"
        };

        var rows = ReadSheetRows(externalWb, "WorldCC_Most_Negotiated", ["Clause Type", "Rank 2025", "Rank 2024"]);
        Dictionary<string, string>? row = FindBestMatch(rows, "Clause Type", request.ClauseType);

        if (row is null)
        {
            dataGaps.Add(new DataGapItem { Source = "worldcc", Reason = "no_data" });
            return result;
        }

        result.RankCurrentYear = ParseInt(row, "Rank 2025");
        result.RankPriorYear = ParseInt(row, "Rank 2024");
        result.DirectionalCommentary = GetValue(row, "Commentary");
        result.Confidence = "medium";
        sourcesSucceeded.Add("worldcc");
        return result;
    }

    private static SecEdgarSection BuildSecEdgar(
        ResearchRequest request,
        XLWorkbook externalWb,
        List<DataGapItem> dataGaps,
        HashSet<string> sourcesSucceeded)
    {
        var rows = ReadSheetRows(externalWb, "PracticalLaw_Market_Positions", ["Clause Type", "Range (p25-p75)", "Carve-Outs", "Notes"]);
        Dictionary<string, string>? row = FindBestMatch(rows, "Clause Type", request.ClauseType);

        var carveouts = ParseCarveouts(GetValue(row, "Carve-Outs"));
        (decimal? p25, decimal? p75) = ParseRangeMonths(GetValue(row, "Range (p25-p75)"));
        decimal? p50 = p25.HasValue && p75.HasValue ? Math.Round((p25.Value + p75.Value) / 2m, 2) : null;

        var secEdgar = new SecEdgarSection
        {
            PeerCount = row is null ? 0 : 3,
            NumericDistribution = new NumericDistribution
            {
                Parameter = "liability_cap_months",
                P10 = null,
                P25 = p25,
                P50 = p50,
                P75 = p75,
                P90 = null,
                Unit = "months"
            },
            CarveoutFrequencies = new CarveoutFrequencies
            {
                IpInfringement = carveouts.Contains("IP_infringement") ? 1m : 0m,
                ConfidentialityBreach = carveouts.Contains("confidentiality_breach") ? 1m : 0m,
                Indemnification = carveouts.Contains("indemnification") ? 1m : 0m,
                WillfulMisconduct = carveouts.Contains("willful_misconduct") ? 1m : 0m,
                DeathOrInjury = carveouts.Contains("death_or_injury") ? 1m : 0m,
                GrossNegligence = carveouts.Contains("gross_negligence") ? 1m : 0m,
                DataBreach = carveouts.Contains("data_breach") ? 1m : 0m,
                RegulatoryFines = carveouts.Contains("regulatory_fines") ? 1m : 0m,
                OtherCarveouts = carveouts.Where(c => c.StartsWith("other:", StringComparison.Ordinal)).Select(c => c[6..]).ToList()
            },
            RepresentativeClauses = row is null
                ? new List<RepresentativeClauseItem>()
                :
                [
                    new RepresentativeClauseItem
                    {
                        Filer = "Benchmark summary",
                        FilingDate = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        FilingUrl = "https://www.thomsonreuters.com/en/products-services/legal/practical-law.html",
                        ExtractedText = GetValue(row, "Market Position") ?? GetValue(row, "Notes"),
                        ParsedCap = p50
                    }
                ],
            Confidence = row is null ? "low" : "medium"
        };

        if (row is null)
        {
            dataGaps.Add(new DataGapItem { Source = "sec_edgar", Reason = "no_data" });
        }
        else
        {
            sourcesSucceeded.Add("sec_edgar");
        }

        return secEdgar;
    }

    private static FinancialHealthSection BuildFinancialHealth(
        ResearchRequest request,
        XLWorkbook acmeWb,
        XLWorkbook externalWb,
        List<DataGapItem> dataGaps,
        HashSet<string> sourcesSucceeded)
    {
        var dnbRows = ReadSheetRows(externalWb, "DnB_Financial_Health", ["Supplier", "DUNS"]);
        Dictionary<string, string>? dnbRow = FindBestSupplierRow(dnbRows, request.Supplier.Name);

        var moodysRows = ReadSheetRows(externalWb, "Moodys_Credit_Ratings", ["Supplier", "LT Issuer Rating", "Outlook"]);
        Dictionary<string, string>? moodysRow = FindBestSupplierRow(moodysRows, request.Supplier.Name);

        var metricRows = ReadSheetRows(acmeWb, "Financial_Metrics", ["Quarter", "Revenue YoY %", "Cash & Equivalents (USD M)", "Total Debt (USD M)", "Operating Margin %"]);
        Dictionary<string, string>? latestMetrics = metricRows.LastOrDefault();

        List<FinancialSignalItem> signals = BuildFinancialSignals(request.Supplier.Name, externalWb);

        var section = new FinancialHealthSection
        {
            IsPublic = false,
            CreditRating = new CreditRatingSection
            {
                Moodys = GetValue(moodysRow, "LT Issuer Rating"),
                Sp = null,
                AsOf = GetValue(moodysRow, "Last Action Date")
            },
            RecentFilingsSummary = new RecentFilingsSummarySection
            {
                RevenueTrendYoyPct = ParseDecimal(latestMetrics, "Revenue YoY %"),
                CashAndEquivalentsUsd = ScaleMillionToUsd(ParseDecimal(latestMetrics, "Cash & Equivalents (USD M)")),
                TotalDebtUsd = ScaleMillionToUsd(ParseDecimal(latestMetrics, "Total Debt (USD M)")),
                OperatingMarginPct = ParseDecimal(latestMetrics, "Operating Margin %"),
                FiscalPeriod = GetValue(latestMetrics, "Quarter")
            },
            Signals = signals,
            CompositeSignal = DeriveCompositeSignal(signals),
            Confidence = latestMetrics is null && moodysRow is null && dnbRow is null ? "low" : "medium"
        };

        if (latestMetrics is null && moodysRow is null && dnbRow is null)
        {
            dataGaps.Add(new DataGapItem { Source = "supplier_financial_health", Reason = "no_data" });
        }
        else
        {
            sourcesSucceeded.Add("supplier_financial_health");
        }

        return section;
    }

    private static CertificationsSection BuildCertifications(
        ResearchRequest request,
        XLWorkbook acmeWb,
        XLWorkbook externalWb,
        List<DataGapItem> dataGaps,
        HashSet<string> sourcesSucceeded)
    {
        var trustRows = ReadSheetRows(externalWb, "Trust_Center_Certs", ["Supplier", "Trust Center URL", "SOC2 T2", "ISO 27001", "HIPAA", "GDPR"]);
        Dictionary<string, string>? trustRow = FindBestSupplierRow(trustRows, request.Supplier.Name);

        var compRows = ReadSheetRows(acmeWb, "Compliance_Certifications", ["Framework", "Status", "Issued Date", "Expires"]);
        Dictionary<string, string>? soc2 = FindBestMatch(compRows, "Framework", "SOC 2 Type II");
        Dictionary<string, string>? iso = FindBestMatch(compRows, "Framework", "ISO 27001");

        var section = new CertificationsSection
        {
            Soc2Type2 = new StatusDateSection
            {
                Status = NormalizeCurrentStatus(GetValue(trustRow, "SOC2 T2") ?? GetValue(soc2, "Status")),
                AsOf = GetValue(trustRow, "SOC2 Last Audit") ?? GetValue(soc2, "Issued Date")
            },
            Iso27001 = new StatusDateSection
            {
                Status = NormalizeCurrentStatus(GetValue(trustRow, "ISO 27001") ?? GetValue(iso, "Status")),
                AsOf = GetValue(iso, "Issued Date")
            },
            PciDss = new StatusDateSection
            {
                Status = NormalizeCurrentStatus(GetValue(trustRow, "PCI DSS")),
                AsOf = null
            },
            Hipaa = new HipaaStatusSection
            {
                Status = NormalizeHipaaStatus(GetValue(trustRow, "HIPAA"))
            },
            GdprAlignment = NormalizeGdpr(GetValue(trustRow, "GDPR")),
            TrustCenterUrl = GetValue(trustRow, "Trust Center URL"),
            Confidence = trustRow is null ? "low" : "high"
        };

        if (trustRow is null && soc2 is null && iso is null)
        {
            dataGaps.Add(new DataGapItem { Source = "trust_center_certifications", Reason = "no_data" });
        }
        else
        {
            sourcesSucceeded.Add("trust_center_certifications");
        }

        return section;
    }

    private static List<NewsEventItem> BuildNewsEvents(
        ResearchRequest request,
        XLWorkbook externalWb,
        List<DataGapItem> dataGaps,
        HashSet<string> sourcesSucceeded)
    {
        var newsRows = ReadSheetRows(externalWb, "News_Litigation", ["Date", "Supplier", "Category", "Severity", "Headline", "Source", "Polarity"]);

        var filtered = newsRows
            .Where(r => SupplierMatches(GetValue(r, "Supplier"), request.Supplier.Name))
            .OrderByDescending(r => ParseDate(GetValue(r, "Date")))
            .Take(MaxNewsItems)
            .Select(r => new NewsEventItem
            {
                Date = ParseDate(GetValue(r, "Date"))?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Category = GetValue(r, "Category")?.ToLowerInvariant(),
                Headline = GetValue(r, "Headline"),
                Source = GetValue(r, "Source"),
                Url = null,
                Severity = GetValue(r, "Severity")?.ToLowerInvariant(),
                Polarity = GetValue(r, "Polarity")?.ToLowerInvariant()
            })
            .ToList();

        if (filtered.Count == 0)
        {
            dataGaps.Add(new DataGapItem { Source = "news_litigation", Reason = "no_data" });
        }
        else
        {
            sourcesSucceeded.Add("news_litigation");
        }

        return filtered;
    }

    private static SanctionsStatusSection BuildSanctionsStatus(
        ResearchRequest request,
        XLWorkbook externalWb,
        List<DataGapItem> dataGaps,
        HashSet<string> sourcesSucceeded)
    {
        var sanctionsRows = ReadSheetRows(externalWb, "Sanctions_Screening", ["Supplier", "OFAC SDN", "EU Consolidated", "UN Sanctions", "Last Check"]);
        Dictionary<string, string>? sanctionsRow = FindBestSupplierRow(sanctionsRows, request.Supplier.Name);

        if (sanctionsRow is null)
        {
            dataGaps.Add(new DataGapItem { Source = "sanctions_screening", Reason = "no_data" });
            return new SanctionsStatusSection
            {
                Ofac = "check_failed",
                Eu = "check_failed",
                Un = "check_failed",
                AsOf = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            };
        }

        sourcesSucceeded.Add("sanctions_screening");

        return new SanctionsStatusSection
        {
            Ofac = NormalizeSanctionsStatus(GetValue(sanctionsRow, "OFAC SDN")),
            Eu = NormalizeSanctionsStatus(GetValue(sanctionsRow, "EU Consolidated")),
            Un = NormalizeSanctionsStatus(GetValue(sanctionsRow, "UN Sanctions")),
            AsOf = GetValue(sanctionsRow, "Last Check") ?? DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        };
    }

    private static List<FinancialSignalItem> BuildFinancialSignals(string supplierName, XLWorkbook externalWb)
    {
        var newsRows = ReadSheetRows(externalWb, "News_Litigation", ["Date", "Supplier", "Category", "Severity", "Headline", "Source", "Polarity"]);
        return newsRows
            .Where(r => SupplierMatches(GetValue(r, "Supplier"), supplierName))
            .OrderByDescending(r => ParseDate(GetValue(r, "Date")))
            .Take(MaxNewsItems)
            .Select(r => new FinancialSignalItem
            {
                Type = MapSignalType(GetValue(r, "Category"), GetValue(r, "Headline")),
                Date = ParseDate(GetValue(r, "Date"))?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Polarity = GetValue(r, "Polarity")?.ToLowerInvariant(),
                SourceUrl = null,
                Summary = GetValue(r, "Headline")
            })
            .ToList();
    }

    private static List<Dictionary<string, string>> ReadSheetRows(XLWorkbook workbook, string sheetName, string[] requiredHeaders)
    {
        if (!workbook.TryGetWorksheet(sheetName, out IXLWorksheet? worksheet) || worksheet is null)
        {
            return new List<Dictionary<string, string>>();
        }

        IXLRange? used = worksheet.RangeUsed();
        if (used is null)
        {
            return new List<Dictionary<string, string>>();
        }

        int headerRowNumber = -1;
        Dictionary<int, string>? headerMap = null;

        foreach (IXLRangeRow row in used.Rows())
        {
            var rowHeaders = new Dictionary<int, string>();
            foreach (IXLCell cell in row.Cells())
            {
                string value = cell.GetString().Trim();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    rowHeaders[cell.Address.ColumnNumber] = value;
                }
            }

            if (rowHeaders.Count == 0)
            {
                continue;
            }

            if (requiredHeaders.All(h => rowHeaders.Values.Any(v => EqualsLoose(v, h))))
            {
                headerRowNumber = row.RowNumber();
                headerMap = rowHeaders;
                break;
            }
        }

        if (headerRowNumber == -1 || headerMap is null)
        {
            return new List<Dictionary<string, string>>();
        }

        List<Dictionary<string, string>> rows = new();
        foreach (IXLRangeRow row in used.Rows().Where(r => r.RowNumber() > headerRowNumber))
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            bool hasData = false;
            foreach ((int col, string header) in headerMap)
            {
                string value = row.Cell(col).GetString().Trim();
                dict[header] = value;
                hasData = hasData || !string.IsNullOrWhiteSpace(value);
            }

            if (hasData)
            {
                rows.Add(dict);
            }
        }

        return rows;
    }

    private static Dictionary<string, string>? FindBestMatch(IEnumerable<Dictionary<string, string>> rows, string key, string needle)
    {
        string normalizedNeedle = Normalize(needle);
        return rows.FirstOrDefault(r => Normalize(GetValue(r, key) ?? string.Empty).Contains(normalizedNeedle, StringComparison.Ordinal));
    }

    private static Dictionary<string, string>? FindBestSupplierRow(IEnumerable<Dictionary<string, string>> rows, string supplierName)
    {
        return rows.FirstOrDefault(r => SupplierMatches(GetValue(r, "Supplier"), supplierName));
    }

    private static bool SupplierMatches(string? rawSupplier, string supplierName)
    {
        string candidate = Normalize(rawSupplier ?? string.Empty);
        string target = Normalize(supplierName);
        return !string.IsNullOrEmpty(candidate) && !string.IsNullOrEmpty(target)
            && (candidate.Contains(target, StringComparison.Ordinal) || target.Contains(candidate, StringComparison.Ordinal));
    }

    private static string Normalize(string input)
    {
        char[] chars = input.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray();
        return new string(chars);
    }

    private static bool EqualsLoose(string left, string right)
    {
        return Normalize(left) == Normalize(right);
    }

    private static string? GetValue(Dictionary<string, string>? row, string key)
    {
        if (row is null)
        {
            return null;
        }

        foreach ((string k, string v) in row)
        {
            if (EqualsLoose(k, key))
            {
                return string.IsNullOrWhiteSpace(v) ? null : v;
            }
        }

        return null;
    }

    private static int? ParseInt(Dictionary<string, string>? row, string key)
    {
        string? value = GetValue(row, key);
        return int.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out int parsed) ? parsed : null;
    }

    private static decimal? ParseDecimal(Dictionary<string, string>? row, string key)
    {
        string? value = GetValue(row, key);
        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsed))
        {
            return parsed;
        }

        return null;
    }

    private static DateTime? ParseDate(string? raw)
    {
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTime dt))
        {
            return dt;
        }

        return null;
    }

    private static decimal? ScaleMillionToUsd(decimal? million)
    {
        return million.HasValue ? million.Value * 1_000_000m : null;
    }

    private static (decimal? p25, decimal? p75) ParseRangeMonths(string? range)
    {
        if (string.IsNullOrWhiteSpace(range))
        {
            return (null, null);
        }

        string normalized = range.Replace("months", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
        string[] parts = normalized.Split('-', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            return (null, null);
        }

        decimal? left = decimal.TryParse(parts[0], NumberStyles.Any, CultureInfo.InvariantCulture, out decimal l) ? l : null;
        decimal? right = decimal.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out decimal r) ? r : null;
        return (left, right);
    }

    private static HashSet<string> ParseCarveouts(string? carveoutRaw)
    {
        HashSet<string> mapped = new(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(carveoutRaw))
        {
            return mapped;
        }

        foreach (string part in carveoutRaw.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string normalized = Normalize(part);
            if (normalized.Contains("ipinfringement", StringComparison.Ordinal))
            {
                mapped.Add("IP_infringement");
            }
            else if (normalized.Contains("confidentiality", StringComparison.Ordinal))
            {
                mapped.Add("confidentiality_breach");
            }
            else if (normalized.Contains("indemn", StringComparison.Ordinal))
            {
                mapped.Add("indemnification");
            }
            else if (normalized.Contains("willful", StringComparison.Ordinal))
            {
                mapped.Add("willful_misconduct");
            }
            else if (normalized.Contains("death", StringComparison.Ordinal) || normalized.Contains("injury", StringComparison.Ordinal))
            {
                mapped.Add("death_or_injury");
            }
            else if (normalized.Contains("grossnegligence", StringComparison.Ordinal))
            {
                mapped.Add("gross_negligence");
            }
            else if (normalized.Contains("databreach", StringComparison.Ordinal) || normalized.Contains("breach", StringComparison.Ordinal))
            {
                mapped.Add("data_breach");
            }
            else if (normalized.Contains("regulatory", StringComparison.Ordinal) || normalized.Contains("fine", StringComparison.Ordinal))
            {
                mapped.Add("regulatory_fines");
            }
            else
            {
                mapped.Add($"other:{part}");
            }
        }

        return mapped;
    }

    private static string? DeriveCompositeSignal(List<FinancialSignalItem> signals)
    {
        if (signals.Count == 0)
        {
            return null;
        }

        int negative = signals.Count(s => string.Equals(s.Polarity, "negative", StringComparison.OrdinalIgnoreCase));
        int positive = signals.Count(s => string.Equals(s.Polarity, "positive", StringComparison.OrdinalIgnoreCase));
        if (negative >= 2)
        {
            return "deteriorating";
        }

        if (positive > negative)
        {
            return "positive";
        }

        return "stable";
    }

    private static string? MapSignalType(string? category, string? headline)
    {
        string cat = category?.ToLowerInvariant() ?? string.Empty;
        string hl = headline?.ToLowerInvariant() ?? string.Empty;

        if (hl.Contains("layoff", StringComparison.Ordinal) || hl.Contains("funding", StringComparison.Ordinal)
            || hl.Contains("acquisition", StringComparison.Ordinal) || hl.Contains("lawsuit", StringComparison.Ordinal)
            || hl.Contains("litigation", StringComparison.Ordinal))
        {
            if (hl.Contains("layoff", StringComparison.Ordinal)) return "layoffs";
            if (hl.Contains("funding", StringComparison.Ordinal)) return "funding";
            if (hl.Contains("acquisition", StringComparison.Ordinal)) return "acquisition";
            return "litigation";
        }

        return cat switch
        {
            "legal" => "litigation",
            "financial" => "funding",
            "operational" => "acquisition",
            _ => "litigation"
        };
    }

    private static string NormalizeCurrentStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return "unknown";
        }

        string s = status.ToLowerInvariant();
        if (s.Contains("current", StringComparison.Ordinal) || s.Contains("active", StringComparison.Ordinal))
        {
            return "current";
        }

        if (s.Contains("expired", StringComparison.Ordinal))
        {
            return "expired";
        }

        return "unknown";
    }

    private static string NormalizeHipaaStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "unknown";
        string s = value.ToLowerInvariant();
        if (s.Contains("aligned", StringComparison.Ordinal)) return "aligned";
        if (s.Contains("cert", StringComparison.Ordinal)) return "certified";
        return "unknown";
    }

    private static string NormalizeGdpr(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "unknown";
        string s = value.ToLowerInvariant();
        if (s.Contains("aligned", StringComparison.Ordinal) || s.Contains("self", StringComparison.Ordinal)) return "self_declared";
        if (s.Contains("attested", StringComparison.Ordinal) || s.Contains("third", StringComparison.Ordinal)) return "third_party_attested";
        return "unknown";
    }

    private static string NormalizeSanctionsStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "check_failed";
        string s = value.ToLowerInvariant();
        if (s.Contains("clean", StringComparison.Ordinal) || s.Contains("no match", StringComparison.Ordinal)) return "clean";
        if (s.Contains("listed", StringComparison.Ordinal)) return "listed";
        return "check_failed";
    }
}