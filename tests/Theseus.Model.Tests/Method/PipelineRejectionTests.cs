using Theseus.Model.Method;

namespace Theseus.Tests.Method;

/// <summary>
/// Where work goes when a gate does not pass: each gate's <c>rejected_to</c> is read, must name a stage of its own
/// pipeline, and is drawn on the Method screen as a dashed edge back to that stage.
/// </summary>
[TestFixture]
public class PipelineRejectionTests
{
    [Test]
    public void TheFeaturePipeline_SendsARejectedSpecBackToResearch_AndAFailedVerifyOrReviewBackToImplement()
    {
        MethodPipeline feature = new PipelineReading().Read(MethodFixtures.RepoFile("method/pipelines/feature.yaml"));

        Assert.That(Gate(feature, "spec").RejectedTo, Is.EqualTo("research"));
        Assert.That(Gate(feature, "verify").RejectedTo, Is.EqualTo("implement"));
        Assert.That(Gate(feature, "review").RejectedTo, Is.EqualTo("implement"));
    }

    [Test]
    public void TheBugPipeline_SendsARejectedRuleBackToReproduce_AndAFailedVerifyOrReviewBackToFix()
    {
        MethodPipeline bug = new PipelineReading().Read(MethodFixtures.RepoFile("method/pipelines/bug.yaml"));

        Assert.That(Gate(bug, "rule").RejectedTo, Is.EqualTo("reproduce"));
        Assert.That(Gate(bug, "verify").RejectedTo, Is.EqualTo("fix"));
        Assert.That(Gate(bug, "review").RejectedTo, Is.EqualTo("fix"));
    }

    [TestCase("method/pipelines/feature.yaml")]
    [TestCase("method/pipelines/bug.yaml")]
    [TestCase("method/pipelines/examples/migration.yaml")]
    [TestCase("method/pipelines/examples/duty.yaml")]
    public void EveryGate_NamesWhereARejectionGoes(string path)
    {
        MethodPipeline pipeline = new PipelineReading().Read(MethodFixtures.RepoFile(path));

        Assert.That(pipeline.Stages.Where(stage => stage.Gate.IsGate && stage.Gate.RejectedTo is null).Select(stage => stage.Id),
            Is.Empty);
    }

    [Test]
    public void ARejectionToAStageThePipelineDoesNotHave_IsAFormatError()
    {
        MethodFile file = new("method/pipelines/broken.yaml", """
            name: broken
            stages:
              - id: research
                gate: {kind: none}
              - id: spec
                gate:
                  kind: human
                  who: owner
                  rejected_to: design
            """);

        MethodFormatException error = Assert.Throws<MethodFormatException>(() => new PipelineReading().Read(file))!;

        Assert.That(error.Message, Does.Contain("'design'"));
    }

    [Test]
    public void ThePipelineDiagram_DrawsEachRejectionAsADashedEdgeBackToItsStage()
    {
        MethodPipeline feature = new PipelineReading().Read(MethodFixtures.RepoFile("method/pipelines/feature.yaml"));

        string diagram = new MethodDiagrams(new TheseusEnforcement()).Pipeline(feature);

        Assert.That(diagram, Does.Contain("G1 -. rejected .-> S0"));
        Assert.That(diagram, Does.Contain("G4 -. rejected .-> S3"));
    }

    private static StageGate Gate(MethodPipeline pipeline, string id) => pipeline.Stages.Single(stage => stage.Id == id).Gate;
}
