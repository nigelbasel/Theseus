namespace Theseus.Model.Method;

/// <summary>The method files <see cref="MethodInUse"/> holds for the window's thread, as last read.</summary>
/// <param name="ProjectFormat">The project format.</param>
/// <param name="StarterProject">The project file a new project begins with.</param>
public sealed record HeldMethodFiles(string ProjectFormat, string StarterProject);
