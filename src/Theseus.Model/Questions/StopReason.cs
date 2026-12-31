namespace Theseus.Model.Questions;

/// <summary>Why a session stopped to ask, where the reason has a name of its own.</summary>
public enum StopReason
{
    /// <summary>The spec asks for one thing and the tests expect another, so the session changes neither until it is answered.</summary>
    SpecAndTestsDisagree,
}
