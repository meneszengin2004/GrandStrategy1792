namespace GrandStrategy.Sim.Core.Governance;

public enum RegimeType
{
    SultanateDivan = 0,
    AbsoluteMonarchy = 1,
    ConstitutionalMonarchy = 2,
    PresidentialRepublic = 3,
    RevolutionaryRepublic = 4,
    FeudalShogunate = 5,
    ImperialCouncil = 6
}

public enum ReformStage
{
    Draft = 0,                // 1. Taslak (Lâyiha)
    Debate = 1,               // 2. Müzakere (Divan / Meclis)
    ProvincialResistance = 2, // 3. Taşra Direnci
    Institutionalized = 3     // 4. Kurumsallaşma (Tam yürürlük)
}

public enum CharacterRole
{
    HeadOfState = 0,
    HeadOfGovernment = 1,
    Minister = 2,
    FactionLeader = 3,
    Governor = 4,
    General = 5,
    ReserveCandidate = 6,
    Advisor = 7,
    Exiled = 8
}

public enum StanceType
{
    StrongReformist = 0,
    SynthesisReformist = 1,
    ModerateSupport = 2,
    Traditionalist = 3,
    OpposeReform = 4,
    Neutral = 5
}

public enum InstitutionType
{
    Justice = 0,
    InternalSecurity = 1,
    Education = 2,
    PublicHealth = 3,
    Treasury = 4,
    PostalAndComms = 5,
    MilitarySupply = 6,
    Customs = 7
}

public enum CrisisType
{
    None = 0,
    MilitaryRevolt = 1,
    FiscalDefault = 2,
    ParliamentaryDeadlock = 3,
    ProvincialSecession = 4,
    SuccessionCrisis = 5
}
