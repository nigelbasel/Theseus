namespace Theseus.Model.Resources;

/// <summary>Whether the machine is under pressure after a sample, and what weighs on it most.</summary>
/// <param name="UnderPressure">Whether Theseus should back off.</param>
/// <param name="Started">Whether this sample began the pressure.</param>
/// <param name="Ended">Whether this sample ended it.</param>
/// <param name="Heaviest">What weighs most, in words, while under pressure; empty otherwise.</param>
public sealed record PressureState(bool UnderPressure, bool Started, bool Ended, string Heaviest);
