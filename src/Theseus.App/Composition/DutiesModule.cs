using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Persistence;

namespace Theseus.App.Composition;

/// <summary>Duties: the instructions given to cards on a schedule, kept so they survive a restart of Theseus or the machine.</summary>
public sealed class DutiesModule(StartupState startup)
{
    /// <summary>Registers the duties' objects.</summary>
    public void Register(IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            Theseus.Model.Duties.DutyBook duties = new(
                new Theseus.Model.Duties.DutyStore(startup.Files.Claim("duties.json"), provider.GetRequiredService<StoreHealth>()),
                provider.GetRequiredService<SystemClock>());
            startup.Files.Defer(duties.Saves);

            return duties;
        });
    }

    public void ReadStores(IServiceProvider services) => services.GetRequiredService<Theseus.Model.Duties.DutyBook>();

    /// <summary>Gives the shell the duties and the windows it asks about them in.</summary>
    public void Wire(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();

        Theseus.Model.Duties.DutyBook duties = services.GetRequiredService<Theseus.Model.Duties.DutyBook>();
        new SavesOffWindow(startup.Dispatcher.CheckAccess, shell.BusyLine.Work).Take(duties.Saves, "Saving the duties…");
        shell.Duties = duties;
        shell.ShowDutiesWindow = model =>
            new DutiesWindow(model) { Owner = startup.ActiveWindow }.ShowDialog();
        shell.AskDuty = model =>
            new DutyEditWindow(model) { Owner = startup.ActiveWindow }.ShowDialog() == true;
        shell.ConfirmDutyDelete = text =>
            new QuestionWindow("Delete duties?", text, "_Delete") { Owner = startup.ActiveWindow }.Ask() == true;
    }
}
