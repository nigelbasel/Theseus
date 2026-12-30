using System.Collections;
using System.Reflection;
using System.Windows.Input;
using Theseus.App.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// The commands a user could reach from a view model as it stands: its own and those of every view model it shows, found
/// through their public properties. A command is named as CommandBudget.txt names it, by its type and property.
/// </summary>
internal sealed class ReachableCommands
{
    private const int MostOfOneList = 40;

    private readonly Dictionary<string, List<ICommand>> _found = new(StringComparer.Ordinal);

    public ReachableCommands(object root)
    {
        HashSet<object> seen = new(ReferenceEqualityComparer.Instance) { root };
        Shows = seen;
        Queue<object> waiting = new([root]);

        while (waiting.TryDequeue(out object? owner))
        {
            foreach (object shown in Shown(owner).Where(seen.Add))
            {
                waiting.Enqueue(shown);
            }
        }
    }

    /// <summary>Every view model reached.</summary>
    public IReadOnlyCollection<object> Shows { get; }

    /// <summary>Every command reached, by name, one for each view model that offers it.</summary>
    public IReadOnlyDictionary<string, List<ICommand>> Found => _found;

    private IEnumerable<object> Shown(object owner)
    {
        foreach (PropertyInfo property in owner.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .Where(property => property.CanRead && property.GetIndexParameters().Length == 0))
        {
            object? value = property.GetValue(owner);

            if (value is ICommand command)
            {
                string name = $"{property.DeclaringType!.Name}.{property.Name}";
                _found.TryAdd(name, []);

                // The card a state is about is the one ticked, so its commands are pressed rather than another card's.
                _found[name].Insert(owner is WorkstreamCardViewModel { IsSelected: true } ? 0 : _found[name].Count, command);
            }
            else if (value is not null && IsShown(value))
            {
                yield return value;
            }
            else if (value is IEnumerable list and not string)
            {
                foreach (object each in list.Cast<object?>().Take(MostOfOneList).OfType<object>().Where(IsShown))
                {
                    yield return each;
                }
            }
        }
    }

    // The compiler makes the lists the app writes as [..] in the app's own assembly, so a list is told by what it is.
    private static bool IsShown(object value) =>
        value.GetType().Assembly == typeof(ShellViewModel).Assembly && value.GetType().IsClass && value is not Delegate and not IEnumerable;
}
