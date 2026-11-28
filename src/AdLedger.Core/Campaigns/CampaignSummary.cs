namespace AdLedger.Core.Campaigns;

/// <summary>A campaign row as one tenant may see it.</summary>
public sealed record CampaignSummary(int CampaignId, string Name, string Publisher, string ExternalId);
