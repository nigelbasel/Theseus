using Theseus.Tests.Windows;

/// <summary>
/// Starts the Application before any test, so a view finds its resources whichever tests run. NUnit applies it to the
/// whole assembly because it is in no namespace.
/// </summary>
[SetUpFixture]
public sealed class ApplicationForEveryTest
{
    /// <summary>Starts it.</summary>
    [OneTimeSetUp]
    public void Start() => MainWindowFixture.StartApplication();
}
