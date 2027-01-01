using Microsoft.Extensions.DependencyInjection;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Persistence;

namespace Theseus.App.Composition;

/// <summary>Proposals: the book of proposed workstreams and the panel where the owner reviews them.</summary>
public sealed class ProposalsModule(StartupState startup)
{
    /// <summary>Registers the proposals' objects.</summary>
    public void Register(IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            Theseus.Model.Proposals.ProposalBook proposals = new(new Theseus.Model.Proposals.ProposalStateStore(
                startup.Files.Claim("proposals.json"), provider.GetRequiredService<StoreHealth>()), new SystemClock());
            startup.Files.Defer(proposals.Saves);

            return proposals;
        });
        services.AddSingleton(provider =>
        {
            ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();

            return new ProposalsViewModel(provider.GetRequiredService<Theseus.Model.Proposals.ProposalBook>(), () => [.. shell.Board.Cards],
                shell.ReviewProposal)
            {
                Arrived = shell.Say,
                Rejected = shell.ProposalRejected,
                ShowBrief = brief => shell.Records?.OpenBrief(brief),
            };
        });
    }

    /// <summary>Puts the proposals in the chains panel, and updates them when the book changes.</summary>
    public void Wire(IServiceProvider services)
    {
        Theseus.Model.Proposals.ProposalBook proposals = services.GetRequiredService<Theseus.Model.Proposals.ProposalBook>();
        ProposalsViewModel proposed = services.GetRequiredService<ProposalsViewModel>();

        new SavesOffWindow(startup.Dispatcher.CheckAccess, services.GetRequiredService<ShellViewModel>().BusyLine.Work).Take(proposals.Saves, "Saving the proposals…");
        services.GetRequiredService<ChainsViewModel>().Proposals = proposed;
        proposals.Changed += (_, _) => startup.Dispatcher.BeginInvoke(proposed.Update);
    }
}
