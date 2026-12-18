namespace Theseus.Model.Projects;

/// <summary>How the factory worked in one week.</summary>
/// <param name="Monday">The day the week starts.</param>
/// <param name="CameRight">How many steps came right in it.</param>
/// <param name="AveragePasses">How many passes those took on average, or null with none.</param>
/// <param name="Findings">How many things its reviews found.</param>
/// <param name="Failures">How many tests and hidden scenarios failed in its passes.</param>
/// <param name="SentBack">How many times the user sent a step back.</param>
public sealed record WeekMeasures(DateOnly Monday, int CameRight, double? AveragePasses, int Findings, int Failures, int SentBack);
