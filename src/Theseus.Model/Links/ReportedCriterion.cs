namespace Theseus.Model.Links;

/// <summary>A criterion a report named as delivered, and how it read when the report was filed.</summary>
/// <param name="Objective">Its objective's number.</param>
/// <param name="Place">Its place in the objective, from 1.</param>
/// <param name="Text">Its wording.</param>
/// <param name="Title">Its objective's title, which tells it from a criterion worded the same in another objective.</param>
public sealed record ReportedCriterion(string Objective, int Place, string Text, string Title);
