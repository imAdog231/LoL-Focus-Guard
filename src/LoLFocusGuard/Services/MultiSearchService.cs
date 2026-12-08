using System;
using System.Collections.Generic;
using System.Linq;

namespace LoLFocusGuard.Services;

public static class MultiSearchService
{
    private static readonly Dictionary<string, string> LcuToOpgg = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TW2"] = "tw",
        ["TW"] = "tw",
        ["KR"] = "kr",
        ["JP1"] = "jp",
        ["JP"] = "jp",
        ["NA1"] = "na",
        ["NA"] = "na",
        ["EUW1"] = "euw",
        ["EUW"] = "euw",
        ["EUN1"] = "eune",
        ["EUNE"] = "eune",
        ["OC1"] = "oce",
        ["OCE"] = "oce",
        ["VN2"] = "vn",
        ["VN"] = "vn",
        ["SG2"] = "sg",
        ["SG"] = "sg",
        ["PH2"] = "ph",
        ["PH"] = "ph",
        ["TH2"] = "th",
        ["TH"] = "th"
    };

    private static readonly Dictionary<string, string> OpggToUgg = new(StringComparer.OrdinalIgnoreCase)
    {
        ["tw"] = "tw2",
        ["kr"] = "kr",
        ["jp"] = "jp1",
        ["na"] = "na1",
        ["euw"] = "euw1",
        ["eune"] = "eun1",
        ["oce"] = "oc1",
        ["vn"] = "vn2",
        ["sg"] = "sg2",
        ["ph"] = "ph2",
        ["th"] = "th2"
    };

    public static string MapLcuRegionToOpgg(string? rawRegion)
    {
        if (string.IsNullOrWhiteSpace(rawRegion))
            return "tw";

        string trimmed = rawRegion.Trim();
        return LcuToOpgg.TryGetValue(trimmed, out string? mapped) ? mapped : "tw";
    }

    public static string MapOpggRegionToUgg(string? opggRegion)
    {
        string clean = string.IsNullOrWhiteSpace(opggRegion) ? "tw" : opggRegion.Trim().ToLowerInvariant();
        return OpggToUgg.TryGetValue(clean, out string? mapped) ? mapped : "tw2";
    }

    public static string BuildUrl(string provider, string region, IReadOnlyList<string> summoners)
    {
        List<string> cleanSummoners = (summoners ?? Array.Empty<string>())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        string opggRegion = MapLcuRegionToOpgg(region);
        string joined = Uri.EscapeDataString(string.Join(",", cleanSummoners));

        if (string.Equals(provider?.Trim(), "UGG", StringComparison.OrdinalIgnoreCase))
        {
            string uggRegion = MapOpggRegionToUgg(opggRegion);
            return $"https://u.gg/multisearch?summoners={joined}&region={uggRegion}";
        }

        return $"https://www.op.gg/multisearch/{opggRegion}?summoners={joined}";
    }
}
