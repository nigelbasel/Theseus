using Theseus.Model.Method;
using Theseus.Model.Settings;

namespace Theseus.Tests.Method;

/// <summary>Which marketplace the method plugin comes from: a team's setting, Theseus's own when left empty.</summary>
[TestFixture]
public class MethodMarketplaceTests
{
    [Test]
    public void LeftEmpty_ItIsTheseussOwnMarketplaceAndTheSampleMethod()
    {
        Assert.That(new MethodMarketplace(TheseusSettings.Default), Is.EqualTo(new MethodMarketplace("nigelbasel/Theseus", "agentic-factory")));
    }

    [Test]
    public void ATeamsSetting_IsUsedAsTyped_WithoutItsSpaces()
    {
        TheseusSettings settings = TheseusSettings.Default with { MethodMarketplace = " team/method-marketplace ", MethodPlugin = " team-method " };

        Assert.That(new MethodMarketplace(settings), Is.EqualTo(new MethodMarketplace("team/method-marketplace", "team-method")));
    }

    [Test]
    public void TheInstall_AddsTheMarketplaceThenInstallsThePlugin()
    {
        Assert.That(new MethodMarketplace("team/method", "team-method").InstallCommands, Is.EqualTo(new[]
        {
            "claude plugin marketplace add team/method",
            "claude plugin install team-method",
        }));
    }

    [Test]
    public void ASourceWithASpace_IsQuotedWhereItIsShown_AndPassedWholeWhereItIsRun()
    {
        MethodMarketplace marketplace = new MethodMarketplace(@"C:\team method", "team-method");

        Assert.That(marketplace.InstallCommands[0], Is.EqualTo("claude plugin marketplace add \"C:\\team method\""));
        Assert.That(marketplace.InstallArguments[0], Is.EqualTo(new[] { "plugin", "marketplace", "add", @"C:\team method" }));
    }
}
