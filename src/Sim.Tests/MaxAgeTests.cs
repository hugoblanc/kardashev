namespace Kardashev.Sim.Tests;

/// <summary>MatchSetup.MaxAge: only the ages this build can play make a match.</summary>
public class MaxAgeTests
{
    [Fact]
    public void A_match_stops_at_the_first_age_by_default()
    {
        Assert.Equal(MatchSetup.FirstAge, new MatchSetup().MaxAge);
        Assert.Equal(MatchSetup.FirstAge, Simulation.Create(new MatchSetup { MaxAge = MatchSetup.FirstAge }).Setup.MaxAge);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(MatchSetup.MaxSupportedAge + 1)]
    [InlineData(255)]
    public void An_age_this_build_cannot_play_is_refused(int maxAge)
    {
        var setup = new MatchSetup { MaxAge = maxAge };
        var e = Assert.Throws<ArgumentException>(setup.Validate);
        Assert.Contains("Max age", e.Message);
        Assert.Throws<ArgumentException>(() => Simulation.Create(setup));
    }
}
