namespace GrandStrategy.Sim.Core.State;

public enum RegimeType
{
    AbsoluteMonarchy,
    ConstitutionalMonarchy,
    Shogunate,
    ParliamentaryRepublic,
    PresidentialRepublic,
    CouncilRepublic
}

public enum PlayabilityTier
{
    Tier1Major = 1,
    Tier2Regional = 2,
    Tier3Standard = 3
}

/// <summary>
/// Devlet Başkanı ve Yürütme Başı unvanlarını rejime ve ülke etiketine göre dinamik döndürür.
/// </summary>
public static class GovernmentTitles
{
    public static (string HeadOfState, string HeadOfGovernment) Resolve(string countryTag, RegimeType regime)
    {
        return (countryTag, regime) switch
        {
            ("OTT", RegimeType.AbsoluteMonarchy) => ("Padişah", "Sadrazam"),
            ("OTT", RegimeType.ConstitutionalMonarchy) => ("Padişah", "Sadrazam"),
            ("OTT", RegimeType.ParliamentaryRepublic) => ("Cumhurbaşkanı", "Başbakan"),
            ("TUR", RegimeType.ParliamentaryRepublic) => ("Cumhurbaşkanı", "Başbakan"),
            ("JAP", RegimeType.Shogunate) => ("İmparator (Tennō)", "Şogun"),
            ("QNG", RegimeType.AbsoluteMonarchy) => ("İmparator", "Baş Vezir"),
            ("USA", RegimeType.PresidentialRepublic) => ("Başkan", "Başkan"),
            (_, RegimeType.PresidentialRepublic) => ("Cumhurbaşkanı", "Kabine Başkanı"),
            (_, RegimeType.ParliamentaryRepublic) => ("Cumhurbaşkanı", "Başbakan"),
            (_, RegimeType.ConstitutionalMonarchy) => ("Kral", "Başbakan"),
            (_, RegimeType.CouncilRepublic) => ("Meclis Başkanı", "Yürütme Kurulu Başkanı"),
            _ => ("Hükümdar", "Başbakan")
        };
    }
}
