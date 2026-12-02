using System;
using System.Linq;
using Champ.Sim;
using Xunit;

#nullable enable

public class ArtTests
{
    [Fact]
    public void Every_sound_is_audible_in_range_and_the_same_each_time()
    {
        foreach (SoundKind kind in Enum.GetValues(typeof(SoundKind)))
        {
            var a = SoundSynth.Create(kind);
            Assert.True(a.Length > SoundSynth.SampleRate / 50, kind + " is too short");
            Assert.True(a.Length < SoundSynth.SampleRate * 4, kind + " is too long");
            Assert.All(a, v => Assert.True(!float.IsNaN(v) && MathF.Abs(v) <= 1f, kind + " clips"));
            Assert.True(a.Max(MathF.Abs) > 0.5f, kind + " is silent");
            Assert.Equal(a, SoundSynth.Create(kind));
        }
    }

    [Fact]
    public void The_snuff_sound_lasts_its_wind_up_and_ends_as_the_lights_go_out()
    {
        var snuff = SoundSynth.Create(SoundKind.GloamSnuff);
        var windUp = (int)(Balance.GloamSnuffWindUp * SoundSynth.SampleRate);
        // Building up to the moment, loudest just before it.
        var early = snuff.Take(windUp / 4).Max(MathF.Abs);
        var late = snuff.Skip(windUp * 3 / 4).Take(windUp / 4).Max(MathF.Abs);
        Assert.True(late > early * 3f);
    }

    [Fact]
    public void The_loops_run_into_themselves_without_a_click()
    {
        foreach (var loop in new[] { SoundSynth.CreateAmbience(), SoundSynth.CreateBossDrone() })
        {
            Assert.True(loop.Length > SoundSynth.SampleRate * 4);
            // The step from the last sample back round to the first is no bigger than the
            // ordinary steps inside the loop.
            var seam = MathF.Abs(loop[0] - loop[^1]);
            var typical = 0f;
            for (var i = 1; i < loop.Length; i++)
                typical = MathF.Max(typical, MathF.Abs(loop[i] - loop[i - 1]));
            Assert.True(seam <= typical);
        }
    }

    [Fact]
    public void Every_prop_has_a_drawn_shape_with_clear_corners()
    {
        foreach (PropKind kind in Enum.GetValues(typeof(PropKind)))
        for (var v = 0; v < PropPixels.Variants; v++)
        {
            var p = PropPixels.CreateArgb(kind, v);
            Assert.Equal(PropPixels.Size * PropPixels.Size, p.Length);
            var solid = p.Count(c => c >> 24 != 0);
            Assert.True(solid > p.Length / 6, kind + " " + v + " is nearly empty");
            // Seen from above it is a shape, not a square: the corners show the ground.
            Assert.Equal(0u, p[0] >> 24);
            Assert.Equal(0u, p[PropPixels.Size - 1] >> 24);
        }

        Assert.NotEqual(PropPixels.CreateArgb(PropKind.Tree, 0), PropPixels.CreateArgb(PropKind.Tree, 1));
    }
}
