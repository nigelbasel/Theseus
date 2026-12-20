using NUnit.Framework;
using Theseus.Infrastructure.Formats.Projects;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

[TestFixture]
public sealed class ProjectMarkdownTests
{
    private const string Text = """
        # The shop

        **Kit:** method-v0.2
        **Primary branch:** owner/shop

        What the shop is.

        ## Objective

        Sell things.

        ```
        ### Objective 9.9: not one
        ```

        ## Rounds

        | Round | Name | Began | Why | By |
        |---|---|---|---|---|
        | 1 | Round 1 | 2026-01-01 | The first requirements | owner |
        | 2 | More | 2026-01-05 | It grew | owner |

        ## Phase 1: Build (Under way)

        Why this phase.

        **Exit gate:** it sells
        every day.

        ### Objective 1.1: Sell (Done)
        **Round:** 2

        Prose about it.

        - [x] It sells
              Evidence: PR 1
              Evidence: PR 2
        - [ ] It ships
              Waiting: owner: Which way? [Sea | Air]

        Prose between.

        - [ ] It lasts

        **Pipeline:** feature or bug

        | Workstream | Slug | Branch | Repos | What |
        |---|---|---|---|---|
        | seller | seller | none | shop | sells |
        | packer | packer | b | shop | |

        **Duty:** seller · Check · every 1 h

        Prose after.

        ### Notes

        Kept.

        ### Objective 1.2: Post (Later)

        **Pipeline:** [to be chosen]

        | Workstream | Slug | Branch | Repos |
        |---|---|---|---|

        ## Phase 2: Grow (Later)

        ## Decisions

        Why they were made.

        | Date | Decision | By |
        |---|---|---|
        | 2026-01-01 | Begin | owner |
        | 2026-01-02 | a | b | owner |

        After them.

        ## Method

        As the kit says.
        """;

    private static Project Imported(string text = Text) => new ProjectMarkdownImport("shop", text).As(new ProjectId("p1"));

    private static string Written(Project project) => new ProjectMarkdown(new ProjectStates()).Render(project.State);

    [Test]
    public void AFileBroughtIn_AndWrittenOut_ReadsAndRoundTrips() =>
        Assert.That(new ImportCheck(Text, Imported()).Problem, Is.Null);

    [Test]
    public void Prose_StaysWithWhatItIsUnder()
    {
        Objective objective = Imported().Objectives[0];

        Assert.Multiple(() =>
        {
            Assert.That(objective.Intro, Is.EqualTo("Prose about it."));
            Assert.That(objective.Criteria[1].After, Is.EqualTo("Prose between."));
            Assert.That(objective.Outro, Is.EqualTo("Prose after.\n\n### Notes\n\nKept."));
            Assert.That(objective.Duties, Is.EqualTo(new[] { "**Duty:** seller · Check · every 1 h" }));
            Assert.That(objective.Criteria[0].Evidence, Is.EqualTo("PR 1; PR 2"));
        });
    }

    [Test]
    public void ADecisionOfTheOwnersOwnShape_IsKeptAsWritten() =>
        Assert.That(Imported().Decisions[1].AsWritten, Is.EqualTo("| 2026-01-02 | a | b | owner |"));

    [Test]
    public void ADoneMarkWithOpenCriteria_IsNotBroughtIn_AndIsNamed()
    {
        ProjectMarkdownImport import = new("shop", Text);

        Assert.Multiple(() =>
        {
            Assert.That(import.MarkedDoneWithOpenCriteria, Is.EqualTo(new[] { "1.1" }));
            Assert.That(Written(Imported()), Does.Contain("### Objective 1.1: Sell (Under way)"));
        });
    }

    [Test]
    public void WhatIsWritten_IsTheSameEveryTime() =>
        Assert.That(Written(Imported(Written(Imported()))), Is.EqualTo(Written(Imported())));

    [Test]
    public void WindowsLineEndings_AreBroughtInTheSame()
    {
        string unix = Text.ReplaceLineEndings("\n");

        Assert.That(Written(Imported(unix.Replace("\n", "\r\n", StringComparison.Ordinal))), Is.EqualTo(Written(Imported(unix))));
    }

    [Test]
    public void ALineThatDidNotComeAcross_IsNamed()
    {
        Project project = Imported(Text.Replace("Prose between.", string.Empty, StringComparison.Ordinal));

        Assert.That(new ImportCheck(Text, project).Problem, Is.EqualTo("a line did not come across: Prose between."));
    }

    [Test]
    public void ACriterionThatDidNotComeAcross_IsNamed()
    {
        Project project = Imported(Text.Replace("- [ ] It lasts", string.Empty, StringComparison.Ordinal));

        Assert.That(new ImportCheck(Text, project).Problem, Does.Contain("It lasts"));
    }

    [Test]
    public void AFileThatDoesNotRead_IsRefused() =>
        Assert.Throws<ProjectEditRefusedException>(() => Imported("# The shop\n\nNo phases."));
}
