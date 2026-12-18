using System.Text.Json.Serialization;

namespace Theseus.Model.Projects;

/// <summary>One part of a plan. The parts keep the order the owner has them in.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "section")]
[JsonDerivedType(typeof(Phase), "phase")]
[JsonDerivedType(typeof(Note), "note")]
[JsonDerivedType(typeof(Rounds), "rounds")]
[JsonDerivedType(typeof(Decisions), "decisions")]
public abstract record PlanSection
{
    /// <summary>It with the objective numbers in it moved; a part that holds none is as it is.</summary>
    public virtual PlanSection Renumbered(ObjectiveMoves moves) => this;
}
