using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>A card's last session, and what is read of it while it is idle.</summary>
/// <param name="SessionId">The session.</param>
/// <param name="Workstream">The card's workstream.</param>
/// <param name="IsUnattended">Whether its project is unattended, so how its turn ended is read.</param>
public sealed record CardSession(string SessionId, Workstream Workstream, bool IsUnattended);
